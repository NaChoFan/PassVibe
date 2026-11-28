namespace PassVibe.Audio.Models;

/// <param name="Microphones">当前可枚举的麦克风。</param>
/// <param name="Sources">当前可枚举的播放会话与应用。</param>
/// <param name="Status">当前降音状态。</param>
/// <param name="MicStatus">麦克风检测状态。</param>
/// <param name="AssistantStatus">助手检测方式与可用状态。</param>
/// <param name="MicSpeech">最近是否检测到麦克风语音。</param>
/// <param name="AssistantSpeech">最近是否检测到助手语音或降级后的声音活动。</param>
/// <param name="CallStatus">通话音频的检测方式及应用名称。</param>
/// <param name="CallSpeech">最近是否检测到通话语音或降级后的声音活动。</param>
/// <param name="Discovery">自动识别的常见来源及其通话识别状态。</param>
/// <param name="MusicTarget">当前实际受控的播放器或等待原因。</param>
/// <param name="MusicVolume">直接从受控 Windows 会话读取的滑块与目标说明。</param>
internal sealed record EngineSnapshot(
    AudioChoice[] Microphones, AudioChoice[] Sources, string Status, string MicStatus,
    string AssistantStatus, bool MicSpeech = false, bool AssistantSpeech = false,
    string CallStatus = "已暂停", bool CallSpeech = false, string Discovery = "", string MusicTarget = "", string MusicVolume = "");
