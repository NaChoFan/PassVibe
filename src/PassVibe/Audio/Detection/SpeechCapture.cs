using System.Runtime.InteropServices;
using PassVibe.Audio.Windows;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace PassVibe.Audio.Detection;

internal sealed class SpeechCapture : IDisposable
{
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private long lastSpeech;
    private long packetsRead;
    private long readyAt;
    private volatile CaptureState state;
    private volatile string error = "";

    /// <summary>在后台打开指定的麦克风或助手进程，并仅在内存中做语音活动检测。</summary>
    /// <param name="deviceId">麦克风端点 ID。进程回录时传空。</param>
    /// <param name="pid">用于回录的根进程。麦克风检测时传零。</param>
    /// <param name="floorDb">本地语音检测最低输入电平，单位 dBFS。</param>
    public SpeechCapture(string? deviceId, uint pid, int floorDb)
    {
        worker = Task.Factory.StartNew(() => RunCapture(deviceId, pid, floorDb, stop.Token),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>捕获是否启动成功。没有语音期间仍可处于就绪状态。</summary>
    public CaptureState State => state;

    /// <summary>失败时的简短原因，成功时为空。</summary>
    public string Error => error;

    /// <summary>最近是否收到语音判定。超时后旧结果自动失效。</summary>
    public bool Speaking => State == CaptureState.Ready && Environment.TickCount64 - Interlocked.Read(ref lastSpeech) <= 120;

    /// <summary>已从 WASAPI 接收的缓冲区数，供无录音集成检查确认进程回录确实收到数据。</summary>
    public long PacketsRead => Interlocked.Read(ref packetsRead);

    /// <summary>本地识别已拿到音频并经过启动窗口，之后关闭临时峰值通道。</summary>
    public bool HasProcessedAudio => PacketsRead > 0 && Environment.TickCount64 - Interlocked.Read(ref readyAt) >= 145;

    /// <summary>打开 WASAPI 客户端并运行读取循环。端点断开时报告失败，由引擎下轮重试或明确降级。</summary>
    /// <param name="deviceId">所选麦克风端点或空。</param>
    /// <param name="pid">助手根进程 ID。</param>
    /// <param name="floorDb">输入检测门限，单位 dBFS。</param>
    /// <param name="token">暂停、切换选项或退出时取消捕获。</param>
    private void RunCapture(string? deviceId, uint pid, int floorDb, CancellationToken token)
    {
        try
        {
            if (deviceId is null)
            {
                using var client = ProcessActivation.OpenAsync(pid, token).GetAwaiter().GetResult();
                Run(client, true, floorDb, token);
            }
            else
            {
                using var enumerator = new MMDeviceEnumerator();
                using var device = enumerator.GetDevice(deviceId);
                using var client = device.AudioClient;
                Run(client, false, floorDb, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // 暂停或切换来源由引擎负责，不显示为设备故障。
        }
        catch (Exception ex) when (ex is COMException or TimeoutException or InvalidCastException
            or IOException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException
            or ArgumentException or NotSupportedException or UnauthorizedAccessException)
        {
            error = ex is TimeoutException ? "Windows 回录激活超时" : $"音频捕获失败 (0x{ex.HResult:X8})";
            state = CaptureState.Failed;
        }
    }

    /// <summary>循环读取事件驱动的音频缓冲区，按照共享模式 PCM 格式做本地检测。</summary>
    /// <param name="client">已激活且尚未初始化的 WASAPI 客户端。</param>
    /// <param name="loopback">是否读取选中进程的回录流。</param>
    /// <param name="floorDb">检测门限，单位 dBFS。</param>
    /// <param name="token">停止时释放设备资源。</param>
    private void Run(AudioClient client, bool loopback, int floorDb, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var detector = new LocalVoiceDetector(floorDb);
        using var ready = new AutoResetEvent(false);
        // 物理输入使用正在共享的原生混音格式，不要求设备协商新的采样规格。
        var format = loopback ? new WaveFormat(44100, 16, 2) : client.MixFormat;
        var decoder = new PcmCaptureFormat(format);
        var flags = AudioClientStreamFlags.EventCallback;
        if (loopback)
        {
            flags |= AudioClientStreamFlags.Loopback | AudioClientStreamFlags.AutoConvertPcm;
        }

        client.Initialize(AudioClientShareMode.Shared, flags, 0, 0, format, Guid.Empty);
        client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
        var capture = client.AudioCaptureClient;
        var pcm = new PcmFrames(format.SampleRate, format.Channels);
        var buffer = new short[Math.Max(client.BufferSize, 512) * format.Channels];
        var wait = new WaitHandle[] { token.WaitHandle, ready };
        Action<float[]> detect = frame =>
        {
            if (detector.Accept(frame))
            {
                Interlocked.Exchange(ref lastSpeech, Environment.TickCount64);
            }
        };
        token.ThrowIfCancellationRequested();
        client.Start();
        Interlocked.Exchange(ref readyAt, Environment.TickCount64);
        state = CaptureState.Ready;
        try
        {
            while (WaitHandle.WaitAny(wait, 35) != 0)
            {
                while (!token.IsCancellationRequested && capture.GetNextPacketSize() > 0)
                {
                    var data = capture.GetBuffer(out var frames, out var packetFlags);
                    var count = frames * format.Channels;
                    try
                    {
                        if (buffer.Length < count)
                        {
                            buffer = new short[count];
                        }

                        if ((packetFlags & AudioClientBufferFlags.Silent) != 0)
                        {
                            Array.Clear(buffer, 0, count);
                        }
                        else
                        {
                            decoder.Read(data, buffer, count);
                        }
                    }
                    finally
                    {
                        capture.ReleaseBuffer(frames);
                    }

                    // 样本已复制到本地缓冲区，无需在本地模型推理时继续占用 WASAPI 数据包。
                    pcm.Feed(buffer, count, detect);
                    Interlocked.Increment(ref packetsRead);
                }
            }
        }
        finally
        {
            client.Stop();
        }
    }

    /// <summary>通知后台立即停止读取，等后台结束后再释放取消句柄。</summary>
    public void Dispose()
    {
        stop.Cancel();
        _ = worker.ContinueWith(completed =>
        {
            _ = completed.Exception;
            stop.Dispose();
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
