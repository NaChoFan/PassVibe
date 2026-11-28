using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICoreSessionManager
{
    /// <summary>取得指定会话的控制对象。此定义保留 IAudioSessionManager 的原生槽位。</summary>
    /// <param name="session">原生逻辑会话 GUID 指针。</param>
    /// <param name="flags">会话激活标志。</param>
    /// <param name="control">返回的会话控制。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetAudioSessionControl(nint session, uint flags, [MarshalAs(UnmanagedType.Interface)] out object control);

    /// <summary>取得指定会话的音量接口。此定义保留 IAudioSessionManager 的原生槽位。</summary>
    /// <param name="session">原生逻辑会话 GUID 指针。</param>
    /// <param name="flags">会话激活标志。</param>
    /// <param name="volume">返回的会话音量接口。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetSimpleAudioVolume(nint session, uint flags, [MarshalAs(UnmanagedType.Interface)] out object volume);

    /// <summary>获取端点当前的会话枚举器，不注册全局事件。</summary>
    /// <param name="enumerator">包含会话的 Core Audio 枚举对象。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetSessionEnumerator(out ICoreSessionEnumerator enumerator);

    /// <summary>保留 Windows 会话创建通知的原生方法槽位。</summary>
    /// <param name="callback">本工具不使用的回调。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int RegisterSessionNotification(nint callback);

    /// <summary>保留 Windows 会话创建通知注销的原生方法槽位。</summary>
    /// <param name="callback">本工具不使用的回调。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int UnregisterSessionNotification(nint callback);

    /// <summary>只读订阅 Windows 通讯会话事件，不更改默认衰减策略。</summary>
    /// <param name="sessionId">为空时订阅端点上的全部本机通讯事件。</param>
    /// <param name="callback">Windows 通知的接收对象。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int RegisterDuckNotification([MarshalAs(UnmanagedType.LPWStr)] string? sessionId, IAudioDuckNotification callback);

    /// <summary>释放只读通讯事件订阅。</summary>
    /// <param name="callback">注册时传入的同一个回调。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int UnregisterDuckNotification(IAudioDuckNotification callback);
}
