using System.Runtime.InteropServices;
using System.Text;

namespace PassVibe.Audio.Windows;

internal static class EndpointDeviceTree
{
    private const string EndpointPrefix = @"SWD\MMDEVAPI\";
    private const int MaxDeviceIdLength = 200;

    /// <summary>只读遍历音频端点的 PnP 父链，核对实际传输方式，全程不激活输入流。</summary>
    /// <param name="endpointId">Windows Core Audio 端点标识。</param>
    /// <param name="instanceId">端点提供的 PnP 实例标识，缺失时由端点标识定位。</param>
    /// <returns>可确认的传输方式，无法读取时返回未知以阻止自动采集。</returns>
    public static InputTransport ReadInputTransport(string endpointId, string? instanceId)
    {
        var identity = string.IsNullOrEmpty(instanceId) ? EndpointPrefix + endpointId : instanceId;
        if (Locate(out var current, identity, 0) != 0
            && Locate(out current, EndpointPrefix + endpointId, 0) != 0)
        {
            return InputTransport.Unknown;
        }

        var ids = new List<string>();
        var value = new StringBuilder(MaxDeviceIdLength);
        for (var depth = 0; depth < 15; depth++)
        {
            value.Clear();
            if (GetId(current, value, MaxDeviceIdLength, 0) == 0)
            {
                ids.Add(value.ToString());
            }

            if (GetParent(out var parent, current, 0) != 0 || parent == current)
            {
                break;
            }

            current = parent;
        }

        return Classify(ids);
    }

    /// <summary>依据驱动实例的总线路径判定传输方式。蓝牙或软件证据始终优先于远端 USB 控制器。</summary>
    /// <param name="chain">从音频端点至系统根的设备 ID 序列。</param>
    /// <returns>内置或有线 USB、蓝牙、软件音频或未知。</returns>
    public static InputTransport Classify(IEnumerable<string> chain)
    {
        var internalOrUsb = false;
        foreach (var value in chain)
        {
            var id = value.ToUpperInvariant();
            if (id.StartsWith("BTH", StringComparison.Ordinal) || id.StartsWith("BLUETOOTH", StringComparison.Ordinal))
            {
                return InputTransport.Bluetooth;
            }

            if (id.StartsWith(@"ROOT\MEDIA\", StringComparison.Ordinal)
                || id.StartsWith(@"ROOT\VIRTUAL", StringComparison.Ordinal))
            {
                return InputTransport.Software;
            }

            // 不使用模糊的耳机名称或通用 PCI 控制器作为安全输入的依据。
            internalOrUsb |= id.StartsWith(@"INTELAUDIO\", StringComparison.Ordinal)
                || id.StartsWith(@"HDAUDIO\", StringComparison.Ordinal)
                || id.StartsWith(@"USBAUDIO\", StringComparison.Ordinal)
                || id.StartsWith(@"USB\VID_", StringComparison.Ordinal);
        }

        return internalOrUsb ? InputTransport.InternalOrUsb : InputTransport.Unknown;
    }

    /// <summary>按设备实例 ID 查找本机配置管理器节点。</summary>
    /// <param name="device">用于读取父级的节点句柄。</param>
    /// <param name="id">Core Audio 端点对应的设备实例名称。</param>
    /// <param name="flags">使用正常的 PnP 查询方式时为零。</param>
    /// <returns>Windows CONFIGRET，成功为零。</returns>
    [DllImport("CfgMgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
    private static extern uint Locate(out uint device, string id, uint flags);

    /// <summary>读取设备节点的父节点，用于识别蓝牙免提与内置驱动。</summary>
    /// <param name="parent">返回父节点。</param>
    /// <param name="child">已经定位的子节点。</param>
    /// <param name="flags">保留标志，传零。</param>
    /// <returns>Windows CONFIGRET，成功为零。</returns>
    [DllImport("CfgMgr32.dll", EntryPoint = "CM_Get_Parent")]
    private static extern uint GetParent(out uint parent, uint child, uint flags);

    /// <summary>读取 PnP 实例的总线前缀，无需打开音频设备。</summary>
    /// <param name="device">要查询的设备节点。</param>
    /// <param name="id">接收实例 ID 的 Unicode 缓冲区。</param>
    /// <param name="length">以字符为单位的缓冲区容量。</param>
    /// <param name="flags">保留标志，传零。</param>
    /// <returns>Windows CONFIGRET，成功为零。</returns>
    [DllImport("CfgMgr32.dll", EntryPoint = "CM_Get_Device_IDW", CharSet = CharSet.Unicode)]
    private static extern uint GetId(uint device, StringBuilder id, int length, uint flags);
}
