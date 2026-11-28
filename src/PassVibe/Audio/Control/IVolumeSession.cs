namespace PassVibe.Audio.Control;

internal interface IVolumeSession
{
    /// <summary>Windows 中当前会话的音量滑块，范围 0–1；读取或写入失败时抛出 COM 异常。</summary>
    float Volume { get; set; }
}
