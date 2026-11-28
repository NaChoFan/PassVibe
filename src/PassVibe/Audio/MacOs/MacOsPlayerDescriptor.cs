namespace PassVibe.Audio.MacOs;

/// <summary>描述 macOS 正在运行的一个媒体播放器实例及其独立音量控制能力。</summary>
/// <param name="Key">跨刷新稳定的应用标识键。</param>
/// <param name="Kind">识别到的播放器类别。</param>
/// <param name="Name">显示给用户的中文或产品名称。</param>
/// <param name="ScriptAppName">AppleScript 使用的应用程序名。</param>
/// <param name="SupportsPerAppVolume">是否支持直接读写该应用独立音量滑块。</param>
internal sealed record MacOsPlayerDescriptor(
    string Key,
    MacOsPlayerKind Kind,
    string Name,
    string ScriptAppName,
    bool SupportsPerAppVolume);
