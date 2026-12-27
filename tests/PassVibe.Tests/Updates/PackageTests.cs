using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PassVibe.Updates;

namespace PassVibe.Tests.Updates;

/// <summary>验证两个 Windows 渠道的资产选择、安装边界及工作流刚构建的真实交付文件。</summary>
[TestClass]
public sealed class PackageTests
{
    /// <summary>同一正式版混有普通宿主、错误版本、便携包和安装包时，只接受当前渠道的确切名称与摘要。</summary>
    /// <param name="installed">真表示安装版，假表示便携版。</param>
    /// <returns>验证检查、确认下载及禁止跨渠道回退之后完成。</returns>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OnlyTheMatchingPackageCanBeDownloaded(bool installed)
    {
        const string setup = "PassVibe-99.1.0-win-x64-setup.exe";
        const string zip = "PassVibe-99.1.0-win-x64.zip";
        var expected = installed ? setup : zip;
        var other = installed ? zip : setup;
        byte[] bytes = [10, 20, 30];
        var handler = new ReleaseHandler { Body = Metadata(expected, other, bytes) };
        using var http = new HttpClient(handler);
        var client = new GitHubUpdates(http, installed);
        var release = await client.CheckAsync(default);
        Assert.IsNotNull(release);
        Assert.AreEqual(1, handler.Requests.Count);
        Assert.AreEqual($"https://github.com/NaChoFan/PassVibe/releases/download/v99.1.0/{expected}", release.Package);
        handler.Body = bytes;
        await client.DownloadAsync(release, Stream.Null, new Progress<int>(), default);
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
            client.DownloadAsync(release with { IsSetup = !installed }, Stream.Null, new Progress<int>(), default));
        Assert.AreEqual(2, handler.Requests.Count);

        handler.Body = Metadata("PassVibe.exe", other, bytes);
        var missing = await client.CheckAsync(default);
        Assert.IsNotNull(missing);
        Assert.IsNull(missing.Sha256);
    }

    /// <summary>生成服务器响应，优先列出错误版本及另一渠道，避免按返回顺序选择资产。</summary>
    /// <param name="name">最后一项文件名，可以是正式资产或无关的普通程序。</param>
    /// <param name="other">另一渠道资产名。</param>
    /// <param name="data">用于生成正确摘要的文件内容。</param>
    /// <returns>可直接用于 HTTP 测试的正式版 JSON。</returns>
    private static byte[] Metadata(string name, string other, byte[] data) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        draft = false, prerelease = false, tag_name = "v99.1.0",
        assets = new[] { "PassVibe-99.0.0-win-x64-setup.exe", other, name }.Select(file => new
        {
            name = file, state = "uploaded", size = data.Length,
            digest = "sha256:" + Convert.ToHexString(SHA256.HashData(file == name ? data : [0]))
        })
    });

    /// <summary>安装目录损坏、安装副本被复制到别处时，不允许回退为便携版整目录替换。</summary>
    [TestMethod]
    public void IncompleteOrCopiedInstallationsCannotBeSwapped()
    {
        var data = Directory.CreateTempSubdirectory();
        try
        {
            var root = data.CreateSubdirectory("Programs/PassVibe").FullName;
            var portable = data.CreateSubdirectory("Downloads/PassVibe").FullName;
            Assert.IsTrue(WindowsInstaller.IsPortableDirectory(portable, data.FullName));
            Assert.IsFalse(WindowsInstaller.IsPortableDirectory(root, data.FullName));
            foreach (var name in new[] { "PassVibe.installed", "unins000.exe", "unins000.dat" })
            {
                Assert.IsFalse(WindowsInstaller.IsManagedDirectory(root, data.FullName));
                File.WriteAllText(Path.Combine(root, name), "");
                File.WriteAllText(Path.Combine(portable, name), "");
                Assert.IsFalse(WindowsInstaller.IsPortableDirectory(portable, data.FullName));
            }
            Assert.IsTrue(WindowsInstaller.IsManagedDirectory(root, data.FullName));
            Assert.IsFalse(WindowsInstaller.IsManagedDirectory(portable, data.FullName));
        }
        finally { data.Delete(recursive: true); }
    }

    /// <summary>发布机用生产代码解压便携包并检验安装器 PE 元数据，同时验证应用宿主不能冒充安装程序。</summary>
    [TestMethod, TestCategory("ReleasePackage")]
    public void BuiltPackagesMatchTheUpdater()
    {
        var dir = Environment.GetEnvironmentVariable("PASSVIBE_PACKAGES");
        if (string.IsNullOrEmpty(dir)) Assert.Inconclusive("发布验证需指定 PASSVIBE_PACKAGES。");
        var release = new AppRelease(GitHubUpdates.Current, "");
        var setup = release with { IsSetup = true };
        var stage = Directory.CreateTempSubdirectory();
        try
        {
            using var zip = File.OpenRead(Path.Combine(dir, release.FileName));
            WindowsInstaller.Extract(zip, stage.FullName, release.Version, default);
            var executable = Path.Combine(stage.FullName, "PassVibe", "PassVibe.exe");
            Assert.ThrowsExactly<InvalidDataException>(() => SetupLauncher.Validate(executable, setup));
            var path = Path.Combine(dir, setup.FileName);
            SetupLauncher.Validate(path, setup);
            Assert.ThrowsExactly<InvalidDataException>(() => SetupLauncher.Validate(path, setup with { Version = new(0, 0, 1) }));
        }
        finally { stage.Delete(recursive: true); }
    }
}
