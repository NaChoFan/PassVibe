using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComVisible(true), Guid("C3B284D4-6D39-4359-B3CF-B56DDB3BB39C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAudioDuckNotification
{
    /// <summary>Windows 通知一个通讯流已经打开。回调只记录会话身份，不调整系统音量。</summary>
    /// <param name="sessionId">触发通知的通讯会话实例标识。</param>
    /// <param name="count">Windows 当前的通讯会话数量。</param>
    /// <returns>接收成功时为零。</returns>
    [PreserveSig]
    int OnVolumeDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId, uint count);

    /// <summary>Windows 通知对应通讯流已结束。</summary>
    /// <param name="sessionId">停止通讯的会话实例标识。</param>
    /// <returns>接收成功时为零。</returns>
    [PreserveSig]
    int OnVolumeUnduckNotification([MarshalAs(UnmanagedType.LPWStr)] string sessionId);
}
