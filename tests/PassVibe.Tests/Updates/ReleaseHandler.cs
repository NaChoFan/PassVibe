using System.Net;

namespace PassVibe.Tests.Updates;

/// <summary>离线模拟 GitHub 的发布元数据与压缩包响应，记录实际发起的请求。</summary>
internal sealed class ReleaseHandler : HttpMessageHandler
{
    /// <summary>测试指定的响应内容，每次请求创建独立的响应对象。</summary>
    internal byte[] Body { get; set; } = [];

    /// <summary>模拟网络错误或 GitHub 接口限流。</summary>
    internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    /// <summary>请求顺序用于验证检查操作不会自行下载。</summary>
    internal List<string> Requests { get; } = [];

    /// <summary>返回离线响应，取消时不记录请求。</summary>
    /// <param name="request">被测代码发出的 HTTP 请求。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>指定状态码与内容的响应。</returns>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request.RequestUri!.AbsoluteUri);
        return Task.FromResult(new HttpResponseMessage(Status) { Content = new ByteArrayContent(Body) });
    }
}
