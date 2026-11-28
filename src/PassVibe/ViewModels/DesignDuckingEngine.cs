using PassVibe.Audio.Models;
using PassVibe.Audio.Services;

namespace PassVibe.ViewModels;

/// <summary>供 XAML/AXAML 设计器预览使用的只读模拟引擎，不触碰任何本机音频设备或磁盘设置。</summary>
internal sealed class DesignDuckingEngine : IDuckingEngine
{
    /// <summary>返回贴近真实运行状态的静态预览快照。</summary>
    public EngineSnapshot Snapshot { get; } = new(
        [new("default", "自动 · 麦克风 (USB PnP Audio Device)", EndpointId: "usb", IsPhysicalInput: true)],
        [new("app:QQMusic", "QQMusic", "app:QQMusic")],
        "已启用 · 等待语音",
        "等待实时通话确认 · 麦克风未打开",
        "ChatGPT · 等待播放",
        CallStatus: "等待通话证据",
        Discovery: "ChatGPT",
        MusicTarget: "自动 · QQMusic · 扬声器",
        MusicVolume: "原音量 100.0% · 当前 100.0% · 说话目标 25.0%（保留 25%）");

    /// <summary>设计器空实现：忽略运行配置。</summary>
    /// <param name="settings">设计时配置。</param>
    /// <param name="enabled">设计时启停标志。</param>
    /// <param name="allowExplicitInput">设计时输入授权标志。</param>
    public void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false)
    {
    }

    /// <summary>设计器空实现：忽略刷新请求。</summary>
    public void Refresh()
    {
    }

    /// <summary>设计器空实现：无资源释放。</summary>
    public void Dispose()
    {
    }
}
