using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PassVibe.Audio.Models;
using PassVibe.Tests.ViewModels;
using PassVibe.Updates;
using PassVibe.ViewModels;

namespace PassVibe.Tests.Updates;

[TestClass]
public sealed class UpdateTests
{
    /// <summary>构造符合仓库发布约定的离线元数据，下载链接故意指向无关域名。</summary>
    /// <param name="tag">模拟的正式版标签。</param>
    /// <param name="draft">是否为草稿。</param>
    /// <param name="prerelease">是否为预览版。</param>
    /// <param name="digest">GitHub 资产摘要。</param>
    /// <param name="platform">压缩包目标平台。</param>
    /// <returns>UTF-8 编码的 GitHub 响应。</returns>
    private static byte[] Metadata(string tag, bool draft = false, bool prerelease = false,
        string? digest = null, string platform = "win-x64") => JsonSerializer.SerializeToUtf8Bytes(new
    {
        draft, prerelease, tag_name = tag, body = "更新说明",
        assets = new[] { new { name = $"PassVibe-{tag[1..]}-{platform}.zip", state = "uploaded",
            size = 3, digest, browser_download_url = "https://example.org/untrusted" } }
    });

    /// <summary>确认当前版本、降级、草稿、预览版均不会触发更新。</summary>
    [TestMethod]
    public async Task OnlyNewStableReleasesAreOffered()
    {
        var handler = new ReleaseHandler();
        using var http = new HttpClient(handler);
        var client = new GitHubUpdates(http);
        foreach (var body in new[] { Metadata($"v{GitHubUpdates.Current}"), Metadata("v1.0.0"),
                     Metadata("v99.0.0", draft: true), Metadata("v99.0.0", prerelease: true) })
        {
            handler.Body = body;
            Assert.IsNull(await client.CheckAsync(default));
        }
        handler.Body = Metadata("v99.0.0-rc1");
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => client.CheckAsync(default));
    }

    /// <summary>确认缺少摘要、摘要格式错误、平台不符时只能查看手动下载页面。</summary>
    [TestMethod]
    public async Task UnsafeAssetsNeverReachDownload()
    {
        var handler = new ReleaseHandler();
        using var http = new HttpClient(handler);
        var client = new GitHubUpdates(http);
        foreach (var body in new[] { Metadata("v99.0.1"), Metadata("v99.0.1", digest: "sha256:" + new string('X', 64)),
                     Metadata("v99.0.1", digest: "sha256:" + new string('a', 64), platform: "osx-x64") })
        {
            handler.Body = body;
            var release = await client.CheckAsync(default);
            Assert.IsNotNull(release);
            Assert.IsNull(release.Sha256);
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
                client.DownloadAsync(release, Stream.Null, new Progress<int>(), default));
        }
        Assert.AreEqual(3, handler.Requests.Count);
    }

    /// <summary>仅下载固定仓库内与版本号匹配的包，截断、超长或同长度篡改均失败。</summary>
    [TestMethod]
    public async Task DownloadChecksOriginLengthAndHash()
    {
        byte[] zip = [1, 2, 3];
        var handler = new ReleaseHandler { Body = Metadata("v99.1.0", digest: "sha256:" + Convert.ToHexString(SHA256.HashData(zip))) };
        using var http = new HttpClient(handler);
        var client = new GitHubUpdates(http);
        var release = await client.CheckAsync(default);
        Assert.IsNotNull(release);
        Assert.AreEqual("https://api.github.com/repos/NaChoFan/PassVibe/releases/latest", handler.Requests.Single());
        handler.Body = zip;
        using var file = new MemoryStream();
        await client.DownloadAsync(release, file, new Progress<int>(), default);
        Assert.AreEqual("https://github.com/NaChoFan/PassVibe/releases/download/v99.1.0/PassVibe-99.1.0-win-x64.zip", handler.Requests.Last());
        CollectionAssert.AreEqual(zip, file.ToArray());
        foreach (var invalid in new byte[][] { [1, 2], [1, 2, 3, 4], [1, 2, 0] })
        {
            handler.Body = invalid;
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
                client.DownloadAsync(release, Stream.Null, new Progress<int>(), default));
        }
    }

    /// <summary>验证压缩包解压不会越过暂存目录，且缺少运行库时禁止交接。</summary>
    [TestMethod]
    public void InvalidZipLayoutIsRejected()
    {
        var stage = Directory.CreateTempSubdirectory();
        try
        {
            foreach (var path in new[] { "PassVibe/../bad.exe", "bad.exe", "PassVibe/file:other", "PassVibe/PassVibe.exe" })
            {
                using var zip = new MemoryStream();
                using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
                    archive.CreateEntry(path);
                zip.Position = 0;
                Assert.ThrowsExactly<InvalidDataException>(() => WindowsInstaller.Extract(zip, stage.FullName, new(2, 0, 0), default));
            }
            Assert.IsFalse(File.Exists(Path.Combine(stage.FullName, "bad.exe")));
        }
        finally { stage.Delete(recursive: true); }
    }

    /// <summary>后台网络失败不打扰使用，手动失败可重试，发现更新后不会自行下载或退出。</summary>
    [TestMethod]
    public async Task BackgroundCheckIsSilentAndNeverInstalls()
    {
        var handler = new ReleaseHandler { Status = HttpStatusCode.Forbidden };
        using var http = new HttpClient(handler);
        var vm = new UpdateViewModel(new GitHubUpdates(http), () => Assert.Fail("不得退出"));
        await vm.CheckAsync(automatic: true);
        Assert.IsFalse(vm.HasMessage);
        await vm.CheckAsync();
        Assert.IsTrue(vm.Message.Contains("无法检查"));
        handler.Status = HttpStatusCode.OK;
        handler.Body = Metadata("v99.1.0", digest: "sha256:" + new string('a', 64));
        await vm.CheckAsync(automatic: true);
        Assert.IsTrue(vm.TrayLabel.Contains("99.1.0"));
        Assert.AreEqual("更新说明", vm.Notes);
        Assert.IsTrue(vm.Idle);
        vm.Stop();
        await vm.CheckAsync();
        Assert.AreEqual(3, handler.Requests.Count);
    }

    /// <summary>关闭自动检查后执行按钮命令，仍应查询一次正式版并显示可收起的结果。</summary>
    /// <returns>等待手动查询结束，避免依赖模拟网络响应是否同步完成。</returns>
    [TestMethod]
    public async Task ManualCommandWorksWithAutomaticChecksDisabled()
    {
        var handler = new ReleaseHandler { Body = Metadata($"v{GitHubUpdates.Current}") };
        using var http = new HttpClient(handler);
        var settings = new SettingsViewModel(new FakeDuckingEngine(), null)
        {
            Updates = new UpdateViewModel(new GitHubUpdates(http)),
            AutoCheckUpdates = false
        };
        var updates = settings.Updates;
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        updates.PropertyChanged += (_, _) =>
        {
            if (updates.Idle && updates.HasMessage) completed.TrySetResult();
        };
        updates.CheckCommand.Execute(null);
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.AreEqual(1, handler.Requests.Count);
        Assert.AreEqual("当前已是最新正式版。", updates.Message);
        Assert.IsFalse(settings.AutoCheckUpdates);
        updates.DismissCommand.Execute(null);
        Assert.IsFalse(updates.HasMessage);
    }

    /// <summary>旧设置默认检查，开关不重启检测引擎，调整音频参数后仍保留用户选择。</summary>
    [TestMethod]
    public void CheckPreferenceSurvivesAudioChanges()
    {
        Assert.IsTrue(JsonSerializer.Deserialize<DuckingSettings>("{}")!.AutoCheckUpdates);
        var engine = new FakeDuckingEngine();
        var vm = new SettingsViewModel(engine, null);
        var before = engine.ConfigureCount;
        vm.AutoCheckUpdates = false;
        Assert.AreEqual(before, engine.ConfigureCount);
        vm.SelectFocusCommand.Execute(null);
        Assert.IsFalse(vm.AutoCheckUpdates);
        Assert.IsFalse(engine.LastSettings!.AutoCheckUpdates);
    }
}
