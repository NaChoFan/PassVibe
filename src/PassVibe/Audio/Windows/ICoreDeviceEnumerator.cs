using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICoreDeviceEnumerator
{
    /// <summary>枚举指定方向的端点。本工具以 NAudio 读取端点，仅保留此原生方法槽位。</summary>
    /// <param name="flow">录音、播放或两者。</param>
    /// <param name="stateMask">要求的端点状态。</param>
    /// <param name="collection">返回的端点集合。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int EnumAudioEndpoints(int flow, uint stateMask, [MarshalAs(UnmanagedType.Interface)] out object collection);

    /// <summary>请求 Windows 默认端点。此槽位保留原生接口顺序。</summary>
    /// <param name="flow">录音或播放方向。</param>
    /// <param name="role">Windows 端点用途。</param>
    /// <param name="device">返回的默认端点。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetDefaultAudioEndpoint(int flow, int role, out ICoreEndpoint device);

    /// <summary>按 NAudio 枚举所得的端点 ID 获取原生对象，用于精确激活会话管理器。</summary>
    /// <param name="id">Windows 音频设备标识。</param>
    /// <param name="device">返回的端点对象。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out ICoreEndpoint device);
}
