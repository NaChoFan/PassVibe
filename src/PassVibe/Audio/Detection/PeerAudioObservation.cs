namespace PassVibe.Audio.Detection;

/// <param name="Source">符合语音角色的独立或手动确认的会话。</param>
/// <param name="Audible">Windows 的当前播放峰值是否超过阈值。</param>
/// <param name="ActiveRender">WASAPI 是否报告播放流处于活动状态。</param>
internal sealed record PeerAudioObservation(ResolvedAudioSource Source, bool Audible, bool ActiveRender);
