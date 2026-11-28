using PassVibe.Audio.Windows;

namespace PassVibe.Audio.MacOs;

/// <summary>描述 macOS CoreAudio 枚举到的单个录音输入设备。</summary>
/// <param name="DeviceId">CoreAudio 硬件对象 ID。</param>
/// <param name="Uid">稳定的设备唯一标识，用于跨刷新匹配和 AudioQueue 绑定。</param>
/// <param name="Name">系统显示的本地化设备名称。</param>
/// <param name="Transport">归类后的硬件传输方式，与 Windows 端安全筛选规则共享。</param>
/// <param name="IsDefault">是否为当前 macOS 系统默认输入设备。</param>
/// <param name="IsRunningSomewhere">当前是否有任意进程正在使用该输入设备。</param>
internal sealed record MacOsInputDevice(
    uint DeviceId,
    string Uid,
    string Name,
    InputTransport Transport,
    bool IsDefault,
    bool IsRunningSomewhere)
{
    /// <summary>将 CoreAudio 传输类型 FourCC 映射为统一的跨平台传输分类。</summary>
    /// <param name="transportType">CoreAudio kAudioDevicePropertyTransportType 属性值。</param>
    /// <returns>归类后的 <see cref="InputTransport"/> 枚举值。</returns>
    public static InputTransport ClassifyTransport(uint transportType) => transportType switch
    {
        CoreAudioInterop.TransportBuiltIn
            or CoreAudioInterop.TransportUsb
            or CoreAudioInterop.TransportThunderbolt
            or CoreAudioInterop.TransportPci => InputTransport.InternalOrUsb,
        CoreAudioInterop.TransportBluetooth
            or CoreAudioInterop.TransportBluetoothLe => InputTransport.Bluetooth,
        CoreAudioInterop.TransportVirtual
            or CoreAudioInterop.TransportAggregate
            or CoreAudioInterop.TransportAirPlay => InputTransport.Software,
        _ => InputTransport.Unknown
    };
}
