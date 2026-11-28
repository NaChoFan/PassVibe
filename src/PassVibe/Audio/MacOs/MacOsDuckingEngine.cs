using System.Diagnostics;
using PassVibe.Audio.Control;
using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using PassVibe.Audio.Services;

namespace PassVibe.Audio.MacOs;

/// <summary>macOS 平台语音自动降音引擎：通过 CoreAudio 枚举安全物理麦克风与本地 Silero VAD，并平滑压低支持的桌面播放器音量。</summary>
internal sealed class MacOsDuckingEngine : IDuckingEngine
{
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private readonly MacOsDeviceCatalog catalog = new();
    private readonly MacOsPlayerController playerController = new();
    private readonly DuckEnvelope envelope = new();
    private readonly VolumeLease lease = new();
    private MacOsInputDevice[] devices = [];
    private AudioChoice[] microphones = [];
    private AudioChoice[] sources = [];
    private MacOsPlayerDescriptor[] players = [];
    private IReadOnlyList<(string Name, bool IsCall)> voiceApps = [];
    private MacOsPlayerSession? activePlayerSession;
    private MacOsSpeechCapture? micCapture;
    private string? activeMicUid;
    private long retryMicAt;
    private bool externalMicActive;
    private volatile EngineRequest request = new(new DuckingSettings(), false);
    private volatile EngineSnapshot snapshot = new([], [], "已暂停", "已暂停", "已暂停", CallStatus: "已暂停");
    private int refreshRequested = 1;

    /// <summary>启动 macOS 后台音频轮询循环，初始暂停，不主动打开麦克风。</summary>
    public MacOsDuckingEngine() => worker = Task.Run(WorkAsync);

    /// <summary>后台线程发布的最新只读界面状态快照。</summary>
    public EngineSnapshot Snapshot => snapshot;

