using PassVibe.Audio.Models;
using PassVibe.Audio.Services;

namespace PassVibe.Tests.ViewModels;

/// <summary>供视图模型单元测试使用的内存模拟引擎，记录每次即时提交的配置。</summary>
internal sealed class FakeDuckingEngine : IDuckingEngine
{
    /// <summary>最近一次收到的配置参数。</summary>
    public DuckingSettings? LastSettings { get; private set; }

    /// <summary>最近一次收到的启用状态。</summary>
    public bool LastEnabled { get; private set; }

    /// <summary>最近一次收到的手动风险输入授权标志。</summary>
    public bool LastAllowExplicitInput { get; private set; }

    /// <summary>累计收到配置变更的次数。</summary>
    public int ConfigureCount { get; private set; }

    /// <summary>累计收到刷新请求的次数。</summary>
    public int RefreshCount { get; private set; }

    /// <summary>测试可写入的模拟状态快照。</summary>
    public EngineSnapshot Snapshot { get; set; } = new(
        [
            new("default", "自动 · USB 麦克风", EndpointId: "usb", IsPhysicalInput: true),
            new("bt", "蓝牙耳机话筒", EndpointId: "bt", IsPhysicalInput: false, RequiresExplicitCapture: true)
        ],
        [
            new("app:QQMusic", "QQMusic", "app:QQMusic"),
            new("app:ChatGPT", "ChatGPT", "app:ChatGPT")
        ],
        "已启用 · 等待语音",
        "等待实时通话确认 · 麦克风未打开",
        "ChatGPT · 等待播放",
        CallStatus: "等待通话证据",
        Discovery: "ChatGPT",
        MusicTarget: "自动 · QQMusic · 扬声器",
        MusicVolume: "原音量 100.0% · 当前 100.0% · 说话目标 25.0%（保留 25%）");

    /// <summary>记录视图模型提交的最新配置和启停标志。</summary>
    /// <param name="settings">视图模型校验后的配置。</param>
    /// <param name="enabled">是否启用检测。</param>
    /// <param name="allowExplicitInput">是否允许打开手动选择的风险输入。</param>
    public void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false)
    {
        LastSettings = settings;
        LastEnabled = enabled;
        LastAllowExplicitInput = allowExplicitInput;
        ConfigureCount++;
    }

    /// <summary>记录一次手动刷新调用。</summary>
    public void Refresh() => RefreshCount++;

    /// <summary>空实现：内存模拟对象无原生资源。</summary>
    public void Dispose()
    {
    }
}
