using System.Diagnostics;
using System.Globalization;

namespace PassVibe.Audio.MacOs;

/// <summary>通过 macOS 原生 osascript 控制支持 AppleScript 的音乐播放器（Apple Music、Spotify、VLC）的独立音量与播放状态。</summary>
internal sealed class MacOsPlayerController
{
    private const int ScriptTimeoutMs = 900;

    /// <summary>查询指定 macOS 播放器当前是否处于播放状态，以及其归一化音量（0–1）。</summary>
    /// <param name="player">目标播放器描述。</param>
    /// <returns>正在播放标志与归一化音量；无法访问或不支持独立控制时返回 (false, null)。</returns>
    public (bool IsPlaying, float? Volume) QueryState(MacOsPlayerDescriptor player)
    {
        if (!OperatingSystem.IsMacOS() || !player.SupportsPerAppVolume)
        {
            return (false, null);
        }

        var script = player.Kind switch
        {
            MacOsPlayerKind.AppleMusic => "tell application \"Music\" to return ((player state is playing) as text) & \",\" & (sound volume as text)",
            MacOsPlayerKind.Spotify => "tell application \"Spotify\" to return ((player state is playing) as text) & \",\" & (sound volume as text)",
            MacOsPlayerKind.Vlc => "tell application \"VLC\" to return (playing as text) & \",\" & (audio volume as text)",
            _ => ""
        };
        if (script.Length == 0)
        {
            return (false, null);
        }

        var output = RunAppleScript(script);
        return ParseStateOutput(player.Kind, output);
    }

    /// <summary>按归一化音量（0–1）写入目标 macOS 播放器的独立音量滑块。</summary>
    /// <param name="player">目标播放器描述。</param>
    /// <param name="normalizedVolume">目标音量，范围 0–1。</param>
    /// <returns>成功写入返回真。</returns>
    public bool SetVolume(MacOsPlayerDescriptor player, float normalizedVolume)
    {
        if (!OperatingSystem.IsMacOS() || !player.SupportsPerAppVolume)
        {
            return false;
        }

        var clamped = Math.Clamp(normalizedVolume, 0f, 1f);
        var script = player.Kind switch
        {
            MacOsPlayerKind.AppleMusic => $"tell application \"Music\" to set sound volume to {(int)Math.Round(clamped * 100f)}",
            MacOsPlayerKind.Spotify => $"tell application \"Spotify\" to set sound volume to {(int)Math.Round(clamped * 100f)}",
            MacOsPlayerKind.Vlc => $"tell application \"VLC\" to set audio volume to {(int)Math.Round(clamped * 256f)}",
            _ => ""
        };
        return script.Length > 0 && RunAppleScript(script) is not null;
    }

    /// <summary>解析 AppleScript 返回的“播放状态,音量”文本，供跨平台单元测试验证。</summary>
    /// <param name="kind">播放器类别，用于决定满量程（100 或 256）。</param>
    /// <param name="output">osascript 标准输出文本。</param>
    /// <returns>解析后的播放标志与归一化音量。</returns>
    public static (bool IsPlaying, float? Volume) ParseStateOutput(MacOsPlayerKind kind, string? output)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return (false, null);
        }

        var parts = output.Trim().Split(',', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
        {
            return (false, null);
        }

        var playing = string.Equals(parts[0], "true", StringComparison.OrdinalIgnoreCase);
        if (!float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var raw))
        {
            return (playing, null);
        }

        var scale = kind == MacOsPlayerKind.Vlc ? 256f : 100f;
        return (playing, Math.Clamp(raw / scale, 0f, 1f));
    }

    /// <summary>启动短生命周期 osascript 进程并带超时读取结果，避免阻塞降音主循环。</summary>
    /// <param name="script">要执行的单行 AppleScript 表达式。</param>
    /// <returns>进程成功退出时的标准输出，否则返回空。</returns>
    private static string? RunAppleScript(string script)
    {
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "/usr/bin/osascript",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }
            };
            process.StartInfo.ArgumentList.Add("-e");
            process.StartInfo.ArgumentList.Add(script);
            if (!process.Start())
            {
                return null;
            }

            var output = process.StandardOutput.ReadToEnd();
            if (!process.WaitForExit(ScriptTimeoutMs))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // 进程可能在超时判断瞬间已自行退出。
                }

                return null;
            }

            return process.ExitCode == 0 ? output.Trim() : null;
        }
        catch
        {
            return null;
        }
    }
}
