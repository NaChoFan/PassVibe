using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

[SupportedOSPlatform("windows")]
internal sealed class AudioCatalog : IDisposable
{
    private readonly MMDeviceEnumerator enumerator = new();
    private readonly SessionQuery queries = new();
    private readonly EndpointNotifications endpointNotifications = new();
    private readonly Dictionary<string, AudioChoice> microphoneMetadata = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> playbackNames = new(StringComparer.Ordinal);
    private readonly bool watchesEndpoints;
    private int catalogVersion;

    /// <summary>订阅 Windows 设备变化，使会话刷新无需反复访问可能很慢的设备属性存储。</summary>
    public AudioCatalog()
    {
        try
        {
            watchesEndpoints = enumerator.RegisterEndpointNotificationCallback(endpointNotifications) >= 0;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            // 无法订阅时仍可读取设备，输入安全分类继续由实时枚举核对。
        }
    }

    /// <summary>无法读取任何播放端点时保留最近错误，供界面提示等待音频访问。</summary>
    public string? PlaybackWarning { get; private set; }

    /// <summary>Windows 当前默认输入端点标识，没有默认设备时为空。</summary>
    public string? ConsoleInput { get; private set; }

    /// <summary>最近一次枚举的 Windows 默认通讯输入标识，没有默认设备时为空。</summary>
    public string? CommunicationsInput { get; private set; }

    /// <summary>最近一次枚举的 Windows 默认多媒体输入标识，没有默认设备时为空。</summary>
    public string? MultimediaInput { get; private set; }

    /// <summary>最近一次读取的 Windows 通讯开始与结束通知对应的精确实例。</summary>
    public string[] CommunicationSessions => queries.CommunicationSessions;

    /// <summary>获取当前所有启用的 Windows 输入端点，允许选择固定设备。</summary>
    /// <returns>可用于设置界面的输入端点列表。</returns>
    public AudioChoice[] ReadMicrophones()
    {
        InvalidateDeviceMetadataIfChanged();
        var result = new List<AudioChoice>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (device)
            {
                var endpointId = device.ID;
                if (!microphoneMetadata.TryGetValue(endpointId, out var choice))
                {
                    choice = ReadMicrophoneMetadata(device, endpointId);
                    if (watchesEndpoints)
                    {
                        microphoneMetadata.Add(endpointId, choice);
                    }
                }

                result.Add(choice);
            }
        }

