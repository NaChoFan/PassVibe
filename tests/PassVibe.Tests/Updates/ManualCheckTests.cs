using System.Net;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PassVibe.Updates;
using PassVibe.ViewModels;

namespace PassVibe.Tests.Updates;

/// <summary>覆盖开机离线、恢复网络后立即重试，以及自动与手动查询的交接行为。</summary>
[TestClass]
public sealed class ManualCheckTests
{
    /// <summary>模拟 GitHub 正式版响应，省略安装资产以隔离真实安装环境。</summary>
    /// <param name="version">不包含 v 前缀的三段版本号。</param>
    /// <returns>更新客户端可读取的 UTF-8 JSON 字节。</returns>
    private static byte[] Metadata(string version) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        draft = false, prerelease = false, tag_name = $"v{version}", assets = Array.Empty<object>()
    });

    /// <summary>后台失败不弹出提示，手动失败显示重试入口，恢复联网后可立即取得新版本。</summary>
    /// <returns>三次查询及反馈状态均验证完毕时完成。</returns>
    [TestMethod]
    public async Task OfflineStartupAndManualFailureDoNotThrottleRetry()
    {
        var handler = new ReleaseHandler { Status = HttpStatusCode.ServiceUnavailable };
        using var http = new HttpClient(handler);
        var updates = new UpdateViewModel(new GitHubUpdates(http));
        await updates.CheckAsync(automatic: true);
        Assert.IsFalse(updates.HasMessage);
        Assert.IsTrue(updates.CanCheck);

        await updates.CheckAsync();
        Assert.IsTrue(updates.CanRetry);
        StringAssert.Contains(updates.Message, "重试");
        handler.Status = HttpStatusCode.OK;
        handler.Body = Metadata("99.0.0");
        await updates.CheckAsync();
        Assert.IsFalse(updates.CanRetry);
        StringAssert.Contains(updates.Message, "v99.0.0");
        Assert.AreEqual(3, handler.Requests.Count);
        Assert.IsTrue(handler.Requests.All(url => url.EndsWith("/releases/latest", StringComparison.Ordinal)));
    }

    /// <summary>手动操作取消挂起的启动请求，旧响应不能释放新任务的占用状态或覆盖已完成的结果。</summary>
    /// <param name="automaticFirst">是否在手动请求仍等待时返回旧响应，另一路径模拟手动请求先完成。</param>
    /// <returns>两次请求分别结束并验证没有额外查询或下载时完成。</returns>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ManualCheckSupersedesHangingStartupRequest(bool automaticFirst)
    {
        var handler = new ManualCheckHandler();
        using var http = new HttpClient(handler);
        var updates = new UpdateViewModel(new GitHubUpdates(http));
        var startup = updates.CheckAsync(automatic: true);
        Assert.IsTrue(updates.CanCheck);
        Assert.IsFalse(updates.HasMessage);

        var manual = updates.CheckAsync();
        Assert.IsTrue(handler.FirstToken.IsCancellationRequested);
        Assert.AreEqual(2, handler.Count);
        var stale = new HttpResponseMessage { Content = new ByteArrayContent(Metadata("99.0.0")) };
        if (automaticFirst)
        {
            handler.Automatic.SetResult(stale);
            await startup.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.IsFalse(updates.CanCheck);
        StringAssert.Contains(updates.Message, "正在检查");
        updates.CheckCommand.Execute(null);
        updates.InstallCommand.Execute(null);
        await updates.CheckAsync(automatic: true).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.AreEqual(2, handler.Count);
        handler.Manual.SetResult(new HttpResponseMessage
        {
            Content = new ByteArrayContent(Metadata(GitHubUpdates.Current.ToString()))
        });
        await manual.WaitAsync(TimeSpan.FromSeconds(5));
        if (!automaticFirst)
        {
            handler.Automatic.SetResult(stale);
            await startup.WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.IsTrue(updates.Idle);
        Assert.IsTrue(updates.CanCheck);
        Assert.IsFalse(updates.CanRetry);
        Assert.AreEqual("当前已是最新正式版。", updates.Message);
    }
}
