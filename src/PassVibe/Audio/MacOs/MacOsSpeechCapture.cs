using System.Runtime.InteropServices;
using System.Text;
using PassVibe.Audio.Detection;

namespace PassVibe.Audio.MacOs;

/// <summary>使用 macOS AudioQueue 采集 16 kHz 单声道内存 PCM，并直接送入本地 Silero VAD 判定说话状态。</summary>
internal sealed class MacOsSpeechCapture : IDisposable
{
    private const int SampleRate = 16000;
    private const int BufferFrames = 512;
    private const int BufferCount = 3;
    private readonly object gate = new();
    private readonly CoreAudioInterop.AudioQueueInputCallback callback;
    private readonly LocalVoiceDetector? detector;
    private readonly float[] frameBuffer = new float[BufferFrames];
    private readonly short[] pcmBuffer = new short[BufferFrames];
    private nint queue;
    private long lastSpeech;
    private bool disposed;
    private volatile CaptureState state;
    private volatile string error = "";

    /// <summary>在 macOS 上打开指定 UID 的输入设备或系统默认输入，仅在内存中执行本地语音活动检测。</summary>
    /// <param name="deviceUid">CoreAudio 设备 UID，为空时跟随系统默认输入。</param>
    /// <param name="floorDb">本地语音检测最低电平门限，单位 dBFS。</param>
    public MacOsSpeechCapture(string? deviceUid, int floorDb)
    {
        callback = OnInputBuffer;
        if (!OperatingSystem.IsMacOS())
        {
            error = "当前不在 macOS 环境";
            state = CaptureState.Failed;
            return;
        }

        try
        {
            detector = new LocalVoiceDetector(floorDb);
            StartQueue(deviceUid);
            state = CaptureState.Ready;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            state = CaptureState.Failed;
            CleanupQueue();
        }
    }

    /// <summary>当前采集队列的运行状态。</summary>
    public CaptureState State => state;

    /// <summary>启动或采集失败时的中文原因说明。</summary>
    public string Error => error;

    /// <summary>最近 120 毫秒内是否检测到持续人声活动。</summary>
    public bool Speaking => state == CaptureState.Ready && Environment.TickCount64 - Interlocked.Read(ref lastSpeech) <= 120;

    /// <summary>初始化 AudioQueue、可选绑定指定输入设备 UID 并投入循环缓冲。</summary>
    /// <param name="deviceUid">目标 CoreAudio 输入设备 UID。</param>
    private void StartQueue(string? deviceUid)
    {
        var format = new AudioStreamBasicDescription
        {
            SampleRate = SampleRate,
            FormatId = CoreAudioInterop.FormatLinearPcm,
            FormatFlags = CoreAudioInterop.LinearPcmFlagIsSignedInteger | CoreAudioInterop.LinearPcmFlagIsPacked,
            BytesPerPacket = sizeof(short),
            FramesPerPacket = 1,
            BytesPerFrame = sizeof(short),
            ChannelsPerFrame = 1,
            BitsPerChannel = 16,
            Reserved = 0
        };

        var status = CoreAudioInterop.AudioQueueNewInput(ref format, callback, 0, 0, 0, 0, out queue);
        if (status != 0 || queue == 0)
        {
            throw new InvalidOperationException($"无法创建 macOS 音频输入队列 (OSStatus {status})");
        }

        // 若用户或自动路由指定了特定设备，则绑定到该 CoreAudio UID，避免切到蓝牙免提通道。
        if (!string.IsNullOrWhiteSpace(deviceUid))
        {
            var utf8 = Encoding.UTF8.GetBytes(deviceUid + "\0");
            var cfUid = CoreAudioInterop.CFStringCreateWithCString(0, utf8, CoreAudioInterop.CfStringEncodingUtf8);
            if (cfUid != 0)
            {
                var ptrStorage = Marshal.AllocHGlobal(nint.Size);
                try
                {
                    Marshal.WriteIntPtr(ptrStorage, cfUid);
                    var bindStatus = CoreAudioInterop.AudioQueueSetProperty(
                        queue, CoreAudioInterop.AudioQueuePropertyCurrentDevice, ptrStorage, (uint)nint.Size);
                    if (bindStatus != 0)
                    {
                        throw new InvalidOperationException($"绑定 macOS 麦克风失败 (OSStatus {bindStatus})");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(ptrStorage);
                    CoreAudioInterop.CFRelease(cfUid);
                }
            }
        }

        const uint bufferBytes = BufferFrames * sizeof(short);
        for (var i = 0; i < BufferCount; i++)
        {
            status = CoreAudioInterop.AudioQueueAllocateBuffer(queue, bufferBytes, out var buffer);
            if (status != 0)
            {
                throw new InvalidOperationException($"分配 macOS 音频缓冲区失败 (OSStatus {status})");
            }

            status = CoreAudioInterop.AudioQueueEnqueueBuffer(queue, buffer, 0, 0);
            if (status != 0)
            {
                throw new InvalidOperationException($"投入 macOS 音频缓冲区失败 (OSStatus {status})");
            }
        }

        status = CoreAudioInterop.AudioQueueStart(queue, 0);
        if (status != 0)
        {
            throw new InvalidOperationException($"启动 macOS 麦克风失败，请检查麦克风权限 (OSStatus {status})");
        }
    }

    /// <summary>在 AudioQueue 内部线程接收 32ms PCM 帧并交给 Silero VAD 实时推理。</summary>
    /// <param name="userData">未使用的上下文指针。</param>
    /// <param name="aq">回调所属队列句柄。</param>
    /// <param name="bufferPtr">就绪的音频缓冲区指针。</param>
    /// <param name="startTime">首采样时间戳指针。</param>
    /// <param name="packetCount">压缩包数量。</param>
    /// <param name="packetDescriptions">压缩包描述指针。</param>
    private void OnInputBuffer(nint userData, nint aq, nint bufferPtr, nint startTime, uint packetCount, nint packetDescriptions)
    {
        lock (gate)
        {
            if (disposed || aq == 0 || bufferPtr == 0 || detector is null)
            {
                return;
            }

            var header = Marshal.PtrToStructure<AudioQueueBufferNative>(bufferPtr);
            var sampleCount = Math.Min((int)(header.AudioDataByteSize / sizeof(short)), BufferFrames);
            if (sampleCount == BufferFrames && header.AudioData != 0)
            {
                Marshal.Copy(header.AudioData, pcmBuffer, 0, BufferFrames);
                for (var i = 0; i < BufferFrames; i++)
                {
                    frameBuffer[i] = pcmBuffer[i] / 32768f;
                }

                if (detector.Accept(frameBuffer))
                {
                    Interlocked.Exchange(ref lastSpeech, Environment.TickCount64);
                }
            }

            _ = CoreAudioInterop.AudioQueueEnqueueBuffer(aq, bufferPtr, 0, 0);
        }
    }

    /// <summary>安全停止并销毁原生 AudioQueue 句柄。</summary>
    private void CleanupQueue()
    {
        if (queue == 0)
        {
            return;
        }

        var handle = queue;
        queue = 0;
        _ = CoreAudioInterop.AudioQueueStop(handle, true);
        _ = CoreAudioInterop.AudioQueueDispose(handle, true);
    }

    /// <summary>停止麦克风捕获并释放 CoreAudio 队列与本地 VAD 模型句柄。</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            CleanupQueue();
            detector?.Dispose();
        }
    }
}
