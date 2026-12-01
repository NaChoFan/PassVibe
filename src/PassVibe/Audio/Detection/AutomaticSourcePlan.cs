using PassVibe.Audio.Windows;

namespace PassVibe.Audio.Detection;

/// <param name="Sources">具备自动检测资格的播放会话。</param>
/// <param name="Protected">具备已知角色的会话，不允许被当作音乐写入。</param>
/// <param name="Description">在界面展示自动来源与活动麦克风关联的状态。</param>
internal sealed record AutomaticSourcePlan(
    ResolvedAudioSource[] Sources, HashSet<string> Protected, string Description)
{
    /// <summary>利用已知应用、进程归属和活动录音会话识别通话。会议客户端单独播放媒体时不启用自动检测。</summary>
    /// <param name="tree">Windows 播放与录音进程关系。</param>
    /// <param name="sessions">可用 Windows 播放会话。</param>
    /// <param name="recording">Windows 报告的活动录音会话进程。</param>
    /// <returns>安全保护范围、自动检测候选和供界面展示的识别状态。</returns>
    public static AutomaticSourcePlan Resolve(ProcessTree tree, PlaybackSession[] sessions, HashSet<uint> recording)
    {
        var captures = recording.Select(tree.FindOwner).OfType<AppOwner>().ToHashSet();
        var sources = new List<ResolvedAudioSource>();
        var protectedSessions = new HashSet<string>(StringComparer.Ordinal);
        var discovered = new Dictionary<KnownAudioApp, bool>();
        foreach (var owner in captures)
        {
            discovered[owner.App] = true;
        }

        foreach (var session in sessions)
        {
            if (!session.HasSingleOwner)
            {
                protectedSessions.Add(session.Instance);
                continue;
            }

            if (tree.FindOwner(session.ProcessId) is not AppOwner owner)
            {
                continue;
            }

            var paired = captures.Contains(owner);
            protectedSessions.Add(session.Instance);
            discovered[owner.App] = paired || discovered.GetValueOrDefault(owner.App);
            if (paired || !owner.App.IsCallClient)
            {
                sources.Add(new ResolvedAudioSource(session, owner.App.Name, owner.App.IsCallClient, owner.Root, paired,
                    ConfirmsCallWithActiveDuplex: owner.App.ConfirmsCallWithActiveDuplex));
            }
        }

        var labels = discovered.OrderBy(x => x.Key.Name).Select(item =>
            item.Value ? $"{item.Key.Name}（有麦克风会话）" :
            item.Key.IsCallClient ? $"{item.Key.Name}（等待通话证据）" : $"{item.Key.Name}（播放会话）");
        var description = discovered.Count == 0 ? "尚未发现常见来源" : string.Join("、", labels);
        return new AutomaticSourcePlan(sources.ToArray(), protectedSessions, description);
    }
}
