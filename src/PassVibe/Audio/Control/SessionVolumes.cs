using System.Runtime.InteropServices;
using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Control;

internal sealed class SessionVolumes
{
    private readonly Dictionary<string, VolumeLease> leases = new(StringComparer.Ordinal);

    /// <summary>标记是否尚有工具写入的滑块等待恢复，可能需要等待输出设备重新出现。</summary>
    public bool HasPending => leases.Values.Any(x => x.HasWrite);

    /// <summary>检查当前音乐会话是否实际完成衰减写入，供状态卡显示。</summary>
    /// <param name="music">本轮选中的音乐会话。</param>
    /// <returns>至少一个会话的滑块仍受本轮衰减控制时返回真。</returns>
    public bool IsAttenuating(PlaybackSession[] music) =>
        music.Any(x => leases.TryGetValue(x.Instance, out var lease) && lease.HasWrite);

    /// <summary>只对选中的音乐会话做渐变，并释放已不再选中的会话。</summary>
    /// <param name="all">现有会话，包括可用于恢复的旧匹配。</param>
    /// <param name="music">经过运行时冲突检查的音乐会话。</param>
    /// <param name="gain">包络乘数。1 表示释放所有会话。</param>
    /// <param name="protectedSessions">不得进行新降音写入的语音或共用会话实例。</param>
    /// <returns>本轮是否发生 Windows 滑块读写错误。</returns>
    public bool Update(PlaybackSession[] all, PlaybackSession[] music, double gain, HashSet<string>? protectedSessions = null)
    {
        if (leases.Count == 0 && (gain >= 1 || music.Length == 0))
        {
            return false;
        }

        var failed = false;
        var singleTarget = music.Length == 1 ? music[0].Instance : null;
        var targets = music.Length > 1 ? music.Select(x => x.Instance).ToHashSet(StringComparer.Ordinal) : null;
        foreach (var session in all)
        {
            var selected = gain < 1 && session.HasSingleOwner
                && (singleTarget == session.Instance || targets?.Contains(session.Instance) == true)
                && protectedSessions?.Contains(session.Instance) != true;
            if (!leases.TryGetValue(session.Instance, out var lease))
            {
                if (!selected)
                {
                    continue;
                }

                lease = new VolumeLease();
                leases.Add(session.Instance, lease);
            }

            try
            {
                if (selected)
                {
                    lease.Apply(session, gain);
                }
                else
                {
                    lease.Restore(session);
                    leases.Remove(session.Instance);
                }
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
            {
                // 会话改变时保留最后确认的写入状态。同一实例可访问后再尝试恢复。
                failed = true;
            }
        }

        return failed;
    }

    /// <summary>直接读当前 Windows 滑块，并以本轮原始值计算设置保留比例对应的目标。</summary>
    /// <param name="session">实际受到控制的独立音乐会话。</param>
    /// <param name="retainedPercent">已应用的保留百分比。</param>
    /// <returns>界面显示的原始、当前和目标值，读取失败时返回状态说明。</returns>
    public string Describe(PlaybackSession session, int retainedPercent)
    {
        try
        {
            var actual = session.Volume;
            leases.TryGetValue(session.Instance, out var lease);
            var baseline = lease?.Baseline ?? actual;
            var target = baseline * retainedPercent / 100;
            return lease?.Overridden == true ? $"音乐滑块 {actual:P1} · 本轮按手动音量"
                : $"原音量 {baseline:P1} · 当前 {actual:P1} · 说话目标 {target:P1}（保留 {retainedPercent}%）";
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            return "当前无法读取音乐滑块";
        }
    }

    /// <summary>尝试恢复刚从设备枚举消失的旧会话，避免在释放最后一个接口前丢失恢复机会。</summary>
    /// <param name="oldSessions">即将释放的旧快照。</param>
    /// <param name="newSessions">可以继续访问的当前快照。</param>
    public void RestoreMissing(PlaybackSession[] oldSessions, PlaybackSession[] newSessions)
    {
        var current = newSessions.Select(x => x.Instance).ToHashSet(StringComparer.Ordinal);
        var removed = oldSessions.Where(x => !current.Contains(x.Instance)).ToArray();
        Update(removed, [], 1);
    }
}
