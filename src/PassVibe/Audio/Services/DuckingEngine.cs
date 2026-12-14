using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PassVibe.Audio.Control;
using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Services;

[SupportedOSPlatform("windows")]
internal sealed class DuckingEngine : IDuckingEngine
{
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private readonly DuckEnvelope envelope = new();
    private readonly SessionVolumes volumes = new();
    private readonly AutomaticMusicTarget automaticMusic = new();
    private readonly ConversationGate conversations = new();
    private readonly CallInputMeter callInputMeter = new();
    private readonly RenderTransitions renderTransitions = new();
    private readonly Dictionary<uint, SpeechCapture> assistantCaptures = [];
    private readonly Dictionary<string, PeakGate> peakGates = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> recentPeerActivity = new(StringComparer.Ordinal);
    private PlaybackSession[] sessions = [];
    private AudioChoice[] sources = [];
    private AudioChoice[] microphones = [];
    private AudioChoice[] fixedInputs = [];
    private string? consoleInput;
    private string? communicationsInput;
    private string? multimediaInput;
    private ResolvedAudioSource[] monitored = [];
    private PlaybackSession[] music = [];
    private PlaybackSession[] manualCandidates = [];
    private PlaybackSession[] autoCandidates = [];
    private uint[] processSources = [];
    private ProcessTree? tree;
    private RecordingSession[] recording = [];
    private HashSet<string> communicationSessions = new(StringComparer.Ordinal);
    private SpeechCapture? micCapture;
    private string? micDeviceId;
    private long retryMicAt;
    private long retryAssistantAt;
    private bool overlap;
    private uint[] confirmedOwners = [];
    private HashSet<string> protectedSessions = new(StringComparer.Ordinal);
    private bool processLoopback;
    private string discovery = "";
    private string? playbackWarning;
    private string volumeLabel = "";
    private string? measuredSession;
    private int measuredPercent;
    private long nextVolumeRead;
    private volatile EngineRequest request = new(new DuckingSettings(), false);
    private volatile EngineSnapshot snapshot = new([], [], "已暂停", "已暂停", "已暂停");
    private int refreshRequested = 1;

    /// <summary>启动后台声音枚举。初始暂停，不打开麦克风或写入会话。</summary>
    public DuckingEngine() => worker = Task.Run(WorkAsync);

    /// <summary>音频线程发布的最新只读界面状态及选项。</summary>
    public EngineSnapshot Snapshot => snapshot;

