namespace PassVibe.Audio.Detection;

internal sealed class PeakGate
{
    private readonly int required;
    private long lastTick = -1;
    private long lastLoud = -1;
    private int evidence;

    /// <summary>确定连续有效电平需要持续的最短时间，用于过滤短提示。</summary>
    /// <param name="requiredMilliseconds">认定持续播放前需要累积的毫秒数。</param>
    public PeakGate(int requiredMilliseconds = 245) => required = requiredMilliseconds;

    /// <summary>积累会话峰值活动，过滤单次短提示并容忍话音中短暂的能量间隙。</summary>
    /// <param name="now">单调时间，单位毫秒。</param>
    /// <param name="loud">会话是否达到用户设置的最低电平。</param>
    /// <returns>累计活动达到门限且近期仍有声音时为真。</returns>
    public bool Tick(long now, bool loud)
    {
        if (lastLoud >= 0 && now - lastLoud > 85)
        {
            evidence = 0;
        }

        if (loud)
        {
            if (lastTick >= 0 && lastLoud >= 0 && now - lastLoud <= 85)
            {
                evidence = Math.Min(required, evidence + (int)Math.Clamp(now - lastTick, 0, 45));
            }

            lastLoud = now;
        }

        lastTick = now;
        return evidence >= required;
    }
}
