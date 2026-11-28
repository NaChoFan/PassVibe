using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICoreEndpoint
{
    /// <summary>从指定设备激活所需的 Core Audio 接口。</summary>
    /// <param name="iid">本工具直接请求 IAudioSessionManager2。</param>
    /// <param name="context">原生 COM 类上下文标志。</param>
    /// <param name="parameters">没有额外激活参数时为空指针。</param>
    /// <param name="activated">返回类型为 IID 指定的原生对象。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int Activate(ref Guid iid, uint context, nint parameters,
        [MarshalAs(UnmanagedType.IUnknown)] out object activated);
}
