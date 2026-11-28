using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class ProcessActivation : IActivationCompletion, IAgileObject
{
    private readonly TaskCompletionSource<IAudioClient> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>异步请求 Windows 进程树回录，限制等待时间并响应取消。</summary>
    /// <param name="pid">用户选定播放会话对应的根进程 ID。</param>
    /// <param name="cancellationToken">停止此捕获时取消操作。</param>
    /// <returns>由调用方释放的 WASAPI 音频客户端。</returns>
    /// <exception cref="COMException">系统不支持、对象失效或拒绝激活。</exception>
    /// <exception cref="TimeoutException">系统没有在限定时间内返回结果。</exception>
    public static async Task<AudioClient> OpenAsync(uint pid, CancellationToken cancellationToken)
    {
        var handler = new ProcessActivation();
        var guid = typeof(IAudioClient).GUID;
        var native = Marshal.AllocCoTaskMem(12);
        try
        {
            // AUDIOCLIENT_ACTIVATION_PARAMS：进程回录，包含目标进程树。
            Marshal.WriteInt32(native, 0, 1);
            Marshal.WriteInt32(native, 4, unchecked((int)pid));
            Marshal.WriteInt32(native, 8, 0);
            var blob = new ActivationBlob { Type = 65, Size = 12, Data = native };
            Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(
                @"VAD\Process_Loopback", ref guid, ref blob, handler, out var operation));
            try
            {
                var client = await handler.completion.Task.WaitAsync(TimeSpan.FromMilliseconds(1200), cancellationToken)
                    .ConfigureAwait(false);
                return new AudioClient(client);
            }
            finally
            {
                GC.KeepAlive(operation);
                GC.KeepAlive(handler);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(native);
        }
    }

    /// <summary>把 Windows 返回的客户端或错误转交等待任务，避免异常跨 COM 边界传播。</summary>
    /// <param name="operation">已经完成的激活操作。</param>
    /// <returns>回调已处理时返回零。</returns>
    public int ActivateCompleted(IActivationOperation operation)
    {
        try
        {
            Marshal.ThrowExceptionForHR(operation.GetActivateResult(out var result, out var activated));
            Marshal.ThrowExceptionForHR(result);
            completion.TrySetResult((IAudioClient)activated!);
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }

        return 0;
    }

    /// <summary>进入 Windows 原生音频激活 API，由指定回调异步接收结果。</summary>
    /// <param name="path">Windows 的虚拟进程回录设备路径。</param>
    /// <param name="interfaceId">需要激活的核心音频接口 ID。</param>
    /// <param name="parameters">请求包含指定进程树的 PROPVARIANT。</param>
    /// <param name="handler">可跨 COM apartment 使用的完成回调。</param>
    /// <param name="operation">由 Windows 返回的异步操作对象。</param>
    /// <returns>提交请求的 HRESULT。</returns>
    [DllImport("Mmdevapi.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int ActivateAudioInterfaceAsync(string path, ref Guid interfaceId,
        ref ActivationBlob parameters, IActivationCompletion handler, out IActivationOperation operation);
}
