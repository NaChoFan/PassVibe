namespace PassVibe.Audio.Detection;

internal sealed class PcmFrames
{
    private const int TargetRate = 16000;
    private readonly int sourceRate;
    private readonly int channels;
    private readonly float[] frame = new float[512];
    private int destinationWeight;
    private double sum;
    private int position;

    /// <summary>按来源格式建立流式混声和重采样状态，将 PCM 分成 32ms 语音帧。</summary>
    /// <param name="sourceRate">源 PCM 每秒采样数。</param>
    /// <param name="channels">交错 PCM 声道数。</param>
    public PcmFrames(int sourceRate, int channels)
    {
        this.sourceRate = sourceRate;
        this.channels = channels;
    }

    /// <summary>将有符号 16 位交错 PCM 转为归一化单声道帧，跨包保留余数。</summary>
    /// <param name="samples">复用的输入缓冲区。</param>
    /// <param name="count">缓冲区内有效的采样个数，含所有声道。</param>
    /// <param name="accept">同步消费完整帧的回调；每次传入同一数组。</param>
    public void Feed(short[] samples, int count, Action<float[]> accept)
    {
        for (var i = 0; i < count; i += channels)
        {
            var mono = 0.0;
            for (var ch = 0; ch < channels; ch++)
            {
                mono += samples[i + ch];
            }

            mono /= 32768.0 * channels;
            var weight = TargetRate;
            while (weight > 0)
            {
                // 以整数相位切分每个源采样的贡献，避免 44.1kHz 转换时累计漂移。
                var used = Math.Min(weight, sourceRate - destinationWeight);
                sum += used * mono;
                destinationWeight += used;
                weight -= used;
                if (destinationWeight == sourceRate)
                {
                    frame[position++] = (float)(sum / sourceRate);
                    sum = 0;
                    destinationWeight = 0;
                    if (position == frame.Length)
                    {
                        accept(frame);
                        position = 0;
                    }
                }
            }
        }
    }
}
