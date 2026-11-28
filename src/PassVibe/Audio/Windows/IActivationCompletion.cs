using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivationCompletion
{
    /// <summary>由 Windows 音频服务在异步激活结束时回调。</summary>
    /// <param name="operation">包含激活结果的 COM 操作。</param>
    /// <returns>向 Windows 确认回调已处理的 HRESULT。</returns>
    [PreserveSig]
    int ActivateCompleted(IActivationOperation operation);
}
