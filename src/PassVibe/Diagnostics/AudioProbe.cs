using System.Runtime.Versioning;
using System.Text.Json;
using PassVibe.Audio.Detection;
using PassVibe.Audio.MacOs;
using PassVibe.Audio.Windows;

namespace PassVibe.Diagnostics;

internal static class AudioProbe
{
    /// <summary>在后台只读枚举当前操作系统的输入和播放会话。不启动捕获，不写入音量。</summary>
    /// <param name="path">输出诊断 JSON 的本地路径。</param>
    /// <returns>成功为零，错误为一。</returns>
    public static int Write(string path)
    {
        if (OperatingSystem.IsMacOS())
        {
            return WriteMacOs(path);
        }

        if (OperatingSystem.IsWindows())
        {
            return WriteWindows(path);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(new { Error = "当前系统暂不支持音频诊断。" }));
        return 1;
    }

    /// <summary>在后台只读枚举真实 Windows 输入和播放会话。不启动捕获，不写入音量。</summary>
    /// <param name="path">输出诊断 JSON 的本地路径。</param>
    /// <returns>成功为零，错误为一。</returns>
    [SupportedOSPlatform("windows")]
    private static int WriteWindows(string path)
    {
        try
        {
            var result = Task.Run(() =>
            {
                using var catalog = new AudioCatalog();
                var sessions = catalog.ReadPlayback();
                try
                {
                    var tree = ProcessTree.Read();
                    var microphones = catalog.ReadMicrophones();
                    var recordings = catalog.ReadRecordingSessions();
                    var plan = AutomaticSourcePlan.Resolve(tree, sessions, recordings.Select(x => x.ProcessId).ToHashSet());
                    var known = sessions.Where(x => !plan.Protected.Contains(x.Instance)
                        && AutomaticMusicTarget.IsKnownPlayer(tree.Executable(x.ProcessId))).ToArray();
                    var autoInput = MicrophoneRouting.Choose(microphones, recordings.Where(x => tree.FindOwner(x.ProcessId) is not null)
                        .Select(x => x.EndpointId), catalog.ConsoleInput, catalog.CommunicationsInput, catalog.MultimediaInput);
                    var selected = ProbeAutomaticTarget(known);
                    return new
                    {
                        WindowsBuild = Environment.OSVersion.Version.Build,
                        Microphones = microphones.Select(x => x.Label).ToArray(),
                        SafePhysicalInputs = microphones.Where(x => x.IsPhysicalInput).Select(x => x.Label).ToArray(),
                        WindowsDefaultMicrophone = microphones.FirstOrDefault(x => x.Key == catalog.ConsoleInput)?.Label,
                        AutomaticMicrophone = autoInput.Label,
                        EligiblePlayers = known.Select(x => new { x.Name, x.Device }).ToArray(),
                        ActiveAutomaticPlayer = selected is null ? null : new { selected.Name, selected.Device },
                        Sessions = sessions.Select(x => new { x.Name, x.Device, x.ProcessId, x.HasSingleOwner,
                            VoiceRole = tree.FindOwner(x.ProcessId)?.App.Name, x.IsRenderActive, x.Volume, x.Peak }).ToArray(),
                        AutomaticVoiceDiscovery = plan.Description,
                        AutomaticVoiceSources = plan.Sources.Select(x => new { x.Name, x.Session.Device, x.Session.ProcessId, x.Owner,
                            x.HasRecording }).ToArray(),
                        ActiveRecordingSessions = recordings.Select(x =>
                        {
                            var owner = tree.FindOwner(x.ProcessId);
                            return new { x.ProcessId, Executable = tree.Executable(x.ProcessId), VoiceRole = owner?.App.Name,
                                Owner = owner?.Root, Device = microphones.FirstOrDefault(mic => mic.Key == x.EndpointId)?.Label };
                        }).ToArray(),
                        ActiveCaptureProcessCount = recordings.Select(x => x.ProcessId).Distinct().Count(),
                        ProcessTree = tree.Available,
                        catalog.PlaybackWarning
                    };
                }
                finally
                {
                    foreach (var session in sessions)
                    {
                        session.Dispose();
                    }
                }
            }).GetAwaiter().GetResult();

            File.WriteAllText(path, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { Error = ex.Message, ex.HResult, Stack = ex.StackTrace }));
            return 1;
        }
    }

    /// <summary>以只读方式复用实际选择算法观察当前播放器，覆盖默认的持续信号确认时间。</summary>
    /// <param name="sessions">通过进程身份和语音保护筛选的会话。</param>
    /// <returns>确认正在播放的唯一会话，或在无足够信号时返回空。</returns>
    private static PlaybackSession? ProbeAutomaticTarget(PlaybackSession[] sessions)
    {
        var selector = new AutomaticMusicTarget();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < 520 && sessions.Length != 0)
        {
            var signals = sessions.Select(x => new MusicActivity(x, x.Peak >= 0.003f)).ToArray();
            var eligible = selector.Select(watch.ElapsedMilliseconds, signals, false);
            if (eligible is not null)
            {
                return eligible;
            }

            Thread.Sleep(45);
        }

        return null;
    }

    /// <summary>在 macOS 上只读枚举 CoreAudio 输入设备、运行中语音应用和媒体播放器，不写入音量。</summary>
    /// <param name="path">输出诊断 JSON 的本地路径。</param>
    /// <returns>成功为零，错误为一。</returns>
    private static int WriteMacOs(string path)
    {
        try
        {
            var catalog = new MacOsDeviceCatalog();
            var devices = catalog.ReadInputDevices();
            var choices = MacOsDeviceCatalog.ToMicrophoneChoices(devices);
            var defaultUid = devices.FirstOrDefault(x => x.IsDefault)?.Uid;
            var activeUids = devices.Where(x => x.IsRunningSomewhere).Select(x => x.Uid);
            var autoInput = MicrophoneRouting.Choose(choices, activeUids, defaultUid, defaultUid, defaultUid);
            var (voiceApps, players) = catalog.ReadRunningApplications();
            var result = new
            {
                Platform = "macOS",
                OsVersion = Environment.OSVersion.VersionString,
                Microphones = choices.Select(x => x.Label).ToArray(),
                SafePhysicalInputs = choices.Where(x => x.IsPhysicalInput).Select(x => x.Label).ToArray(),
                AutomaticMicrophone = autoInput.Label,
                VoiceApps = voiceApps.Select(x => new { x.Name, x.IsCall }).ToArray(),
                Players = players.Select(x => new { x.Name, x.SupportsPerAppVolume }).ToArray()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { Error = ex.Message, Stack = ex.StackTrace }));
            return 1;
        }
    }
}
