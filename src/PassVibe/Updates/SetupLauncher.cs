using System.Diagnostics;
using System.Security.Cryptography;

namespace PassVibe.Updates;

/// <summary>负责当前用户安装版的交接。下载文件始终独立于运行目录，不直接写入应用宿主。</summary>
internal static class SetupLauncher
{
    private static readonly string Cache = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PassVibe", "Updates");
    private static readonly string Pending = Path.Combine(Cache, "PassVibe-setup.exe");

    /// <summary>仅清理安装版自己缓存的单个向导。若安装进程仍在占用，下次启动或更新再尝试。</summary>
    internal static void ClearPending()
    {
        try { File.Delete(Pending); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>下载到独立的临时文件，摘要和安装程序版本均匹配后才启动向导，向导等待本进程正常退出。</summary>
    /// <param name="client">使用固定 GitHub 正式版地址并核验长度与 SHA-256 的客户端。</param>
    /// <param name="release">用户已确认且匹配当前安装渠道的目标版本。</param>
    /// <param name="progress">下载期间的百分比通知。</param>
    /// <param name="token">交接前取消时保留正在运行的应用并清理本次下载。</param>
    /// <returns>已成功创建安装进程时完成，调用方随后正常退出应用。</returns>
    /// <exception cref="InvalidDataException">摘要、文件用途或版本不匹配。</exception>
    /// <exception cref="IOException">无法写入临时文件或启动安装程序。</exception>
    internal static async Task StartAsync(GitHubUpdates client, AppRelease release, IProgress<int> progress, CancellationToken token)
    {
        Directory.CreateDirectory(Cache);
        ClearPending();
        try
        {
            await using (var file = new FileStream(Pending, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                65536, FileOptions.Asynchronous))
            {
                await client.DownloadAsync(release, file, progress, token).ConfigureAwait(false);
            }

            // 从写入切换到只读句柄后复核实际将运行的文件，保持禁止改写直至安装进程启动。
            using var locked = File.OpenRead(Pending);
            var hash = await SHA256.HashDataAsync(locked, token).ConfigureAwait(false);
            if (!Convert.ToHexString(hash).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("安装程序与已校验的下载内容不一致。");
            Validate(Pending, release);
            token.ThrowIfCancellationRequested();
            using var setup = Process.Start(new ProcessStartInfo(Pending)
            {
                UseShellExecute = false,
                WorkingDirectory = Cache,
                ArgumentList = { "/SP-", "/SILENT", "/NORESTART", $"/UPDATEPID={Environment.ProcessId}" }
            }) ?? throw new IOException("无法启动安装程序。");
        }
        catch
        {
            ClearPending();
            throw;
        }
    }

    /// <summary>对照安装脚本中的产品、用途、原始文件名和四段版本，排除误命名的普通应用程序。</summary>
    /// <param name="path">已经下载校验的安装程序绝对路径。</param>
    /// <param name="release">从正式版标签解析出的安装目标。</param>
    /// <exception cref="InvalidDataException">文件并非本次发布的 PassVibe 安装向导。</exception>
    internal static void Validate(string path, AppRelease release)
    {
        var info = FileVersionInfo.GetVersionInfo(path);
        // Inno Setup 的版本字符串资源是定长字段，尾部可能以空格补齐。
        if (!release.IsSetup || info.ProductName?.TrimEnd() != "PassVibe" || info.FileDescription?.TrimEnd() != "PassVibe Setup"
            || info.OriginalFilename?.TrimEnd() != release.FileName || info.FileVersion?.TrimEnd() != $"{release.Version}.0")
            throw new InvalidDataException("安装程序标识或版本与正式版不符。");
    }
}
