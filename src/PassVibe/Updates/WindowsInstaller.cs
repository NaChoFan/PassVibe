using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PassVibe.Updates;

/// <summary>根据 Windows 安装布局分派更新；安装版交由安装向导维护，便携版同盘替换。</summary>
internal static class WindowsInstaller
{
    private static readonly DirectoryInfo Install = new(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
    private static readonly string LocalData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>仅在固定安装位置且同时存在安装标记与卸载记录时请求安装版资产。</summary>
    internal static bool IsInstalled => OperatingSystem.IsWindows() && IsManagedDirectory(Install.FullName, LocalData);

    /// <summary>只自动更新可识别的 x64 自包含目录，排除设置目录、开发输出及不完整的安装版。</summary>
    internal static bool Supported => OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.X64
        && Install.Parent is not null && Install.Name.Equals("PassVibe", StringComparison.OrdinalIgnoreCase)
        && !string.Equals(Install.Parent.FullName, LocalData, StringComparison.OrdinalIgnoreCase)
        && string.Equals(Environment.ProcessPath, Path.Combine(Install.FullName, "PassVibe.exe"), StringComparison.OrdinalIgnoreCase)
        && File.Exists(Path.Combine(Install.FullName, "coreclr.dll"))
        && !Install.Attributes.HasFlag(FileAttributes.ReparsePoint)
        && (IsInstalled || IsPortableDirectory(Install.FullName, LocalData));

    /// <summary>匹配安装脚本的固定路径和三个文件，防止在已复制或损坏的安装目录中执行升级。</summary>
    /// <param name="root">不带尾部分隔符的程序绝对目录。</param>
    /// <param name="localData">当前用户的本地应用数据目录。</param>
    /// <returns>仅完整的当前用户安装布局返回真，安装器写入前还会验证标记内容。</returns>
    internal static bool IsManagedDirectory(string root, string localData) =>
        string.Equals(root, Path.Combine(localData, "Programs", "PassVibe"), StringComparison.OrdinalIgnoreCase)
        && File.Exists(Path.Combine(root, "PassVibe.installed"))
        && File.Exists(Path.Combine(root, "unins000.exe"))
        && File.Exists(Path.Combine(root, "unins000.dat"));

    /// <summary>安装路径或任一安装痕迹均禁止使用整目录替换，避免破坏卸载记录。</summary>
    /// <param name="root">待判断的程序绝对目录，基础运行库检查由调用方完成。</param>
    /// <param name="localData">当前用户的本地应用数据目录。</param>
    /// <returns>目录位于安装版保留路径之外且没有安装痕迹时返回真。</returns>
    internal static bool IsPortableDirectory(string root, string localData) =>
        !string.Equals(root, Path.Combine(localData, "Programs", "PassVibe"), StringComparison.OrdinalIgnoreCase)
        && !File.Exists(Path.Combine(root, "PassVibe.installed"))
        && !File.Exists(Path.Combine(root, "unins000.exe"))
        && !File.Exists(Path.Combine(root, "unins000.dat"));

    /// <summary>下载前重新核对渠道。仅便携版解压并启动目录替换助手，安装版运行已校验的向导。</summary>
    /// <param name="client">GitHub 下载客户端。</param>
    /// <param name="release">已经用户确认的正式版。</param>
    /// <param name="progress">下载百分比回调。</param>
    /// <param name="token">退出时取消未交接的更新。</param>
    /// <returns>更新助手就绪后完成，此时主程序应执行正常退出流程。</returns>
    /// <exception cref="IOException">无写入权限、磁盘空间不足或助手未能就绪。</exception>
    internal static async Task PrepareAsync(GitHubUpdates client, AppRelease release, IProgress<int> progress, CancellationToken token)
    {
        if (!Supported || release.IsSetup != IsInstalled || release.Version <= GitHubUpdates.Current)
            throw new InvalidOperationException("当前目录或目标版本不支持自动更新。");

        if (release.IsSetup)
        {
            await SetupLauncher.StartAsync(client, release, progress, token).ConfigureAwait(false);
            return;
        }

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
        if (!IsPortableDirectory(root, LocalData))
            throw new InvalidDataException("便携包中含有安装版文件。");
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
