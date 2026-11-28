using System.Diagnostics;
using System.Runtime.InteropServices;
using PassVibe.Audio.Detection;
using PassVibe.Audio.Models;
using PassVibe.Audio.Windows;

namespace PassVibe.Audio.MacOs;

/// <summary>枚举 macOS CoreAudio 录音输入设备、正在运行的语音应用与媒体播放器。</summary>
internal sealed class MacOsDeviceCatalog
{
    private static readonly (string ProcessToken, string DisplayName, bool IsCallClient)[] KnownVoiceApps =
    [
        ("chatgpt", "ChatGPT", false),
        ("claude", "Claude", false),
        ("codex", "Codex", false),
        ("wechat", "微信", true),
        ("weixin", "微信", true),
        ("wecom", "企业微信", true),
        ("wxwork", "企业微信", true),
        ("tencentmeeting", "腾讯会议", true),
        ("wemeet", "腾讯会议", true),
        ("zoom.us", "Zoom", true),
        ("msteams", "Teams", true),
        ("microsoft teams", "Teams", true),
        ("facetime", "FaceTime", true)
    ];

    private static readonly (string ProcessToken, MacOsPlayerDescriptor Descriptor)[] KnownPlayers =
    [
        ("music", new("macos:app:Music", MacOsPlayerKind.AppleMusic, "Apple Music", "Music", true)),
        ("spotify", new("macos:app:Spotify", MacOsPlayerKind.Spotify, "Spotify", "Spotify", true)),
        ("vlc", new("macos:app:VLC", MacOsPlayerKind.Vlc, "VLC", "VLC", true)),
        ("qqmusic", new("macos:app:QQMusic", MacOsPlayerKind.QqMusic, "QQ音乐", "QQMusic", false)),
        ("neteasemusic", new("macos:app:NeteaseMusic", MacOsPlayerKind.NeteaseMusic, "网易云音乐", "NeteaseMusic", false)),
        ("iina", new("macos:app:IINA", MacOsPlayerKind.Iina, "IINA", "IINA", false))
    ];

