namespace PassVibe.Audio.Control;

internal sealed class VolumeLease
{
    private const float Tolerance = 0.0002f;
    private float? baseline;
    private float? lastWritten;
    private bool overridden;

    /// <summary>当前会话是否存在等待确认或恢复的写入。</summary>
    public bool HasWrite => lastWritten.HasValue;

    /// <summary>本轮降音开始时读到的原会话滑块。无活动基准或用户接管时为空。</summary>
    public float? Baseline => baseline;

    /// <summary>用户主动调整滑块时为真，工具让出出本轮控制。</summary>
    public bool Overridden => overridden;

    /// <summary>按降音乘数更新所选会话，并在用户改动滑块后让出本轮控制。</summary>
    /// <param name="session">唯一允许修改的音乐会话。</param>
    /// <param name="gain">由包络决定的音量乘数，范围 0–1。</param>
    public void Apply(IVolumeSession session, double gain)
    {
        if (gain >= 1)
        {
            Restore(session);
            return;
        }

        if (overridden)
        {
            return;
        }

        var current = session.Volume;
        if ((lastWritten ?? baseline) is float previous && Math.Abs(current - previous) > Tolerance)
        {
            // 用户或播放器移动了滑块，整轮保持其选择，禁止稍后写回旧基准。
            baseline = null;
            lastWritten = null;
            overridden = true;
            return;
        }

        baseline ??= current;
        var target = (float)(baseline.Value * gain);
        if (Math.Abs(current - target) > Tolerance)
        {
            session.Volume = target;
            lastWritten = target;
        }
    }

    /// <summary>只有滑块仍处于本工具最后写入的位置时才恢复原音量。</summary>
    /// <param name="session">原来写入的同一个 Windows 会话实例。</param>
    public void Restore(IVolumeSession session)
    {
        if (lastWritten is float previous && baseline is float original
            && Math.Abs(session.Volume - previous) <= Tolerance)
        {
            session.Volume = original;
        }

        baseline = null;
        lastWritten = null;
        overridden = false;
    }
}
