using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

/// <summary>记录设备拓扑和属性变更，由音频循环按需重新读取元数据。</summary>
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class EndpointNotifications : IMMNotificationClient
{
    private int version;

    /// <summary>单调变更标记。COM 回调只更新标记，从不阻塞设备枚举。</summary>
    public int Version => Volatile.Read(ref version);

    /// <summary>设备启用、停用或断开时失效当前元数据。</summary>
    /// <param name="deviceId">变化设备的端点 ID。</param>
    /// <param name="newState">设备的新状态。</param>
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) => Interlocked.Increment(ref version);

    /// <summary>新增端点时失效当前元数据。</summary>
    /// <param name="deviceId">新增设备的端点 ID。</param>
    public void OnDeviceAdded(string deviceId) => Interlocked.Increment(ref version);

    /// <summary>移除端点时失效当前元数据，避免重连后复用旧信息。</summary>
    /// <param name="deviceId">移除设备的端点 ID。</param>
    public void OnDeviceRemoved(string deviceId) => Interlocked.Increment(ref version);

    /// <summary>默认角色会在常规设备查询中读取，不需要重新查询所有设备名称。</summary>
    /// <param name="flow">发生变化的输入或输出方向。</param>
    /// <param name="role">发生变化的设备角色。</param>
    /// <param name="defaultDeviceId">新默认设备的端点 ID。</param>
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) { }

    /// <summary>端点名称或硬件分类属性变化后，重新核对设备元数据。</summary>
    /// <param name="deviceId">属性发生变化的端点 ID。</param>
    /// <param name="key">Windows 报告的变更属性。</param>
    public void OnPropertyValueChanged(string deviceId, PropertyKey key)
    {
        if (key.Equals(PropertyKeys.PKEY_Device_FriendlyName) || key.Equals(PropertyKeys.PKEY_DeviceInterface_FriendlyName)
            || key.Equals(PropertyKeys.PKEY_Device_DeviceDesc) || key.Equals(PropertyKeys.PKEY_Device_InstanceId)
            || key.Equals(PropertyKeys.PKEY_AudioEndpoint_FormFactor))
        {
            Interlocked.Increment(ref version);
        }
    }
}
