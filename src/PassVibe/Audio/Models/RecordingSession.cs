namespace PassVibe.Audio.Models;

/// <param name="ProcessId">Windows 报告正在使用录音设备的进程。</param>
/// <param name="EndpointId">该录音会话实际关联的输入端点。</param>
/// <param name="InstanceId">与 Windows 原生通讯通知匹配的会话实例。</param>
internal sealed record RecordingSession(uint ProcessId, string EndpointId, string InstanceId);
