using NAudio.CoreAudioApi;

namespace PassVibe.Audio.Windows;

/// <param name="Control">Windows 核心音频会话接口包装。</param>
/// <param name="ProcessId">Windows 报告的会话进程，共用会话时可能只是创建进程。</param>
/// <param name="HasSingleOwner">原生 GetProcessId 返回 S_OK 时确认会话只归属一个进程。</param>
internal sealed record SessionControlInfo(AudioSessionControl Control, uint ProcessId, bool HasSingleOwner);
