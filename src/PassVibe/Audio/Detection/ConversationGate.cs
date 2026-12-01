namespace PassVibe.Audio.Detection;

internal sealed class ConversationGate
{
    private readonly Dictionary<uint, long> recordingSince = [];
    private readonly Dictionary<uint, long> confirmedAt = [];
    internal const int StartupGraceMilliseconds = 240;
    private const int DuplexStartWindowMilliseconds = 700;
    private const int InactiveRenderGraceMilliseconds = 10000;

    /// <summary>用同一应用实例的活动录音和可靠播放证据确认通话，满足启动等待后才允许打开工具的麦克风。</summary>
    /// <param name="now">单调时钟毫秒数。</param>
    /// <param name="evidence">来自其它进程的会话证据，禁止包含本工具的录音。</param>
    /// <returns>已确认并且仍处于通话中的应用实例。</returns>
    public uint[] Update(long now, ConversationEvidence[] evidence)
    {
        var recordingOwners = evidence.Where(x => x.HasRecording).Select(x => x.Owner).ToHashSet();
        foreach (var gone in recordingSince.Keys.Where(x => !recordingOwners.Contains(x)).ToArray())
        {
            recordingSince.Remove(gone);
            confirmedAt.Remove(gone);
        }

        var allowed = new HashSet<uint>();
        foreach (var signal in evidence)
        {
            if (!signal.HasRecording)
            {
                continue;
            }

            recordingSince.TryAdd(signal.Owner, now);
            var captureStarted = recordingSince[signal.Owner];
            var pairedStartup = signal.HasActiveRender && signal.TrustedRenderStart is long renderStarted
                && Math.Abs(renderStarted - captureStarted) <= DuplexStartWindowMilliseconds
                && now - Math.Max(renderStarted, captureStarted) <= DuplexStartWindowMilliseconds;
            // 企业微信和腾讯会议可能提前启动播放流。同一实例的活动录音和播放足以确认通话，允许己方先说。
            var activeDuplex = signal.HasActiveRender && signal.ConfirmsCallWithActiveDuplex;
            if (signal.PeerSpeech || (signal.HasActiveRender && signal.IsCommunicationsStream) || pairedStartup || activeDuplex)
            {
                confirmedAt[signal.Owner] = now;
            }

            if (!confirmedAt.TryGetValue(signal.Owner, out var lastConfirmation))
            {
                continue;
            }

            if (signal.HasActiveRender)
            {
                confirmedAt[signal.Owner] = now;
            }
            else if (now - lastConfirmation > InactiveRenderGraceMilliseconds)
            {
                confirmedAt.Remove(signal.Owner);
                continue;
            }

            if (now - captureStarted >= StartupGraceMilliseconds)
            {
                allowed.Add(signal.Owner);
            }
        }

        return allowed.ToArray();
    }

    /// <summary>暂停、设备枚举暂失或语音来源切换后重新验证通话。</summary>
    public void Reset()
    {
        recordingSince.Clear();
        confirmedAt.Clear();
    }
}
