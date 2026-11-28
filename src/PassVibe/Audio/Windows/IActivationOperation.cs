using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IActivationOperation
{
    /// <summary>分别获取激活 HRESULT 和 Windows 创建的音频客户端。</summary>
    /// <param name="result">异步操作本身的 HRESULT。</param>
    /// <param name="activated">成功时返回客户端的 COM 对象。</param>
    /// <returns>读取结果操作的 HRESULT。</returns>
    [PreserveSig]
    int GetActivateResult(out int result, [MarshalAs(UnmanagedType.IUnknown)] out object? activated);
}
