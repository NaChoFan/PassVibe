using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

internal sealed class AutomaticMusicTarget
{
    private const int ConfirmMilliseconds = 320;
    private const int PlaybackGapMilliseconds = 3200;
    private string? lockedInstance;
    private string? candidate;
    private long candidateSince;
    private long lastActivity;

    /// <summary>当多个独立播放器同时出声且没有既定目标时，提示用户人工覆盖。</summary>
    public bool IsAmbiguous { get; private set; }

    /// <summary>核对原生播放器身份，未知应用和浏览器仍可由用户手动选择。</summary>
    /// <param name="executable">Windows 或 macOS 报告的可执行文件名。</param>
    /// <returns>确认为已知独立播放器时返回真。</returns>
    public static bool IsKnownPlayer(string? executable) => executable?.ToUpperInvariant() switch
    {
        "QQMUSIC.EXE" or "QQMUSIC" or "CLOUDMUSIC.EXE" or "NETEASECLOUDMUSIC.EXE" or "NETEASEMUSIC"
            or "KUGOU.EXE" or "KUWO.EXE" or "SPOTIFY.EXE" or "SPOTIFY"
            or "FOOBAR2000.EXE" or "AIMP.EXE" or "MUSICBEE.EXE"
            or "MUSIC.UI.EXE" or "MUSIC" or "MEDIAPLAYER.EXE" or "WMPLAYER.EXE"
            or "VLC.EXE" or "VLC" or "IINA"
            or "MPV.EXE" or "MPV" or "MPC-HC.EXE" or "MPC-HC64.EXE" or "MPC-BE.EXE" or "MPC-BE64.EXE"
            or "POTPLAYERMINI.EXE" or "POTPLAYERMINI64.EXE" => true,
        _ => false
    };

    /// <summary>只选中一个持续播放的已知媒体会话，保持已经锁定的会话跨越普通播放间隙和降音。</summary>
    /// <param name="now">单调时钟毫秒数。</param>
    /// <param name="eligible">通过身份检查且没有语音角色的当前会话及其播放信号。</param>
    /// <param name="attenuating">工具仍在降低或恢复上一个目标时为真。</param>
    /// <returns>可以安全调节的会话，或者等待证据为空。</returns>
    public PlaybackSession? Select(long now, MusicActivity[] eligible, bool attenuating)
    {
        IsAmbiguous = false;
        var locked = eligible.FirstOrDefault(x => x.Session.Instance == lockedInstance);
        if (locked is not null)
        {
            // 即使峰值因降音低于门限，也锁定同一实例，禁止切换基准或把衰减叠乘。
            if (locked.HasSignal || attenuating)
            {
                lastActivity = now;
            }

            if (now - lastActivity < PlaybackGapMilliseconds)
            {
                return locked.Session;
            }
        }

        lockedInstance = null;
        var audible = eligible.Where(x => x.HasSignal).ToArray();
        if (audible.Length != 1)
        {
            IsAmbiguous = audible.Length > 1;
            candidate = null;
            return null;
        }

        var next = audible[0].Session;
        if (candidate != next.Instance)
        {
            candidate = next.Instance;
            candidateSince = now;
            return null;
        }

        if (now - candidateSince < ConfirmMilliseconds)
        {
            return null;
        }

        lockedInstance = next.Instance;
        candidate = null;
        lastActivity = now;
        return next;
    }

    /// <summary>在暂停、手动覆盖切换或设置重新应用时清空自动选择。</summary>
    public void Reset()
    {
        lockedInstance = null;
        candidate = null;
        IsAmbiguous = false;
    }
}