    /// <summary>提交更新后的降音参数与启停标志。</summary>
    /// <param name="settings">经过校验的音频设置。</param>
    /// <param name="enabled">是否启用降音。</param>
    /// <param name="allowExplicitInput">用户是否显式授权打开蓝牙或虚拟等非实体麦克风。</param>
    public void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false) =>
        request = new EngineRequest(settings.Normalize(), enabled, allowExplicitInput);

    /// <summary>请求下一轮立即刷新 CoreAudio 设备与运行中应用。</summary>
    public void Refresh() => Interlocked.Exchange(ref refreshRequested, 1);

    /// <summary>后台串行循环：定期枚举 CoreAudio 设备与播放器，并以固定节拍推进降音包络与音量恢复。</summary>
    /// <returns>退出并还原播放器音量后完成。</returns>
    private async Task WorkAsync()
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(25));
            var clock = Stopwatch.StartNew();
            EngineRequest? previous = null;
            var nextRefreshAt = 0L;
            do
            {
                var now = clock.ElapsedMilliseconds;
                var current = request;
                var changed = !ReferenceEquals(previous, current);
                if (changed)
                {
                    HandleConfigChange(previous, current, now);
                    previous = current;
                }

                var manualRefresh = Interlocked.Exchange(ref refreshRequested, 0) != 0;
                if (changed || manualRefresh || now >= nextRefreshAt)
                {
                    RefreshSystemState(current);
                    nextRefreshAt = clock.ElapsedMilliseconds + (current.Enabled ? 700 : 1400);
                }

                Advance(current, clock.ElapsedMilliseconds);
            }
            while (await timer.WaitForNextTickAsync(stop.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // 正常退出时在 finally 释放麦克风并还原受控播放器音量。
        }
        finally
        {
            StopMicrophone();
            RestoreActivePlayer();
        }
    }

    /// <summary>响应配置切换：停止失效的麦克风捕获，或在切换媒体目标/暂停时恢复原音量。</summary>
    /// <param name="previous">上一轮配置请求。</param>
    /// <param name="current">当前最新配置请求。</param>
    /// <param name="now">单调时钟毫秒数。</param>
    private void HandleConfigChange(EngineRequest? previous, EngineRequest current, long now)
    {
        if (previous is null || !current.Enabled || !previous.Enabled
            || previous.Settings.Microphone?.Key != current.Settings.Microphone?.Key
            || previous.Settings.MicFloorDb != current.Settings.MicFloorDb
            || previous.AllowExplicitInput != current.AllowExplicitInput)
        {
            StopMicrophone();
        }

        if (previous is null || !current.Enabled || previous.Settings.Music?.Key != current.Settings.Music?.Key)
        {
            RestoreActivePlayer();
            envelope.Reset(now);
        }
    }

    /// <summary>读取 CoreAudio 输入设备、运行中语音应用及媒体播放器状态，并更新可控目标。</summary>
    /// <param name="current">当前配置请求。</param>
    private void RefreshSystemState(EngineRequest current)
    {
        devices = catalog.ReadInputDevices();
        var fixedChoices = MacOsDeviceCatalog.ToMicrophoneChoices(devices);
        var defaultUid = devices.FirstOrDefault(x => x.IsDefault)?.Uid;
        var activeUids = devices.Where(x => x.IsRunningSomewhere).Select(x => x.Uid);
        // 自身尚未打开麦克风时，若有设备被占用则表明外部语音/会议软件正在通话。
        externalMicActive = micCapture is null
            ? devices.Any(x => x.IsRunningSomewhere)
            : devices.Any(x => x.IsRunningSomewhere && x.Uid != activeMicUid) || voiceApps.Count > 0;
        var autoChoice = MicrophoneRouting.Choose(fixedChoices, activeUids, defaultUid, defaultUid, defaultUid);
        microphones = [autoChoice, .. fixedChoices];

        var (runningVoice, runningPlayers) = catalog.ReadRunningApplications();
        voiceApps = runningVoice;
        players = runningPlayers;
        sources = players.Select(p => new AudioChoice(
            p.Key,
            p.SupportsPerAppVolume ? p.Name : $"{p.Name}（暂不支持独立调音）",
            p.Key)).ToArray();

        if (!current.Enabled)
        {
            return;
        }

        ResolveActivePlayer(current.Settings);
    }

    /// <summary>按手动指定或自动播放探测锁定当前可控的 macOS 播放器会话。</summary>
    /// <param name="settings">当前生效配置。</param>
    private void ResolveActivePlayer(DuckingSettings settings)
    {
        MacOsPlayerDescriptor? chosen = null;
        float? observedVolume = null;
        if (settings.Music is not null)
        {
            var match = players.FirstOrDefault(p => p.Key == settings.Music.Key && p.SupportsPerAppVolume);
            if (match is not null)
            {
                var (_, vol) = playerController.QueryState(match);
                chosen = match;
                observedVolume = vol;
            }
        }
        else
        {
            foreach (var candidate in players.Where(p => p.SupportsPerAppVolume))
            {
                var (playing, vol) = playerController.QueryState(candidate);
                if (playing || activePlayerSession?.Descriptor.Key == candidate.Key)
                {
                    chosen = candidate;
                    observedVolume = vol;
                    break;
                }
            }
        }

        if (chosen is null)
        {
            RestoreActivePlayer();
            return;
        }

        if (activePlayerSession is null || activePlayerSession.Descriptor.Key != chosen.Key)
        {
            RestoreActivePlayer();
            activePlayerSession = new MacOsPlayerSession(chosen, playerController, observedVolume ?? 1f);
        }
        else if (observedVolume is float vol && !lease.HasWrite)
        {
            activePlayerSession.SyncObservedVolume(vol);
        }
    }

    /// <summary>推进一次语音检测、降音包络与界面状态快照发布。</summary>
    /// <param name="current">当前配置请求。</param>
    /// <param name="now">单调时钟毫秒数。</param>
    private void Advance(EngineRequest current, long now)
    {
        var config = current.Settings;
        if (!current.Enabled || config.Validate() is not null)
        {
            StopMicrophone();
            RestoreActivePlayer();
            envelope.Reset(now);
            snapshot = new(
                microphones,
                sources,
                "已暂停",
                "已暂停",
                "已暂停",
                CallStatus: "已暂停",
                Discovery: FormatDiscovery(config),
                MusicTarget: FormatMusicTarget(config));
            return;
        }

        var micStatus = UpdateMicrophone(config, current.AllowExplicitInput, now);
        var micSpeech = micCapture?.Speaking == true;
        envelope.Tick(now, micSpeech, config.RemainingPercent / 100.0, config.HoldMilliseconds, config.RestoreMilliseconds);

        if (activePlayerSession is not null)
        {
            if (envelope.Gain < 1)
            {
                lease.Apply(activePlayerSession, envelope.Gain);
            }
            else if (lease.HasWrite)
            {
                lease.Restore(activePlayerSession);
            }
        }

        var statusText = activePlayerSession is null
            ? "已启用 · 等待可控音乐"
            : lease.HasWrite
                ? $"{(envelope.IsHolding ? "音乐已压低" : "音乐正在恢复")} · 保留约 {envelope.Gain:P0}"
                : "已启用 · 等待语音";

        var assistantNames = voiceApps.Where(x => !x.IsCall).Select(x => x.Name).ToArray();
        var callNames = voiceApps.Where(x => x.IsCall).Select(x => x.Name).ToArray();
        var assistantStatus = assistantNames.Length > 0
            ? $"{string.Join("、", assistantNames)} · 已识别（本地麦克风检测）"
            : "等待助手应用";
        var callStatus = callNames.Length > 0
            ? $"{string.Join("、", callNames)} · {(externalMicActive ? "通话中" : "已运行")}"
            : "等待会议或通话应用";

        var volumeText = DescribeActiveVolume(config.RemainingPercent);
        snapshot = new(
            microphones,
            sources,
            statusText,
            micSpeech ? micStatus + " · 正在说话" : micStatus,
            assistantStatus,
            micSpeech,
            false,
            callStatus,
            false,
            FormatDiscovery(config),
            FormatMusicTarget(config),
            volumeText);
    }

    /// <summary>按安全输入规则开启或释放 macOS 麦克风捕获，仅在检测到语音应用或通话占用时打开物理麦。</summary>
    /// <param name="config">当前生效配置。</param>
    /// <param name="allowExplicitInput">是否允许手动启用的非实体输入。</param>
    /// <param name="now">单调时钟毫秒数。</param>
    /// <returns>供界面显示的麦克风状态文本。</returns>
    private string UpdateMicrophone(DuckingSettings config, bool allowExplicitInput, long now)
    {
        var device = microphones.FirstOrDefault(x => x.Key == config.Microphone?.Key);
        var endpoint = MicrophoneRouting.ResolveCaptureEndpoint(device, allowExplicitInput);
        var shouldListen = !config.AutoDetect || voiceApps.Count > 0 || externalMicActive;
        if (endpoint is null || !shouldListen)
        {
            StopMicrophone();
            return config.Microphone is null
                ? "已关闭"
                : endpoint is null
                    ? device?.Key == "default" ? "无可确认的非蓝牙输入" : "待手动启用所选麦克风"
                    : "等待语音应用或通话活动 · 麦克风未打开";
        }

        if (micCapture is null || activeMicUid != endpoint || (micCapture.State == CaptureState.Failed && now >= retryMicAt))
        {
            micCapture?.Dispose();
            micCapture = new MacOsSpeechCapture(endpoint, config.MicFloorDb);
            activeMicUid = endpoint;
            retryMicAt = now + 8000;
        }

        return micCapture.State switch
        {
            CaptureState.Ready => device!.Label,
            CaptureState.Failed => micCapture.Error + " · 将重试",
            _ => "正在打开麦克风"
        };
    }

    /// <summary>生成自动发现的应用摘要文本。</summary>
    /// <param name="config">当前配置。</param>
    /// <returns>界面发现文本。</returns>
    private string FormatDiscovery(DuckingSettings config)
    {
        if (!config.AutoDetect)
        {
            return "自动识别已关闭";
        }

        return voiceApps.Count > 0
            ? string.Join(" · ", voiceApps.Select(x => x.Name).Distinct())
            : "等待常见 AI 助手或会议应用";
    }

    /// <summary>生成当前受控媒体目标描述文本。</summary>
    /// <param name="config">当前配置。</param>
    /// <returns>媒体目标状态文本。</returns>
    private string FormatMusicTarget(DuckingSettings config)
    {
        if (activePlayerSession is not null)
        {
            var mode = config.Music is null ? "自动" : "手动";
            return $"{mode} · {activePlayerSession.Descriptor.Name} · macOS";
        }

        var unsupported = players.Where(p => !p.SupportsPerAppVolume).Select(p => p.Name).ToArray();
        if (unsupported.Length > 0)
        {
            return $"已检测到 {string.Join("、", unsupported)}（macOS 暂仅支持 Apple Music / Spotify / VLC 独立调音）";
        }

        return "等待播放中的 Apple Music、Spotify 或 VLC";
    }

    /// <summary>格式化当前受控播放器的基准、实时和降音目标音量。</summary>
    /// <param name="remainingPercent">说话时保留比例，单位百分比。</param>
    /// <returns>音量详情文本。</returns>
    private string DescribeActiveVolume(int remainingPercent)
    {
        if (activePlayerSession is null)
        {
            return "";
        }

        var actual = activePlayerSession.Volume;
        var baseline = lease.Baseline ?? actual;
        var target = baseline * remainingPercent / 100f;
        return lease.Overridden
            ? $"媒体音量 {actual:P0} · 本轮按手动音量"
            : $"原音量 {baseline:P0} · 当前 {actual:P0} · 说话目标 {target:P0}（保留 {remainingPercent}%）";
    }

    /// <summary>释放当前活动的 macOS 麦克风捕获实例。</summary>
    private void StopMicrophone()
    {
        micCapture?.Dispose();
        micCapture = null;
        activeMicUid = null;
        retryMicAt = 0;
    }

    /// <summary>若当前对 macOS 播放器写入过衰减音量，立即恢复其原始音量基准。</summary>
    private void RestoreActivePlayer()
    {
        if (activePlayerSession is not null && lease.HasWrite)
        {
            lease.Restore(activePlayerSession);
        }

        activePlayerSession = null;
    }

    /// <summary>退出时停止后台循环、关闭麦克风并恢复受控播放器音量。</summary>
    public void Dispose()
    {
        stop.Cancel();
        worker.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
