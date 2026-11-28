namespace PassVibe.Audio.Detection;

/// <param name="Source">本轮判定对应的语音会话。</param>
/// <param name="Speech">是否应立即按该对端活动降音。</param>
/// <param name="Mode">检测路径或不可用原因。</param>
/// <param name="Evidence">允许打开己方麦克风之前需要额外核对的通话信号。</param>
internal sealed record PeerAudioResult(ResolvedAudioSource Source, bool Speech, string Mode, ConversationEvidence Evidence);
