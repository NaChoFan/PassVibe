namespace PassVibe.Audio.Control;

internal sealed class DuckEnvelope
{
    private const int MaxUnobservedStepMilliseconds = 50;
    private long releaseAt;
    private long lastTick;
    private double fromGain = 1;
    private double toGain = 1;
    private double transitionElapsed;
    private int transitionDuration = 80;

    /// <summary>当前对会话基准音量施加的乘数，1 表示完全恢复。</summary>
    public double Gain { get; private set; } = 1;

    /// <summary>是否处于语音触发或其停顿保持期。</summary>
    public bool IsHolding { get; private set; }

    /// <summary>双方任意一侧检测到说话即延长保持期，并按经过时间推进降音或恢复。</summary>
    /// <param name="now">单调时钟的毫秒数。</param>
    /// <param name="speech">任意一侧是否正在说话。</param>
    /// <param name="remaining">降音保留比例，取 0–1。</param>
    /// <param name="hold">停顿保持时间，单位为毫秒。</param>
    /// <param name="restore">完整恢复时间，单位为毫秒。</param>
    public void Tick(long now, bool speech, double remaining, int hold, int restore)
    {
        var elapsed = Math.Max(0, now - lastTick);
        lastTick = now;
        if (speech)
        {
            releaseAt = now + hold;
        }
        else if (elapsed > MaxUnobservedStepMilliseconds)
        {
            // 没有采样的时间不能当成整段静音。仍按有限步长前进，避免卡顿时保持期耗尽或恢复音量跳变。
            if (now - elapsed < releaseAt)
            {
                releaseAt += elapsed - MaxUnobservedStepMilliseconds;
            }

            elapsed = MaxUnobservedStepMilliseconds;
        }

        IsHolding = now < releaseAt;
        var target = IsHolding ? remaining : 1;
        if (target != toGain)
        {
            fromGain = Gain;
            toGain = target;
            transitionElapsed = 0;
            transitionDuration = target < Gain ? 80 : restore;
            // 刚检测到语音时，节拍间隔可能包含检测前的静音，首步最多使用 34 毫秒。
            if (IsHolding)
            {
                elapsed = Math.Min(elapsed, 34);
            }
        }

        // 恢复只计入停顿保持结束后的有效时间，长时间漏采样已在上面限幅。
        transitionElapsed += IsHolding ? elapsed : Math.Min(elapsed, Math.Max(0, now - releaseAt));
        var progress = Math.Clamp(transitionElapsed / transitionDuration, 0, 1);
        // 降音从首个节拍开始；恢复缓入缓出。两条曲线在方向改变后均从当前值继续。
        var fraction = toGain < fromGain ? 1 - (1 - progress) * (1 - progress)
            : progress * progress * (3 - 2 * progress);
        Gain = progress >= 1 ? toGain : fromGain + (toGain - fromGain) * fraction;
    }

    /// <summary>取消保持和渐变，以便暂停或新配置从正常音量启动。</summary>
    /// <param name="now">复位时的单调时钟毫秒数。</param>
    public void Reset(long now)
    {
        lastTick = now;
        releaseAt = 0;
        fromGain = toGain = Gain = 1;
        transitionElapsed = 0;
        IsHolding = false;
    }
}
