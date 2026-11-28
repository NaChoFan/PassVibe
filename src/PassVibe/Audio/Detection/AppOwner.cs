namespace PassVibe.Audio.Detection;

/// <param name="App">Windows 进程归属的已知应用。</param>
/// <param name="Root">首次归属的可执行文件进程 ID，用于关联同一个实例的录音端与播放端。</param>
internal sealed record AppOwner(KnownAudioApp App, uint Root);
