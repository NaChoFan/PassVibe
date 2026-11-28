using PassVibe.Audio.Models;

namespace PassVibe.Audio.Services;

/// <summary>在尚未实现系统音频后端的操作系统上提供安全空实现，保证跨平台界面可正常打开。</summary>
internal sealed class UnsupportedPlatformEngine : IDuckingEngine
{
    private volatile EngineSnapshot snapshot = new(
        [],
        [],
        "当前系统暂不支持自动降音",
        "不可用",
        "不可用",
        CallStatus: "不可用",
        Discovery: "当前仅支持 Windows 与 macOS 音频后端",
        MusicTarget: "未接入系统音频后端");

    /// <summary>返回当前系统的只读降级快照。</summary>
    public EngineSnapshot Snapshot => snapshot;

    /// <summary>记录启停状态变更但不访问任何平台原生音频接口。</summary>
    /// <param name="settings">用户提交的配置参数。</param>
    /// <param name="enabled">是否请求启用降音。</param>
    /// <param name="allowExplicitInput">是否允许手动输入端点。</param>
    public void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false)
    {
        snapshot = snapshot with
        {
            Status = enabled ? "当前系统暂不支持自动降音" : "已暂停"
        };
    }

    /// <summary>空实现：无系统设备可刷新。</summary>
    public void Refresh()
    {
    }

    /// <summary>空实现：无原生资源需要释放。</summary>
    public void Dispose()
    {
    }
}
