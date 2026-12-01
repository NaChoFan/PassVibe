using System.Runtime.InteropServices;
using PassVibe.Audio.Detection;
using NAudio.CoreAudioApi;

namespace PassVibe.Audio.Windows;

/// <summary>读取通话已经打开的 Windows 麦克风端点峰值，不启动录音流。</summary>
internal sealed class CallInputMeter : IDisposable
{
    private MMDevice? input;
    private string? endpoint;
    private PeakGate activity = new(100);
    private long retryAt;
    private string? error;

    /// <summary>读取指定输入的系统电平，连续达标时报告本地活动。设备错误时短暂退避并重试。</summary>
    /// <param name="endpointId">与已确认通话的活动录音对应的输入端点。</param>
    /// <param name="floorDb">麦克风最低峰值，单位 dBFS。</param>
    /// <param name="now">音频循环的单调时间，单位毫秒。</param>
    /// <returns>持续的输入活动及可选错误文本，不返回任何采样。</returns>
    public (bool Speech, string? Error) Read(string endpointId, int floorDb, long now)
    {
        if (endpoint != endpointId)
        {
            Reset();
            endpoint = endpointId;
        }

        if (now < retryAt)
        {
            return (false, error);
        }

        try
        {
            if (input is null)
            {
                using var enumerator = new MMDeviceEnumerator();
                input = enumerator.GetDevice(endpointId);
            }

            var peak = input.AudioMeterInformation.MasterPeakValue;
            error = null;
            return (activity.Tick(now, peak >= Math.Pow(10, floorDb / 20.0)), null);
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
        {
            Reset();
            endpoint = endpointId;
            retryAt = now + 2000;
            error = $"无法读取通话麦克风电平 (0x{ex.HResult:X8})";
            return (false, error);
        }
    }

    /// <summary>关闭系统电平句柄并清除上一设备或通话的电平状态，下次读取时可重新连接。</summary>
    public void Reset()
    {
        if (endpoint is null)
        {
            return;
        }

        input?.Dispose();
        input = null;
        endpoint = null;
        retryAt = 0;
        error = null;
        activity = new PeakGate(100);
    }

    /// <summary>退出时释放保留的系统电平句柄。</summary>
    public void Dispose() => Reset();
}
