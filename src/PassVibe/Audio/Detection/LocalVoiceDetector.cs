using SherpaOnnx;

namespace PassVibe.Audio.Detection;

internal sealed class LocalVoiceDetector : IDisposable
{
    private readonly float[] silence = new float[512];
    private readonly VoiceActivityDetector detector;
    private readonly double floorPower;

    /// <summary>在本机载入 Silero ONNX VAD，用电平参数限制模型可判为语音的输入。</summary>
    /// <param name="floorDb">检测的最低输入电平，单位 dBFS。</param>
    /// <exception cref="FileNotFoundException">发布目录缺少本地模型。</exception>
    public LocalVoiceDetector(int floorDb)
    {
        var model = Path.Combine(AppContext.BaseDirectory, "silero_vad.onnx");
        if (!File.Exists(model))
        {
            throw new FileNotFoundException("缺少 Silero 语音模型。", model);
        }

        var config = new VadModelConfig();
        config.SileroVad.Model = model;
        config.SileroVad.WindowSize = 512;
        config.SileroVad.Threshold = 0.5f;
        // 两帧即可确认语音起点，减少短句开头被背景音乐盖住的时间。
        config.SileroVad.MinSpeechDuration = 0.064f;
        config.SileroVad.MinSilenceDuration = 0.16f;
        config.SileroVad.MaxSpeechDuration = 15;
        config.SampleRate = 16000;
        config.NumThreads = 1;
        config.Provider = "cpu";
        detector = new VoiceActivityDetector(config, 20);
        floorPower = Math.Pow(10, floorDb / 10.0);
    }

    /// <summary>计算当前帧的能量并进行语音推理，仅返回活动状态。</summary>
    /// <param name="frame">32ms、16kHz、单声道归一化 PCM。</param>
    /// <returns>输入达到门限且模型检测到持续语音时返回真。</returns>
    public bool Accept(float[] frame)
    {
        var power = 0.0;
        foreach (var sample in frame)
        {
            power += sample * sample;
        }

        var audible = power / frame.Length >= floorPower;
        detector.AcceptWaveform(audible ? frame : silence);
        var speech = audible && detector.IsSpeechDetected();
        while (!detector.IsEmpty())
        {
            // 清掉模型完成的语音片段，只使用实时布尔结果，不提取或保存录音。
            detector.Pop();
        }

        return speech;
    }

    /// <summary>释放本地模型、历史帧及原生推理句柄。</summary>
    public void Dispose() => detector.Dispose();
}