    /// <summary>读取当前 macOS 所有带输入声道的 CoreAudio 设备及其传输安全属性。</summary>
    /// <returns>按系统顺序返回的录音设备数组；非 macOS 平台返回空数组。</returns>
    public MacOsInputDevice[] ReadInputDevices()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return [];
        }

        var defaultInputId = ReadDefaultInputDeviceId();
        var deviceIds = ReadAllDeviceIds();
        var results = new List<MacOsInputDevice>(deviceIds.Length);
        foreach (var id in deviceIds)
        {
            if (ReadInputChannelCount(id) <= 0)
            {
                continue;
            }

            var uid = ReadDeviceString(id, CoreAudioInterop.PropertyDeviceUid);
            if (string.IsNullOrWhiteSpace(uid))
            {
                uid = $"coreaudio:{id}";
            }

            var name = ReadDeviceString(id, CoreAudioInterop.PropertyObjectName);
            if (string.IsNullOrWhiteSpace(name))
            {
                name = $"音频输入 {id}";
            }

            var transportRaw = ReadDeviceUInt32(id, CoreAudioInterop.PropertyTransportType, CoreAudioInterop.ScopeGlobal);
            var transport = MacOsInputDevice.ClassifyTransport(transportRaw);
            var running = ReadDeviceUInt32(id, CoreAudioInterop.PropertyDeviceIsRunningSomewhere, CoreAudioInterop.ScopeInput) != 0;
            results.Add(new MacOsInputDevice(id, uid, name, transport, id == defaultInputId, running));
        }

        return [.. results];
    }

    /// <summary>将 CoreAudio 输入设备列表转换为供界面和路由模块使用的标准 <see cref="AudioChoice"/> 数组。</summary>
    /// <param name="devices">已读取的 macOS CoreAudio 输入设备。</param>
    /// <returns>带物理输入与风险标注的下拉框选项数组。</returns>
    public static AudioChoice[] ToMicrophoneChoices(MacOsInputDevice[] devices)
    {
        return devices.Select(device =>
        {
            var physical = MicrophoneRouting.IsPhysicalInput(device.Transport, 4, device.Name, "");
            var label = device.Transport == InputTransport.Bluetooth
                ? $"{device.Name}（蓝牙，可能降低播放音质）"
                : device.Name;
            return new AudioChoice(
                device.Uid,
                label,
                EndpointId: device.Uid,
                IsPhysicalInput: physical,
                RequiresExplicitCapture: !physical);
        }).ToArray();
    }

    /// <summary>扫描当前运行的进程，识别常见 AI 语音助手、会议通话客户端以及桌面媒体播放器。</summary>
    /// <returns>识别到的语音应用名称列表和运行中的媒体播放器描述列表。</returns>
    public (IReadOnlyList<(string Name, bool IsCall)> VoiceApps, MacOsPlayerDescriptor[] Players) ReadRunningApplications()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(process.ProcessName))
                    {
                        names.Add(process.ProcessName.Trim());
                    }
                }
                catch
                {
                    // 忽略无权限读取名称或已退出的瞬时进程。
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch
        {
            // 进程枚举失败时返回空集合，等待下一轮重试。
        }

        return MatchRunningApplications(names);
    }

    /// <summary>按进程名称集合匹配已知语音应用与媒体播放器，便于跨平台单元测试。</summary>
    /// <param name="processNames">当前运行进程的名称集合。</param>
    /// <returns>去重后的语音应用与媒体播放器列表。</returns>
    public static (IReadOnlyList<(string Name, bool IsCall)> VoiceApps, MacOsPlayerDescriptor[] Players) MatchRunningApplications(
        IEnumerable<string> processNames)
    {
        var voice = new Dictionary<string, bool>(StringComparer.Ordinal);
        var players = new Dictionary<string, MacOsPlayerDescriptor>(StringComparer.Ordinal);
        foreach (var raw in processNames)
        {
            var token = raw.Trim().ToLowerInvariant();
            if (token.Length == 0)
            {
                continue;
            }

            foreach (var candidate in KnownVoiceApps)
            {
                if (token == candidate.ProcessToken || token.Contains(candidate.ProcessToken, StringComparison.Ordinal))
                {
                    voice[candidate.DisplayName] = candidate.IsCallClient;
                }
            }

            foreach (var candidate in KnownPlayers)
            {
                if (token == candidate.ProcessToken)
                {
                    players[candidate.Descriptor.Key] = candidate.Descriptor;
                }
            }
        }

        return (voice.Select(x => (x.Key, x.Value)).ToArray(), players.Values.ToArray());
    }

    /// <summary>查询 macOS 当前系统默认输入设备的 CoreAudio 对象 ID。</summary>
    /// <returns>默认输入设备 ID，不可用时返回 0。</returns>
    private static uint ReadDefaultInputDeviceId()
    {
        var address = new CoreAudioPropertyAddress(
            CoreAudioInterop.PropertyDefaultInputDevice,
            CoreAudioInterop.ScopeGlobal,
            CoreAudioInterop.ElementMain);
        uint size = sizeof(uint);
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var status = CoreAudioInterop.AudioObjectGetPropertyData(
                CoreAudioInterop.SystemObjectId, ref address, 0, 0, ref size, buffer);
            return status == 0 ? (uint)Marshal.ReadInt32(buffer) : 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>查询系统中全部 CoreAudio 设备对象 ID。</summary>
    /// <returns>设备 ID 数组。</returns>
    private static uint[] ReadAllDeviceIds()
    {
        var address = new CoreAudioPropertyAddress(
            CoreAudioInterop.PropertyDevices,
            CoreAudioInterop.ScopeGlobal,
            CoreAudioInterop.ElementMain);
        if (CoreAudioInterop.AudioObjectGetPropertyDataSize(
                CoreAudioInterop.SystemObjectId, ref address, 0, 0, out var size) != 0 || size == 0)
        {
            return [];
        }

        var count = (int)(size / sizeof(uint));
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (CoreAudioInterop.AudioObjectGetPropertyData(
                    CoreAudioInterop.SystemObjectId, ref address, 0, 0, ref size, buffer) != 0)
            {
                return [];
            }

            var ids = new uint[count];
            for (var i = 0; i < count; i++)
            {
                ids[i] = (uint)Marshal.ReadInt32(buffer, i * sizeof(uint));
            }

            return ids;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>读取设备在输入作用域下的总声道数，用于过滤纯输出设备。</summary>
    /// <param name="deviceId">CoreAudio 设备对象 ID。</param>
    /// <returns>输入声道总数。</returns>
    private static int ReadInputChannelCount(uint deviceId)
    {
        var address = new CoreAudioPropertyAddress(
            CoreAudioInterop.PropertyStreamConfiguration,
            CoreAudioInterop.ScopeInput,
            CoreAudioInterop.ElementMain);
        if (CoreAudioInterop.AudioObjectGetPropertyDataSize(deviceId, ref address, 0, 0, out var size) != 0 || size < 4)
        {
            return 0;
        }

        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (CoreAudioInterop.AudioObjectGetPropertyData(deviceId, ref address, 0, 0, ref size, buffer) != 0)
            {
                return 0;
            }

            var bufferCount = Marshal.ReadInt32(buffer, 0);
            var channels = 0;
            // macOS 64 位架构上 AudioBufferList 的 mBuffers 紧跟在对齐后的 8 字节偏移处。
            var offset = nint.Size == 8 ? 8 : 4;
            var stride = Marshal.SizeOf<AudioBufferNative>();
            for (var i = 0; i < bufferCount && offset + stride <= size; i++)
            {
                var item = Marshal.PtrToStructure<AudioBufferNative>(buffer + offset);
                channels += (int)item.NumberChannels;
                offset += stride;
            }

            return channels;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>读取设备的 32 位无符号整型属性。</summary>
    /// <param name="deviceId">设备对象 ID。</param>
    /// <param name="selector">属性选择器 FourCC。</param>
    /// <param name="scope">属性作用域 FourCC。</param>
    /// <returns>读取到的无符号整数，失败返回 0。</returns>
    private static uint ReadDeviceUInt32(uint deviceId, uint selector, uint scope)
    {
        var address = new CoreAudioPropertyAddress(selector, scope, CoreAudioInterop.ElementMain);
        uint size = sizeof(uint);
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var status = CoreAudioInterop.AudioObjectGetPropertyData(deviceId, ref address, 0, 0, ref size, buffer);
            return status == 0 ? (uint)Marshal.ReadInt32(buffer) : 0;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>读取设备的 CFString 文本属性并安全释放原生字符串对象。</summary>
    /// <param name="deviceId">设备对象 ID。</param>
    /// <param name="selector">属性选择器 FourCC。</param>
    /// <returns>托管字符串，失败时返回空串。</returns>
    private static string ReadDeviceString(uint deviceId, uint selector)
    {
        var address = new CoreAudioPropertyAddress(selector, CoreAudioInterop.ScopeGlobal, CoreAudioInterop.ElementMain);
        uint size = (uint)nint.Size;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            var status = CoreAudioInterop.AudioObjectGetPropertyData(deviceId, ref address, 0, 0, ref size, buffer);
            if (status != 0)
            {
                return "";
            }

            return CoreAudioInterop.ReadAndReleaseCfString(Marshal.ReadIntPtr(buffer));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }
}
