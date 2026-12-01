using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

/// <param name="Session">用于回录或峰值读取的 Windows 播放会话。</param>
/// <param name="Name">界面展示的应用或手动会话名称。</param>
/// <param name="IsCall">界面将其语音活动显示为通话。</param>
/// <param name="Owner">真实语音应用实例的根进程 ID。</param>
/// <param name="HasRecording">Windows 已报告该实例持有自己的活动录音会话。</param>
/// <param name="KnownApplication">应用是已识别的桌面通话或助手，可结合成对的端点启动判定通话。</param>
/// <param name="IsCommunicationsStream">Windows 提供了与该实例精确匹配的通讯通知。</param>
/// <param name="ConfirmsCallWithActiveDuplex">该已知客户端允许通过自己正在运行的双向音频流确认通话。</param>
internal sealed record ResolvedAudioSource(PlaybackSession Session, string Name, bool IsCall, uint Owner, bool HasRecording,
    bool KnownApplication = true, bool IsCommunicationsStream = false, bool ConfirmsCallWithActiveDuplex = false)
{
    /// <summary>允许用持续的播放电平捕捉语音开头。本地模型就绪后为已确认通话的已知助手和双向音频客户端保留该路径。</summary>
    /// <param name="nativeSettled">该会话的本地语音模型已经处理过音频。</param>
    /// <param name="conversationConfirmed">该应用实例已通过实时通话确认。</param>
    /// <returns>该来源有自己的活动录音会话，且当前允许用播放电平触发降音时为真。</returns>
    public bool AllowsPeakDetection(bool nativeSettled, bool conversationConfirmed) =>
        HasRecording && (!nativeSettled || (KnownApplication && conversationConfirmed && (!IsCall || ConfirmsCallWithActiveDuplex)));
}
