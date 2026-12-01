namespace PassVibe.Audio.Detection;

/// <param name="Owner">经进程树核对的语音应用实例。</param>
/// <param name="HasRecording">Windows 报告该应用持有实际活动的录音会话。</param>
/// <param name="HasActiveRender">该实例有活动的播放流，而非仅残留了历史会话。</param>
/// <param name="PeerSpeech">进程本地 VAD 检出该实例的对端语音。</param>
/// <param name="IsCommunicationsStream">与该应用实际播放或录音实例匹配的 Windows 通讯开始事件。</param>
/// <param name="TrustedRenderStart">已知语音应用的播放流刚启动的时间。启动时已有或不能核实的流为空。</param>
/// <param name="ConfirmsCallWithActiveDuplex">允许同时处于活动状态的独立录音与播放流确认通话。</param>
internal sealed record ConversationEvidence(uint Owner, bool HasRecording, bool HasActiveRender,
    bool PeerSpeech, bool IsCommunicationsStream = false, long? TrustedRenderStart = null, bool ConfirmsCallWithActiveDuplex = false);