    /// <summary>将应用或暂停请求交给后台线程。只改降音参数时保留会话的实际原音量。</summary>
    /// <param name="settings">已经过界面校验的参数。</param>
    /// <param name="enabled">启用检测和自动降音时为真。</param>
    /// <param name="allowExplicitInput">本次运行中用户是否明确启用了手动输入。</param>
    public void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false) =>
        request = new EngineRequest(settings.Normalize(), enabled, allowExplicitInput);

    /// <summary>在后台下一轮立即重新读取音频设备与会话。</summary>
    public void Refresh() => Interlocked.Exchange(ref refreshRequested, 1);

    /// <summary>在同一后台循环中串行维护 Windows 会话控制、渐变和恢复。</summary>
    /// <returns>退出并释放持有的声音会话后完成。</returns>
    private async Task WorkAsync()
    {
        try
        {
            using var catalog = new AudioCatalog();
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(15));
            var time = Stopwatch.StartNew();
            EngineRequest? previous = null;
            var refreshAt = 0L;
            var inputRefreshAt = 0L;
            var reportAt = 0L;
            do
            {
                var now = time.ElapsedMilliseconds;
                var current = request;
                var changed = !ReferenceEquals(previous, current);
                if (changed)
                {
                    var roleChanged = previous is null || !current.Enabled || !previous.Enabled
                        || previous.Settings.Assistant?.Key != current.Settings.Assistant?.Key
                        || previous.Settings.AutoDetect != current.Settings.AutoDetect;
                    if (roleChanged)
                    {
                        StopCapture();
                        retryMicAt = retryAssistantAt = 0;
                    }
                    else
                    {
                        if (previous!.Settings.Microphone?.Key != current.Settings.Microphone?.Key
                            || previous.Settings.MicFloorDb != current.Settings.MicFloorDb
                            || previous.AllowExplicitInput != current.AllowExplicitInput)
                        {
                            StopMicrophone();
                        }

                        if (previous.Settings.AssistantFloorDb != current.Settings.AssistantFloorDb)
                        {
                            StopPeerCaptures();
                            retryAssistantAt = 0;
                        }
                    }

                    if (roleChanged || previous!.Settings.Music?.Key != current.Settings.Music?.Key)
                    {
                        automaticMusic.Reset();
                        volumes.Update(sessions, [], 1);
                        envelope.Reset(now);
                    }

                    previous = current;
                }

                var requested = Interlocked.Exchange(ref refreshRequested, 0) != 0;
                var refresh = changed || requested || now >= refreshAt;
                if (refresh)
                {
                    try
                    {
                        if (requested)
                        {
                            catalog.InvalidateDeviceMetadata();
                        }

                        var updateInputs = requested || now >= inputRefreshAt;
                        if (updateInputs)
                        {
                            inputRefreshAt = now + 1100;
                        }

                        RefreshCatalog(catalog, updateInputs, current.Enabled, now);
                    }
                    catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
                    {
                        // 音频服务切换时保留旧句柄供恢复，下一次刷新会重新查询。
                        recording = [];
                        playbackWarning = $"Windows 音频暂不可访问 (0x{ex.HResult:X8})";
                    }
                    var active = current.Enabled && current.Settings.Validate() is null;
                    Plan(active ? current.Settings : null);
                    // 从枚举结束后安排下一次刷新，避免慢查询连续占用降音和恢复的节拍。
                    refreshAt = time.ElapsedMilliseconds + (current.Enabled ? 200 : 1250);
                }

                now = time.ElapsedMilliseconds;
                var report = changed || requested || now >= reportAt;
                Advance(current, now, report);
                if (report)
                {
                    reportAt = now + 100;
                }
            }
            while (await timer.WaitForNextTickAsync(stop.Token).ConfigureAwait(false));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // 统一在 finally 恢复仍由工具控制的会话。
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            snapshot = new(microphones, sources, $"Windows 音频服务错误 (0x{ex.HResult:X8})", "已停止", "已停止");
        }
        finally
        {
            StopCapture();
            volumes.Update(sessions, [], 1);
            foreach (var session in sessions)
            {
                session.Dispose();
            }
        }
    }

    /// <summary>原子替换设备和会话列表，并在旧会话离开前尝试恢复其音量。</summary>
    /// <param name="catalog">与后台工作循环同寿命的 Windows 枚举器。</param>
    /// <param name="updateInputs">是否刷新较少变化的麦克风设备树和默认角色。</param>
    /// <param name="enabled">启用时才读其它应用的当前录音会话。</param>
    /// <param name="now">本轮观测时的单调时间。</param>
    private void RefreshCatalog(AudioCatalog catalog, bool updateInputs, bool enabled, long now)
    {
        if (updateInputs)
        {
            fixedInputs = catalog.ReadMicrophones();
            consoleInput = catalog.ConsoleInput;
            communicationsInput = catalog.CommunicationsInput;
            multimediaInput = catalog.MultimediaInput;
        }

        var updated = catalog.ReadPlayback();
        volumes.RestoreMissing(sessions, updated);
        foreach (var session in sessions)
        {
            session.Dispose();
        }

        sessions = updated;
        renderTransitions.Update(sessions, now);
        sources = AudioCatalog.MakeChoices(sessions);
        recording = enabled ? catalog.ReadRecordingSessions() : [];
        communicationSessions = catalog.CommunicationSessions.ToHashSet(StringComparer.Ordinal);
        playbackWarning = catalog.PlaybackWarning;
    }

    /// <summary>从最新快照选出两种角色，并判断进程回录会不会混入未选中的会话。</summary>
    /// <param name="settings">已启用的配置，暂停时为空。</param>
    private void Plan(DuckingSettings? settings)
    {
        monitored = [];
        music = [];
        manualCandidates = [];
        autoCandidates = [];
        processSources = [];
        protectedSessions = new HashSet<string>(StringComparer.Ordinal);
        overlap = false;
        tree = null;
        if (settings is null)
        {
            discovery = "启用后识别常见桌面来源";
            SetMicrophoneChoices([]);
            return;
        }

        tree = ProcessTree.Read();
        var automatic = AutomaticSourcePlan.Resolve(tree, sessions, recording.Select(x => x.ProcessId).ToHashSet());
        discovery = settings.AutoDetect ? automatic.Description : "自动识别已关闭";
        var manual = AudioCatalog.Select(settings.Assistant, sessions);
        var selected = settings.AutoDetect
            ? automatic.Sources.ToDictionary(x => x.Session.Instance, StringComparer.Ordinal)
            : new Dictionary<string, ResolvedAudioSource>(StringComparer.Ordinal);
        foreach (var session in manual)
        {
            if (!session.HasSingleOwner)
            {
                continue;
            }

            var owner = tree.FindOwner(session.ProcessId);
            var root = owner?.Root ?? session.ProcessId;
            var paired = recording.Any(input => tree.Includes(root, input.ProcessId));
            selected[session.Instance] = new ResolvedAudioSource(session, (owner?.App.Name ?? session.Name) + "（手动）",
                owner?.App.IsCallClient == true, root, paired, owner is not null,
                ConfirmsCallWithActiveDuplex: owner?.App.ConfirmsCallWithActiveDuplex == true);
        }

        monitored = selected.Values.Select(source => source with
        {
            IsCommunicationsStream = communicationSessions.Contains(source.Session.NativeInstanceId) || recording.Any(input =>
                communicationSessions.Contains(input.InstanceId) && tree.Includes(source.Owner, input.ProcessId))
        }).ToArray();
        protectedSessions = automatic.Protected;
        protectedSessions.UnionWith(manual.Select(x => x.Instance));
        var voiceRoots = monitored.Select(x => x.Owner).ToHashSet();
        protectedSessions.UnionWith(sessions.Where(s => voiceRoots.Any(root => tree.Includes(root, s.ProcessId)))
            .Select(x => x.Instance));
        manualCandidates = AudioCatalog.Select(settings.Music, sessions);
        overlap = manualCandidates.Any(x => !x.HasSingleOwner || protectedSessions.Contains(x.Instance));
        var callInputs = recording.Where(input =>
            (settings.AutoDetect && tree.FindOwner(input.ProcessId) is not null)
            || manual.Any(x => tree.Includes(x.ProcessId, input.ProcessId) || tree.Includes(input.ProcessId, x.ProcessId)));
        SetMicrophoneChoices(callInputs.Select(x => x.EndpointId));
        if (settings.Music is null)
        {
            autoCandidates = sessions.Where(x => x.HasSingleOwner && !protectedSessions.Contains(x.Instance)
                && AutomaticMusicTarget.IsKnownPlayer(tree.Executable(x.ProcessId))).ToArray();
        }

        processLoopback = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);
        var candidates = monitored.Select(x => x.Session.ProcessId).Distinct().Where(pid =>
            processLoopback && tree.Available && !sessions.Any(x => tree.Includes(pid, x.ProcessId)
                && !selected.ContainsKey(x.Instance))
                && monitored.Where(x => tree.Includes(pid, x.Session.ProcessId)).Select(x => x.IsCall).Distinct().Count() == 1).ToArray();
        processSources = candidates.Where(pid => !candidates.Any(parent => parent != pid && tree!.Includes(parent, pid))).ToArray();
    }

    /// <summary>发布自动和固定麦克风选项。自动项只会指向经过实体输入筛选的端点。</summary>
    /// <param name="voiceInputs">Windows 为通话或助手进程报告的输入端点。</param>
    private void SetMicrophoneChoices(IEnumerable<string> voiceInputs) =>
        microphones = [MicrophoneRouting.Choose(fixedInputs, voiceInputs, consoleInput, communicationsInput, multimediaInput), .. fixedInputs];

    /// <summary>推进一次检测和降音，根据设备可用性安全恢复，并发布用户看得见的状态。</summary>
    /// <param name="current">本轮启用标志和设置。</param>
    /// <param name="now">后台单调计时的毫秒数。</param>
    /// <param name="report">本轮是否生成界面快照。实际检测和控音保持原节拍。</param>
    private void Advance(EngineRequest current, long now, bool report)
    {
        var config = current.Settings;
        if (!current.Enabled || config.Validate() is not null || overlap)
        {
            StopCapture();
            envelope.Reset(now);
            var failed = volumes.Update(sessions, [], 1);
            if (!report)
            {
                return;
            }

            var status = overlap ? "音乐选择包含语音或共用会话 · 已暂停降音" : "已暂停";
            if (failed || volumes.HasPending)
            {
                status += " · 等待可用会话恢复音量";
            }

            snapshot = new(microphones, sources, status, "已暂停", "已暂停", Discovery: playbackWarning ?? discovery);
            return;
        }

        var musicTarget = UpdateMusicTarget(config, now, report);
        var (assistantSpeech, assistantStatus, callSpeech, callStatus) = UpdateSources(config, now, report);
        var (micSpeech, micStatus) = UpdateMicrophone(config, current.AllowExplicitInput, now);
        envelope.Tick(now, micSpeech || assistantSpeech || callSpeech, config.RemainingPercent / 100.0,
            config.HoldMilliseconds, config.RestoreMilliseconds);

        var writeFailed = volumes.Update(sessions, music, envelope.Gain, protectedSessions);
        if (!report)
        {
            return;
        }

        var amount = DescribeMusicVolume(config.RemainingPercent, now);
        var attenuating = volumes.IsAttenuating(music);
        var ratio = envelope.Gain.ToString("P0");
        var statusText = music.Length == 0 ? "已启用 · 等待可控音乐" :
            attenuating ? $"{(envelope.IsHolding ? "音乐已压低" : "音乐正在恢复")} · 保留约 {ratio}" :
            envelope.IsHolding ? "已检测到语音 · 音乐滑块未改动" : "已启用 · 等待语音";
        if (writeFailed)
        {
            statusText += " · 会话音量暂不可写";
        }

        snapshot = new(microphones, sources, statusText, micSpeech ? micStatus + " · 正在说话" : micStatus, assistantStatus, micSpeech, assistantSpeech,
            callStatus, callSpeech, playbackWarning ?? discovery, musicTarget, amount);
    }

    /// <summary>应用手动音乐范围，或依据实际播放峰值锁定唯一可确认的独立播放器。</summary>
    /// <param name="config">当前设置。未设置手动范围时使用自动选择。</param>
    /// <param name="now">供稳定选择和播放间隙判断的单调时钟。</param>
    /// <param name="report">是否需要格式化目标说明。</param>
    /// <returns>供界面展示的受控设备或等待原因，仅在生成快照时返回。</returns>
    private string UpdateMusicTarget(DuckingSettings config, long now, bool report)
    {
        var isManual = config.Music is not null;
        var candidates = isManual ? manualCandidates : autoCandidates;
        var signals = candidates.Select(session =>
        {
            try
            {
                return new MusicActivity(session, session.Peak >= 0.003f);
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
            {
                return new MusicActivity(session, false);
            }
        }).ToArray();
        var target = automaticMusic.Select(now, signals, envelope.Gain < 1);
        music = target is null ? [] : [target];
        if (!report)
        {
            return "";
        }

        return target is not null ? $"{(isManual ? "手动" : "自动")} · {target.Name} · {target.Device}" :
            automaticMusic.IsAmbiguous ? "同时检测到多个播放器，可手动指定一个目标" :
            isManual ? "等待所选音乐会话实际出声" : "等待可确认的独立播放器";
    }

    /// <summary>限频读取实际系统音量供界面核对，渐变循环本身继续按固定时钟工作。</summary>
    /// <param name="percent">当前设置的音乐保留比例，单位百分比。</param>
    /// <param name="now">单调时间，单位毫秒。</param>
    /// <returns>实际滑块与目标说明，没有已锁定会话时为空。</returns>
    private string DescribeMusicVolume(int percent, long now)
    {
        var target = music.FirstOrDefault();
        if (target is null)
        {
            measuredSession = null;
            return "";
        }

        if (now >= nextVolumeRead || measuredSession != target.Instance || measuredPercent != percent)
        {
            nextVolumeRead = now + 100;
            measuredSession = target.Instance;
            measuredPercent = percent;
            volumeLabel = volumes.Describe(target, percent);
        }

        return volumeLabel;
    }

    /// <summary>优先观察通话正在使用的麦克风端点，只有独立输入才打开本地语音采集流。</summary>
    /// <param name="config">当前的麦克风选择和输入门限。</param>
    /// <param name="allowExplicitInput">是否在本次运行中主动启用了固定风险输入。</param>
    /// <param name="now">用于设备故障重试的单调时间。</param>
    /// <returns>本地语音活动及解释当前麦克风检测方式的界面状态。</returns>
    private (bool Speech, string Status) UpdateMicrophone(DuckingSettings config, bool allowExplicitInput, long now)
    {
        var device = microphones.FirstOrDefault(x => x.Key == config.Microphone?.Key);
        var endpoint = MicrophoneRouting.ResolveCaptureEndpoint(device, allowExplicitInput);
        // 只有外部应用的真实通话证据允许打开工具话筒。播放器活动与工具自己的采集均不参与判定。
        if (endpoint is null || confirmedOwners.Length == 0)
        {
            StopMicrophone();
            return (false, config.Microphone is null ? "已关闭" : endpoint is null
                ? device?.Key == "default" ? "无可确认的非蓝牙输入 · 仅检测对端语音"
                    : device is null ? "等待所选麦克风 · 仅检测对端语音" : "待手动启用所选麦克风 · 仅检测对端语音"
                : "等待实时通话确认 · 麦克风未打开");
        }

        // 通话已经占用该输入时只读系统峰值，避免另开采集流干扰应用正在使用的音频设备。
        if (recording.Any(input => input.EndpointId == endpoint
            && confirmedOwners.Any(owner => tree!.Includes(owner, input.ProcessId))))
        {
            CloseMicrophoneCapture();
            var (speech, error) = callInputMeter.Read(endpoint, config.MicFloorDb, now);
            return (speech, error ?? device!.Label + " · 通话麦克风电平");
        }

        callInputMeter.Reset();
        if (micCapture is null || micDeviceId != endpoint || (micCapture.State == CaptureState.Failed && now >= retryMicAt))
        {
            micCapture?.Dispose();
            micCapture = new SpeechCapture(endpoint, 0, config.MicFloorDb);
            micDeviceId = endpoint;
            retryMicAt = now + 8000;
        }

        var status = micCapture.State switch
        {
            CaptureState.Ready => device!.Label,
            CaptureState.Failed => micCapture.Error + " · 将重试",
            _ => "正在打开麦克风"
        };
        return (micCapture.Speaking, status);
    }

    /// <summary>分别评估对端活动和己方开麦证据，进程回录只在已出现真实播放后才启动。</summary>
    /// <param name="config">助手的输入门限。</param>
    /// <param name="now">单调时钟毫秒数。</param>
    /// <param name="report">是否为界面快照聚合并格式化检测方式。</param>
    /// <returns>助手和通话两组的实时语音状态，以及限频生成的检测方式。</returns>
    private (bool AssistantSpeech, string AssistantStatus, bool CallSpeech, string CallStatus) UpdateSources(DuckingSettings config, long now, bool report)
    {
        var level = Math.Pow(10, config.AssistantFloorDb / 20.0);
        var observed = monitored.Select(source => ObservePeer(source, level)).ToArray();
        var activeIds = monitored.Select(x => x.Session.Instance).ToHashSet(StringComparer.Ordinal);
        foreach (var key in peakGates.Keys.Where(x => !activeIds.Contains(x)).ToArray())
        {
            peakGates.Remove(key);
        }

        foreach (var key in recentPeerActivity.Keys.Where(x => !activeIds.Contains(x)).ToArray())
        {
            recentPeerActivity.Remove(key);
        }

        foreach (var observation in observed)
        {
            if (observation.Audible)
            {
                recentPeerActivity[observation.Source.Session.Instance] = now;
            }
        }

        UpdatePeerCaptures(observed, config.AssistantFloorDb, now);
        var results = observed.Select(x => ReadPeer(x, now)).ToArray();
        confirmedOwners = conversations.Update(now, results.Select(x => x.Evidence).ToArray());
        if (!report)
        {
            return (Array.Exists(results, x => x.Speech && !x.Source.IsCall), "",
                Array.Exists(results, x => x.Speech && x.Source.IsCall), "");
        }

        var (assistantSpeech, assistantStatus) = ReportRole(false, results);
        var (callSpeech, callStatus) = ReportRole(true, results);
        return (assistantSpeech, assistantStatus, callSpeech, callStatus);
    }

    /// <summary>在同一时点读 Windows 的播放状态和峰值，不打开任何捕获。</summary>
    /// <param name="source">已经核对进程角色的播放会话。</param>
    /// <param name="level">筛选有效信号的线性门限。</param>
    /// <returns>用于回录准备或检测的只读观察。</returns>
    private static PeerAudioObservation ObservePeer(ResolvedAudioSource source, double level)
    {
        try
        {
            var audible = source.Session.Peak >= level;
            return new PeerAudioObservation(source, audible, audible || source.Session.IsRenderActive);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            return new PeerAudioObservation(source, false, false);
        }
    }

    /// <summary>仅在独立对端确有播放时启动进程回录，短暂停顿内复用已有客户端。</summary>
    /// <param name="observed">该轮的对端会话观察。</param>
    /// <param name="floor">进程语音检测的最低电平，单位 dBFS。</param>
    /// <param name="now">用于空闲释放及失败重试的时钟。</param>
    private void UpdatePeerCaptures(PeerAudioObservation[] observed, int floor, long now)
    {
        var desired = processSources.Where(pid => observed.Any(item => tree!.Includes(pid, item.Source.Session.ProcessId)
            && (item.Audible || (assistantCaptures.ContainsKey(pid) && (confirmedOwners.Contains(item.Source.Owner)
                || (recentPeerActivity.TryGetValue(item.Source.Session.Instance, out var seen) && now - seen < 1650)))))).ToHashSet();

        foreach (var pid in assistantCaptures.Keys.Where(x => !desired.Contains(x)).ToArray())
        {
            assistantCaptures[pid].Dispose();
            assistantCaptures.Remove(pid);
        }

        foreach (var pid in desired)
        {
            if (!assistantCaptures.ContainsKey(pid))
            {
                assistantCaptures.Add(pid, new SpeechCapture(null, pid, floor));
            }
        }

        if (now >= retryAssistantAt && assistantCaptures.Values.Any(x => x.State == CaptureState.Failed))
        {
            retryAssistantAt = now + 8000;
            foreach (var pid in assistantCaptures.Where(x => x.Value.State == CaptureState.Failed && desired.Contains(x.Key))
                .Select(x => x.Key).ToArray())
            {
                assistantCaptures[pid].Dispose();
                assistantCaptures[pid] = new SpeechCapture(null, pid, floor);
            }
        }
    }

    /// <summary>优先使用本地语音识别，并用已核实来源的持续播放电平补足短词起点。</summary>
    /// <param name="observation">本轮的对端播放观察。</param>
    /// <param name="now">用于滤除短提示音的单调时钟。</param>
    /// <returns>对端活动、可见模式，以及与工具话筒无关的成立证据。</returns>
    private PeerAudioResult ReadPeer(PeerAudioObservation observation, long now)
    {
        var source = observation.Source;
        var root = processSources.FirstOrDefault(pid => tree!.Includes(pid, source.Session.ProcessId));
        assistantCaptures.TryGetValue(root, out var capture);
        var voice = capture?.Speaking == true;

        if (!peakGates.TryGetValue(source.Session.Instance, out var gate))
        {
            gate = new PeakGate(80);
            peakGates.Add(source.Session.Instance, gate);
        }

        var fasterSignal = gate.Tick(now, observation.Audible && source.HasRecording);
        var nativeSettled = capture is { State: CaptureState.Ready, HasProcessedAudio: true };
        // 峰值只触发降音。通话确认仍使用本地模型的语音结果或 Windows 通话证据。
        var levelFallback = !voice && fasterSignal && source.AllowsPeakDetection(nativeSettled, confirmedOwners.Contains(source.Owner));
        var mode = nativeSettled ? levelFallback ? "快速电平" : "本地语音" :
            capture is { State: CaptureState.Failed } ? source.HasRecording ? "会话峰值" : "等待可靠语音" :
            capture is not null ? levelFallback ? "启动峰值" : "启动回录" :
            observation.Audible && root == 0 ? source.HasRecording ? "会话峰值" : "会话无法隔离" :
            "等待播放";
        var evidence = new ConversationEvidence(source.Owner, source.HasRecording, observation.ActiveRender, voice,
            source.IsCommunicationsStream, source.KnownApplication ? renderTransitions.StartedAt(source.Session.Instance) : null,
            source.ConfirmsCallWithActiveDuplex);
        return new PeerAudioResult(source, voice || levelFallback, mode, evidence);
    }

    /// <summary>把对端判定聚合成界面显示的助手组或通话组。</summary>
    /// <param name="call">通话组为真，助手组为假。</param>
    /// <param name="results">本轮的所有对端判定。</param>
    /// <returns>组的语音活动和检测方式。</returns>
    private static (bool Speech, string Status) ReportRole(bool call, PeerAudioResult[] results)
    {
        var role = results.Where(x => x.Source.IsCall == call).ToArray();
        if (role.Length == 0)
        {
            return (false, call ? "等待 Windows 通话证据" : "等待助手播放会话");
        }

        var speaking = role.Where(x => x.Speech).Select(x => x.Source.Name).Distinct().ToArray();
        var names = speaking.Length > 0 ? string.Join("、", speaking) + " · 活动" :
            string.Join("、", role.Select(x => x.Source.Name).Distinct());
        return (speaking.Length > 0, names + " · " + string.Join(" / ", role.Select(x => x.Mode).Distinct()));
    }

    /// <summary>停止己方的通话电平观察及本地采集，清除上一设备的活动状态。</summary>
    private void StopMicrophone()
    {
        callInputMeter.Reset();
        CloseMicrophoneCapture();
    }

    /// <summary>立即取消本工具的己方麦克风流，清空旧设备和重试状态。</summary>
    private void CloseMicrophoneCapture()
    {
        micCapture?.Dispose();
        micCapture = null;
        micDeviceId = null;
        retryMicAt = 0;
    }

    /// <summary>取消已启动的所有对端捕获，清除短声音状态。</summary>
    private void StopPeerCaptures()
    {
        foreach (var capture in assistantCaptures.Values)
        {
            capture.Dispose();
        }

        assistantCaptures.Clear();
        peakGates.Clear();
        recentPeerActivity.Clear();
    }

    /// <summary>取消所有音频读取并撤销活动通话确认。</summary>
    private void StopCapture()
    {
        StopMicrophone();
        StopPeerCaptures();
        conversations.Reset();
        confirmedOwners = [];
    }

    /// <summary>退出时等待后台完成最终恢复并释放资源，不阻塞进行中的 COM 激活。</summary>
    public void Dispose()
    {
        stop.Cancel();
        worker.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
