namespace PassVibe.Audio.Models;

/// <summary>描述一套可直接应用的降音与检测预设方案。</summary>
/// <param name="Kind">预设枚举标识。</param>
/// <param name="Title">面向用户的预设名称。</param>
/// <param name="Subtitle">简短说明该方案适用的听感场景。</param>
/// <param name="RemainingPercent">降音后保留的原音量比例，范围 5–80%。</param>
/// <param name="MicFloorDb">麦克风检测最低电平，单位 dBFS。</param>
/// <param name="AssistantFloorDb">对端语音检测最低电平，单位 dBFS。</param>
/// <param name="HoldMilliseconds">说话停顿后的保持时长，单位毫秒。</param>
/// <param name="RestoreMilliseconds">音量平滑恢复的完整时长，单位毫秒。</param>
internal sealed record DuckingPreset(
    DuckingPresetKind Kind,
    string Title,
    string Subtitle,
    int RemainingPercent,
    int MicFloorDb,
    int AssistantFloorDb,
    int HoldMilliseconds,
    int RestoreMilliseconds);
