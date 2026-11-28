using System.Runtime.InteropServices;
using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

internal sealed class RenderTransitions
{
    private HashSet<string> previousActive = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> started = new(StringComparer.Ordinal);
    private bool baselineSeen;

    /// <summary>区分刚建立的播放流与工具启动时已有的播放流。未读到的状态不会成为启动证据。</summary>
    /// <param name="sessions">本轮 Windows 播放会话。</param>
    /// <param name="now">当前单调时钟毫秒数。</param>
    public void Update(PlaybackSession[] sessions, long now)
    {
        var active = new HashSet<string>(StringComparer.Ordinal);
        foreach (var session in sessions.Where(x => x.HasSingleOwner))
        {
            try
            {
                if (session.IsRenderActive)
                {
                    active.Add(session.Instance);
                    if (baselineSeen && !previousActive.Contains(session.Instance))
                    {
                        started[session.Instance] = now;
                    }
                }
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
            {
                // 设备切换期间保持保守，不利用不可读取的会话证明通话。
                if (previousActive.Contains(session.Instance))
                {
                    active.Add(session.Instance);
                }
            }
        }

        foreach (var expired in started.Keys.Where(id => !active.Contains(id)).ToArray())
        {
            started.Remove(expired);
        }

        previousActive = active;
        baselineSeen = true;
    }

    /// <summary>返回某个可辨别的播放流真实从停用变为活动的时间。</summary>
    /// <param name="instance">由端点和 Windows 会话实例构成的标识。</param>
    /// <returns>观察到的启动时间，否则为空。</returns>
    public long? StartedAt(string instance) => started.TryGetValue(instance, out var now) ? now : null;
}
