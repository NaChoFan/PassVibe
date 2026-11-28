using PassVibe.Audio.Control;

namespace PassVibe.Tests.Control;

internal sealed class TestVolume : IVolumeSession
{
    /// <summary>模拟独立 Windows 音乐会话的线性音量，单位为 0–1。</summary>
    public float Volume { get; set; } = 0.8f;
}
