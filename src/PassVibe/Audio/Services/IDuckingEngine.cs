using PassVibe.Audio.Models;

namespace PassVibe.Audio.Services;

/// <summary>定义跨平台语音自动降音引擎的统一抽象，屏蔽 Windows 与 macOS 音频后端差异。</summary>
internal interface IDuckingEngine : IDisposable
{
    /// <summary>后台音频线程发布的最新只读状态、设备与媒体快照。</summary>
    EngineSnapshot Snapshot { get; }

    /// <summary>提交新的参数与启停状态到后台音频引擎，只改降音参数时保留原音量基准。</summary>
    /// <param name="settings">经过校验的音频来源和检测参数。</param>
    /// <param name="enabled">是否启用语音检测与自动降音。</param>
    /// <param name="allowExplicitInput">本次运行中用户是否主动允许打开可能影响音质的手动输入。</param>
    void Configure(DuckingSettings settings, bool enabled, bool allowExplicitInput = false);

    /// <summary>请求后台在下一轮立即重新枚举音频设备与播放会话。</summary>
    void Refresh();
}
