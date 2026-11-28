namespace PassVibe.Audio.MacOs;

/// <summary>枚举 macOS 上可识别的常见桌面音乐与媒体播放器类型。</summary>
internal enum MacOsPlayerKind
{
    /// <summary>macOS 内置 Apple Music（支持 AppleScript 独立音量控制）。</summary>
    AppleMusic,

    /// <summary>Spotify 桌面版（支持 AppleScript 独立音量控制）。</summary>
    Spotify,

    /// <summary>VLC 桌面版（支持 AppleScript 独立音量控制）。</summary>
    Vlc,

    /// <summary>QQ 音乐 macOS 版。</summary>
    QqMusic,

    /// <summary>网易云音乐 macOS 版。</summary>
    NeteaseMusic,

    /// <summary>IINA 媒体播放器。</summary>
    Iina
}
