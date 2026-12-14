namespace PassVibe.Audio.Models;

/// <param name="Microphone">输入端点，留空表示关闭己方检测。</param>
/// <param name="Assistant">用于检测助手的会话或应用。</param>
/// <param name="Music">手动指定的唯一受控范围。为空时根据播放器身份及实际播放信号自动选择。</param>
/// <param name="RemainingPercent">降音后保留原音量的比例，范围为 5–80%。</param>
/// <param name="MicFloorDb">麦克风 VAD 的最小输入电平，单位为 dBFS。</param>
/// <param name="AssistantFloorDb">助手 VAD 或峰值降级的最小电平，单位为 dBFS。</param>
/// <param name="HoldMilliseconds">最后一次检测到说话后继续降音的时长。</param>
/// <param name="RestoreMilliseconds">完整恢复音量所需的时长。</param>
/// <param name="AutoDetect">是否在手动来源之外识别常见桌面助手和通话客户端。</param>
/// <param name="EnabledOnLaunch">是否沿用上次的启用状态，首次启动默认启用。</param>
/// <param name="AutoCheckUpdates">是否在启动后和驻留期间检查 GitHub 正式版，旧配置默认开启。</param>
internal sealed record DuckingSettings(
    AudioChoice? Microphone = null,
    AudioChoice? Assistant = null,
    AudioChoice? Music = null,
    int RemainingPercent = 25,
    int MicFloorDb = -47,
    int AssistantFloorDb = -55,
    int HoldMilliseconds = 600,
    int RestoreMilliseconds = 650,
    bool AutoDetect = true,
    bool EnabledOnLaunch = true,
    bool AutoCheckUpdates = true)
{
    /// <summary>将磁盘中的参数限制在界面支持的范围，避免无效数值进入音量控制。</summary>
    /// <returns>参数修正后的配置副本。</returns>
    public DuckingSettings Normalize() => this with
    {
        RemainingPercent = Math.Clamp(RemainingPercent, 5, 80),
        MicFloorDb = Math.Clamp(MicFloorDb, -65, -18),
        AssistantFloorDb = Math.Clamp(AssistantFloorDb, -70, -18),
        HoldMilliseconds = Math.Clamp(HoldMilliseconds, 150, 1600),
        RestoreMilliseconds = Math.Clamp(RestoreMilliseconds, 200, 1800)
    };

    /// <summary>检查启用条件，并阻止同一会话或包含该会话的应用同时承担两种角色。</summary>
    /// <returns>可启用时为空，否则返回中文提示。</returns>
    public string? Validate()
    {
        if (!AutoDetect && Assistant is null && Microphone is null)
        {
            return "请启用麦克风或自动语音识别，或补充一个手动语音来源。";
        }

        if (Music is not null && Assistant is not null && (Music.Key == Assistant.Key
            || (Music.Key.StartsWith("app:") && Music.Key == Assistant.ApplicationKey)
            || (Assistant.Key.StartsWith("app:") && Assistant.Key == Music.ApplicationKey)))
        {
            return "助手与音乐选择有重叠。请使用不同应用，或分别选择 Windows 中的独立会话。";
        }

        return null;
    }
}
