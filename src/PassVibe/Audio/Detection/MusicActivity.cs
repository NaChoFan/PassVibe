using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

/// <param name="Session">经过播放器身份与语音保护核验的会话。</param>
/// <param name="HasSignal">Windows 峰值表是否报告可用播放信号。</param>
internal sealed record MusicActivity(PlaybackSession Session, bool HasSignal);
