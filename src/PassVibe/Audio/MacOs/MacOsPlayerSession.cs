using PassVibe.Audio.Control;

namespace PassVibe.Audio.MacOs;

/// <summary>将 macOS 播放器独立音量接口适配为 <see cref="IVolumeSession"/>，以复用统一基准保护和恢复算法。</summary>
internal sealed class MacOsPlayerSession : IVolumeSession
{
    private readonly MacOsPlayerDescriptor descriptor;
    private readonly MacOsPlayerController controller;
    private float cachedVolume;
    private bool initialized;

    /// <summary>创建指定 macOS 播放器的受控音量会话。</summary>
    /// <param name="descriptor">播放器描述信息。</param>
    /// <param name="controller">底层 AppleScript 音量控制器。</param>
    /// <param name="initialVolume">最近一次观测到的归一化音量（0–1）。</param>
    public MacOsPlayerSession(MacOsPlayerDescriptor descriptor, MacOsPlayerController controller, float initialVolume)
    {
        this.descriptor = descriptor;
        this.controller = controller;
        cachedVolume = Math.Clamp(initialVolume, 0f, 1f);
        initialized = true;
    }

    /// <summary>当前绑定的播放器描述。</summary>
    public MacOsPlayerDescriptor Descriptor => descriptor;

    /// <summary>由后台周期刷新的最新系统实际音量，用于检测用户是否手动拖动了播放器滑块。</summary>
    /// <param name="observedVolume">最新观测到的归一化音量。</param>
    public void SyncObservedVolume(float observedVolume)
    {
        cachedVolume = Math.Clamp(observedVolume, 0f, 1f);
        initialized = true;
    }

    /// <summary>读写播放器归一化音量（0–1）；写入步长小于 1% 时跳过重复调用以保持流畅。</summary>
    public float Volume
    {
        get => initialized ? cachedVolume : 1f;
        set
        {
            var clamped = Math.Clamp(value, 0f, 1f);
            // macOS 播放器滑块步进为整数百分比，跳过小于 0.8% 的抖动写入。
            if (initialized && MathF.Abs(clamped - cachedVolume) < 0.008f)
            {
                return;
            }

            if (controller.SetVolume(descriptor, clamped))
            {
                cachedVolume = clamped;
                initialized = true;
            }
        }
    }
}
