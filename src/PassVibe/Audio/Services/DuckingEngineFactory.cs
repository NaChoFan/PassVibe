using PassVibe.Audio.MacOs;

namespace PassVibe.Audio.Services;

/// <summary>根据当前运行操作系统创建对应的跨平台降音引擎实现。</summary>
internal static class DuckingEngineFactory
{
    /// <summary>在 Windows 创建 WASAPI 引擎，在 macOS 创建 CoreAudio/AppleScript 引擎，其余平台返回降级占位引擎。</summary>
    /// <returns>与当前平台匹配的 <see cref="IDuckingEngine"/> 实例。</returns>
    public static IDuckingEngine Create()
    {
        if (OperatingSystem.IsWindows())
        {
            return new DuckingEngine();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new MacOsDuckingEngine();
        }

        return new UnsupportedPlatformEngine();
    }
}
