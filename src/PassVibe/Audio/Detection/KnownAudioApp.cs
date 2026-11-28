namespace PassVibe.Audio.Detection;

/// <param name="Name">使用通用产品名展示识别结果。</param>
/// <param name="IsCallClient">会议与消息通话客户端需要活动录音会话作为自动触发条件。</param>
internal sealed record KnownAudioApp(string Name, bool IsCallClient)
{
    /// <summary>根据 Windows 或 macOS 的进程可执行名识别常见桌面音频来源。浏览器仍可手动选择。</summary>
    /// <param name="executable">含或不含扩展名的可执行文件名。</param>
    /// <returns>支持自动识别的来源或空。</returns>
    public static KnownAudioApp? FromExecutable(string executable) => executable.ToUpperInvariant() switch
    {
        "CODEX.EXE" or "CODEX" => new("Codex", false),
        "CHATGPT.EXE" or "CHATGPT" => new("ChatGPT", false),
        "CLAUDE.EXE" or "CLAUDE" => new("Claude", false),
        "WEIXIN.EXE" or "WECHAT.EXE" or "WECHAT" or "WEIXIN" => new("微信", true),
        "WXWORK.EXE" or "WECOM.EXE" or "WECOM" or "WXWORK" => new("企业微信", true),
        "WEMEETAPP.EXE" or "WEMEET.EXE" or "TENCENTMEETING.EXE" or "TENCENTMEETING" or "WEMEET" => new("腾讯会议", true),
        "MS-TEAMS.EXE" or "TEAMS.EXE" or "MSTEAMS" or "MICROSOFT TEAMS" => new("Teams", true),
        "ZOOM.EXE" or "ZOOM.US" => new("Zoom", true),
        "FACETIME" => new("FaceTime", true),
        _ => null
    };
}
