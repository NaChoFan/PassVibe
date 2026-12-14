using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PassVibe.Updates;

/// <summary>为 Windows 独立发布目录准备同盘更新，退出前不修改现有应用文件。</summary>
internal static class WindowsInstaller
{
    private static readonly DirectoryInfo Install = new(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));

    /// <summary>只替换按发布包原样解压的独立目录，避免误移动开发输出或共享下载目录。</summary>
    internal static bool Supported => OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64
        && Install.Parent is not null && Install.Name.Equals("PassVibe", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(Install.Parent.FullName, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            StringComparison.OrdinalIgnoreCase)
        && string.Equals(Environment.ProcessPath, Path.Combine(Install.FullName, "PassVibe.exe"), StringComparison.OrdinalIgnoreCase)
        && File.Exists(Path.Combine(Install.FullName, "coreclr.dll"))
        && !Install.Attributes.HasFlag(FileAttributes.ReparsePoint);

    /// <summary>后台下载、校验和解压，同盘暂存可确保安装时仅需重命名目录。</summary>
    /// <param name="client">GitHub 下载客户端。</param>
    /// <param name="release">已经用户确认的正式版。</param>
    /// <param name="progress">下载百分比回调。</param>
    /// <param name="token">退出时取消未交接的更新。</param>
    /// <returns>更新助手就绪后完成，此时主程序应执行正常退出流程。</returns>
    /// <exception cref="IOException">无写入权限、磁盘空间不足或助手未能就绪。</exception>
    internal static async Task PrepareAsync(GitHubUpdates client, AppRelease release, IProgress<int> progress, CancellationToken token)
    {
        if (!Supported || release.Version <= GitHubUpdates.Current)
            throw new InvalidOperationException("当前目录或目标版本不支持自动更新。");

        var stage = Path.Combine(Install.Parent!.FullName, ".PassVibe-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            using (var file = new FileStream(Path.Combine(stage, "download.zip"), FileMode.CreateNew,
                FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.Asynchronous | FileOptions.DeleteOnClose))
            {
                await client.DownloadAsync(release, file, progress, token).ConfigureAwait(false);
                file.Position = 0;
                Extract(file, stage, release.Version, token);
            }
            await StartHelperAsync(stage, token).ConfigureAwait(false);
        }
        catch
        {
            // 仅清理本次随机生成的暂存目录，助手就绪后由它接管。
            try { Directory.Delete(stage, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>限制解压总量，拒绝目录穿越或错误版本，核对独立运行所需的关键文件。</summary>
    /// <param name="file">已通过 SHA-256 校验、定位至开头的 ZIP 流。</param>
    /// <param name="stage">本次创建的空暂存目录。</param>
    /// <param name="version">发布标签对应的三段版本。</param>
    /// <param name="token">在各文件之间检查退出请求。</param>
    /// <exception cref="InvalidDataException">发布包路径、容量、应用文件或版本不符合约定。</exception>
    internal static void Extract(Stream file, string stage, Version version, CancellationToken token)
    {
        using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        long remaining = 1024L * 1024 * 1024;
        foreach (var entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            var path = entry.FullName;
            if (!path.StartsWith("PassVibe/", StringComparison.Ordinal) || path.Contains('\\') || path.Contains(':')
                || path.Split('/').Any(segment => segment.EndsWith('.') || segment.EndsWith(' '))
                || (remaining -= entry.Length) < 0)
                throw new InvalidDataException("发布包目录或大小异常。");
        }
        archive.ExtractToDirectory(stage, overwriteFiles: false);

        var root = Path.Combine(stage, "PassVibe");
        foreach (var name in new[] { "PassVibe.exe", "PassVibe.dll", "PassVibe.runtimeconfig.json", "hostfxr.dll",
                     "coreclr.dll", "sherpa-onnx-c-api.dll", "silero_vad.onnx" })
        {
            if (!File.Exists(Path.Combine(root, name)))
                throw new InvalidDataException("发布包文件缺失。");
        }
        var assembly = AssemblyName.GetAssemblyName(Path.Combine(root, "PassVibe.dll"));
        if (assembly.Name != "PassVibe" || assembly.Version?.ToString(3) != version.ToString())
            throw new InvalidDataException("应用版本与发布标签不符。");
    }

    /// <summary>在应用目录之外启动系统自带的更新助手，路径通过环境变量传递，避免拼接脚本。</summary>
    /// <param name="stage">已验证的同盘暂存目录。</param>
    /// <param name="token">用户退出时放弃交接，助手收到输入流结束后退出。</param>
    /// <returns>助手已持有当前进程句柄并收到安装许可时完成。</returns>
    internal static async Task StartHelperAsync(string stage, CancellationToken token)
    {
        using var script = new StreamReader(typeof(WindowsInstaller).Assembly.GetManifestResourceStream("PassVibe.Updates.Install.ps1")!);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            WorkingDirectory = Install.Parent!.FullName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
            ArgumentList = { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script.ReadToEnd() }
        };
        start.Environment["PASSVIBE_PARENT"] = Environment.ProcessId.ToString();
        start.Environment["PASSVIBE_INSTALL"] = Install.FullName;
        start.Environment["PASSVIBE_STAGE"] = stage;
        using var helper = Process.Start(start) ?? throw new IOException("无法启动更新助手。");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var input = helper.StandardInput;
        if (await helper.StandardOutput.ReadLineAsync(timeout.Token).ConfigureAwait(false) != "ready")
            throw new IOException("更新助手未就绪。");
        token.ThrowIfCancellationRequested();
        input.WriteLine("install");
    }
}