        ConsoleInput = ReadDefaultEndpoint(DataFlow.Capture, Role.Console);
        CommunicationsInput = ReadDefaultEndpoint(DataFlow.Capture, Role.Communications);
        MultimediaInput = ReadDefaultEndpoint(DataFlow.Capture, Role.Multimedia);
        queries.WatchCommunications(new[] { CommunicationsInput, ReadDefaultEndpoint(DataFlow.Render, Role.Communications) }.OfType<string>());
        return result.OrderBy(x => x.Label).ToArray();
    }

    /// <summary>清除设备名称和输入分类，供手动刷新以及系统变更通知使用。</summary>
    public void InvalidateDeviceMetadata()
    {
        microphoneMetadata.Clear();
        playbackNames.Clear();
    }

    /// <summary>跨线程通知只更新版本，在音频工作循环中处理缓存失效。</summary>
    private void InvalidateDeviceMetadataIfChanged()
    {
        var currentVersion = endpointNotifications.Version;
        if (catalogVersion != currentVersion)
        {
            catalogVersion = currentVersion;
            InvalidateDeviceMetadata();
        }
    }

    /// <summary>获取输入端点的名称、硬件类型及自动采集安全标记。</summary>
    /// <param name="device">正在枚举的输入设备。</param>
    /// <param name="endpointId">输入端点的稳定 Windows 标识。</param>
    /// <returns>供麦克风绑定及自动路由使用的设备选项。</returns>
    private static AudioChoice ReadMicrophoneMetadata(MMDevice device, string endpointId)
    {
        var label = device.FriendlyName;
        uint? formFactor = null;
        string? instanceId = null;
        try
        {
            var key = PropertyKeys.PKEY_AudioEndpoint_FormFactor;
            if (device.Properties.Contains(key) && device.Properties[key].Value is uint value)
            {
                formFactor = value;
            }

            instanceId = device.InstanceId;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or NotSupportedException)
        {
            // 部分驱动没有端点形态，继续按总线和名称判断，无法确认时保留手动选项。
        }

        var transport = EndpointDeviceTree.ReadInputTransport(endpointId, instanceId);
        var physical = MicrophoneRouting.IsPhysicalInput(transport, formFactor, label, device.DeviceFriendlyName ?? "");
        var caution = transport switch
        {
            InputTransport.Bluetooth => " · 蓝牙话筒，使用时可能降低耳机音质",
            InputTransport.Software => " · 虚拟输入，仅手动启用",
            _ => " · 传输方式未确认，仅手动启用"
        };
        return new AudioChoice(endpointId, physical ? label : label + caution,
            IsPhysicalInput: physical, RequiresExplicitCapture: !physical);
    }

    /// <summary>收集输入端点上处于活动状态的会话进程。只读会话信息，不打开麦克风。</summary>
    /// <returns>Windows 报告正在使用输入设备的进程 ID。</returns>
    public HashSet<uint> ReadActiveCaptureProcesses() => ReadRecordingSessions().Select(x => x.ProcessId).ToHashSet();

    /// <summary>读取活动录音会话与其硬件端点的关联，以便跟随通话设备。</summary>
    /// <returns>录音进程和实际端点列表，不读取任何音频样本。</returns>
    public RecordingSession[] ReadRecordingSessions()
    {
        var result = new HashSet<RecordingSession>();
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
        {
            using (device)
            {
                try
                {
                    var endpointId = device.ID;
                    foreach (var identity in queries.Read(endpointId))
                    {
                        using (var session = identity.Control)
                        {
                            var pid = identity.ProcessId;
                            if (identity.HasSingleOwner && pid != Environment.ProcessId
                                && session.State == AudioSessionState.AudioSessionStateActive)
                            {
                                result.Add(new RecordingSession(pid, endpointId, session.GetSessionInstanceIdentifier));
                            }
                        }
                    }
                }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
                {
                    // 设备不支持会话信息或被拔除时，其他设备仍可提供通话关联证据。
                }
            }
        }

        return result.ToArray();
    }

    /// <summary>查询指定 Windows 角色的当前默认端点。</summary>
    /// <param name="flow">录音或播放方向。</param>
    /// <param name="role">通讯或多媒体设备角色。</param>
    /// <returns>端点 ID，默认设备不存在时为空。</returns>
    private string? ReadDefaultEndpoint(DataFlow flow, Role role)
    {
        try
        {
            using var device = enumerator.GetDefaultAudioEndpoint(flow, role);
            return device.ID;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>读取全部启用的输出端点中尚未过期的应用会话。</summary>
    /// <returns>由调用方接管并释放的会话包装对象。</returns>
    public PlaybackSession[] ReadPlayback()
    {
        InvalidateDeviceMetadataIfChanged();
        var result = new List<PlaybackSession>();
        var successful = false;
        string? failure = null;
        foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (device)
            {
                try
                {
                    var deviceId = device.ID;
                    foreach (var identity in queries.Read(deviceId))
                    {
                        var session = ReadSession(identity, deviceId, device);
                        if (session is not null)
                        {
                            result.Add(session);
                        }
                    }

                    successful = true;
                }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
                {
                    // 端点可能正在切换或被驱动拔除。下一轮重新枚举，其余端点可以继续工作。
                    failure = $"暂时无法读取 Windows 播放会话 (0x{ex.HResult:X8})";
                }
            }
        }

        PlaybackWarning = successful ? null : failure;
        return result.DistinctBy(x => x.Instance).ToArray();
    }

    /// <summary>读取一个会话的稳定标识与显示名称。系统声音和工具自己的会话不能被选择。</summary>
    /// <param name="identity">Windows 当前返回的控制与原生进程归属信息。无法使用时由本方法释放。</param>
    /// <param name="deviceId">输出端点的标识。</param>
    /// <param name="device">允许在发现有效会话时按需读取名称的输出端点。</param>
    /// <returns>可用的应用会话，或在会话过期、消失时返回空。</returns>
    private PlaybackSession? ReadSession(SessionControlInfo identity, string deviceId, MMDevice device)
    {
        AudioSessionControl? control = identity.Control;
        try
        {
            var pid = identity.ProcessId;
            if (pid == 0 || pid == Environment.ProcessId || control.IsSystemSoundsSession
                || control.SimpleAudioVolume is null || control.AudioMeterInformation is null
                || control.State == AudioSessionState.AudioSessionStateExpired)
            {
                return null;
            }

            var sessionId = control.GetSessionIdentifier;
            var instanceId = control.GetSessionInstanceIdentifier;
            if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(instanceId))
            {
                return null;
            }

            var (name, appKey) = ReadProcess(pid, control.DisplayName);
            if (!playbackNames.TryGetValue(deviceId, out var deviceName))
            {
                // 只为真正拥有应用播放会话的设备读取代价较高的显示名称。
                deviceName = device.FriendlyName;
                playbackNames.Add(deviceId, deviceName);
            }

            var session = new PlaybackSession(deviceId + "|" + instanceId, "session:" + deviceId + "|" + sessionId,
                appKey, name, deviceName, pid, control, identity.HasSingleOwner);
            control = null;
            return session;
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            control?.Dispose();
        }
    }

    /// <summary>读取可验证的完整进程路径，避免同名应用被当作同一个应用。</summary>
    /// <param name="pid">Windows 提供的创建进程 ID。</param>
    /// <param name="displayName">Windows 会话显示名称，可能是资源引用或空值。</param>
    /// <returns>可读名称和可选的应用路径标识。</returns>
    private static (string Name, string? AppKey) ReadProcess(uint pid, string displayName)
    {
        string? appKey = null;
        var name = string.IsNullOrWhiteSpace(displayName) || displayName.StartsWith('@') ? null : displayName;
        try
        {
            using var process = Process.GetProcessById((int)pid);
            name ??= process.ProcessName;
            var path = process.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(path))
            {
                appKey = "app:" + path.ToUpperInvariant();
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception
            or UnauthorizedAccessException or NotSupportedException)
        {
            // 受保护或退出的进程仍可按会话标识选择，不创建模糊的应用选择。
        }

        return (name ?? $"进程 {pid}", appKey);
    }

    /// <summary>将 Windows 会话转换成界面所需的精确会话选项与明确的整个应用选项。</summary>
    /// <param name="sessions">当前播放会话。</param>
    /// <returns>按名称排序的可选来源。</returns>
    public static AudioChoice[] MakeChoices(PlaybackSession[] sessions)
    {
        var exact = sessions.GroupBy(x => x.SessionKey).SelectMany(group =>
        {
            var entries = group.ToArray();
            return entries.Select(session =>
            {
                var key = entries.Length == 1 ? session.SessionKey : "instance:" + session.Instance;
                var code = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(key)).AsSpan(0, 3));
                var scope = !session.HasSingleOwner ? "共用会话" : entries.Length == 1 ? "会话" : "当前实例";
                return new AudioChoice(key, $"{session.Name} · {scope} {code} · {session.Device}", session.AppKey);
            });
        });

        var apps = sessions.Where(x => x.AppKey is not null).GroupBy(x => x.AppKey!).Select(group =>
            new AudioChoice(group.Key, $"{Path.GetFileNameWithoutExtension(group.Key[4..])} · 整个应用 · {group.Key[4..]}", group.Key));
        return exact.Concat(apps).OrderBy(x => x.Label).ToArray();
    }

    /// <summary>匹配用户明确选择的范围。逻辑会话有多个实例时等待用户选定具体实例。</summary>
    /// <param name="choice">保存的会话或整个应用选项。</param>
    /// <param name="sessions">本次枚举发现的所有播放会话。</param>
    /// <returns>用户授权范围内可唯一判定的会话，或主动选中的整个应用。</returns>
    public static PlaybackSession[] Select(AudioChoice? choice, PlaybackSession[] sessions)
    {
        if (choice is null)
        {
            return [];
        }

        var selected = sessions.Where(session => choice.Key == session.SessionKey || choice.Key == session.AppKey
            || choice.Key == "instance:" + session.Instance).ToArray();
        return selected.Length <= 1 || choice.Key.StartsWith("app:") ? selected : [];
    }

    /// <summary>释放 Windows 音频设备枚举器。</summary>
    public void Dispose()
    {
        if (watchesEndpoints)
        {
            enumerator.UnregisterEndpointNotificationCallback(endpointNotifications);
        }

        queries.Dispose();
        enumerator.Dispose();
    }
}
