using PassVibe.Audio.Control;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

/// <param name="Instance">区分 Windows 会话寿命的实例标识，含输出设备。</param>
/// <param name="SessionKey">用于识别同一逻辑会话的标识，含输出设备。</param>
/// <param name="AppKey">能验证的完整可执行文件路径，读取不到时为空。</param>
/// <param name="Name">应用或 Windows 提供的会话显示名称。</param>
/// <param name="Device">输出设备名称。</param>
/// <param name="ProcessId">创建音频会话的进程 ID。</param>
/// <param name="Control">只在音频工作线程使用的会话接口。</param>
/// <param name="HasSingleOwner">是否由 Windows 确认为单进程会话。</param>
internal sealed record PlaybackSession(
    string Instance, string SessionKey, string? AppKey, string Name, string Device,
    uint ProcessId, AudioSessionControl Control, bool HasSingleOwner = true) : IVolumeSession, IDisposable
{
    /// <summary>滑块音量，取值 0–1。静音状态独立于此值，保持 Windows 原设置。</summary>
    public float Volume
    {
        get => Control.SimpleAudioVolume.Volume;
        set => Control.SimpleAudioVolume.Volume = value;
    }

    /// <summary>当前会话的线性峰值，范围 0–1，用于明确标记的降级模式。</summary>
    public float Peak => Control.AudioMeterInformation.MasterPeakValue;

    /// <summary>Windows 是否报告本会话有已启动的播放流。</summary>
    public bool IsRenderActive => Control.State == AudioSessionState.AudioSessionStateActive;

    /// <summary>去除工具增加的端点前缀后的 Windows 原生会话实例标识。</summary>
    public string NativeInstanceId => Instance[(Instance.IndexOf('|') + 1)..];

    /// <summary>释放由此快照持有的会话包装对象。</summary>
    public void Dispose() => Control.Dispose();
}
