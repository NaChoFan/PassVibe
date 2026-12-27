namespace PassVibe.Tests.Updates;

/// <summary>分别控制启动请求和手动请求的返回时机，模拟已取消的后台请求迟到。</summary>
internal sealed class ManualCheckHandler : HttpMessageHandler
{
    /// <summary>首个请求保持挂起，直到测试模拟启动时的网络恢复。</summary>
    internal TaskCompletionSource<HttpResponseMessage> Automatic { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>第二个请求由用户主动发起，独立于启动请求完成。</summary>
    internal TaskCompletionSource<HttpResponseMessage> Manual { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>保存启动请求收到的取消令牌，便于核对手动检查是否已通知旧请求停止。</summary>
    internal CancellationToken FirstToken { get; private set; }

    /// <summary>记录实际网络请求次数，包括错误地发起的重复查询或下载。</summary>
    internal int Count { get; private set; }

    /// <summary>故意忽略首个请求的取消信号，以便验证已排队的响应不会覆盖新结果。</summary>
    /// <param name="request">本次 GitHub 检查请求，不访问真实网络。</param>
    /// <param name="cancellationToken">由更新客户端传入的取消令牌。</param>
    /// <returns>由测试控制完成时间的响应任务。</returns>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (++Count == 1)
        {
            FirstToken = cancellationToken;
            return Automatic.Task;
        }
        return Manual.Task;
    }
}
