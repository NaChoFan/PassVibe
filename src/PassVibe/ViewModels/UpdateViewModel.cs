using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Input;
using PassVibe.Updates;

namespace PassVibe.ViewModels;

/// <summary>管理更新提示与显式安装命令。所有可观察状态均在界面线程修改。</summary>
internal sealed class UpdateViewModel : INotifyPropertyChanged
{
    private readonly GitHubUpdates? client;
    private readonly Action? shutdown;
    private readonly CancellationTokenSource lifetime = new();
    private AppRelease? release;
    private CancellationTokenSource? operation;
    private bool checkingAutomatically;
    private string message;

    /// <summary>绑定更新操作，设计器不传客户端，禁止联网或启动外部程序。</summary>
    /// <param name="client">正式版查询与下载客户端。</param>
    /// <param name="shutdown">助手就绪后恢复媒体音量并正常退出的回调。</param>
    /// <param name="failed">上次更新未能启动时，显示回退提示。</param>
    internal UpdateViewModel(GitHubUpdates? client = null, Action? shutdown = null, bool failed = false)
    {
        this.client = client;
        this.shutdown = shutdown;
        message = failed ? "更新未完成，已重新打开原版本。请前往 GitHub 手动更新。" : "";
        CheckCommand = new RelayCommand(() => _ = CheckAsync());
        InstallCommand = new RelayCommand(() => _ = InstallAsync());
        OpenPageCommand = new RelayCommand(OpenPage);
        DismissCommand = new RelayCommand(() =>
        {
            if (!Idle) return;
            message = "";
            release = null;
            CanRetry = false;
            Refresh();
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>设置顶部显示的当前版本与手动查询入口。</summary>
    public string CheckLabel => $"v{GitHubUpdates.Current} · 检查更新";

    /// <summary>托盘菜单提示用户可在设置窗口查看新版。</summary>
    public string TrayLabel => release is null ? "打开设置" : $"打开设置 · 新版 v{release.Version}";

    /// <summary>仅在没有检查或安装任务时允许确认下载及收起结果。</summary>
    public bool Idle => operation is null;

    /// <summary>允许手动检查打断后台请求，手动查询和安装交接期间则禁止再次提交。</summary>
    public bool CanCheck => Idle || checkingAutomatically;

    /// <summary>上一次手动查询失败时在固定提示区提供重试入口，无需重新滚动到设置卡片。</summary>
    public bool CanRetry { get; private set; }

    /// <summary>仅当有操作反馈或新版信息时展开提示。</summary>
    public bool HasMessage => message.Length > 0;

    /// <summary>上次检查、下载或回退的中文状态提示。</summary>
    public string Message => message;

    /// <summary>发布说明按纯文本显示，超长时可在发布页查看全文。</summary>
    public string Notes => release?.Notes ?? "";

    /// <summary>是否存在非空发布说明。</summary>
    public bool HasNotes => Notes.Length > 0;

    /// <summary>只对可安全替换且有摘要的 Windows 发布版显示安装命令。</summary>
    public bool CanInstall => release?.Sha256 is not null && WindowsInstaller.Supported && shutdown is not null;

    /// <summary>确认按钮标明实际升级方式，安装版交给安装程序，便携版替换后重启。</summary>
    public string InstallLabel => WindowsInstaller.IsInstalled ? "下载并安装" : "下载并重启";

    /// <summary>手动查询不受后台检查开关限制。</summary>
    public ICommand CheckCommand { get; }

    /// <summary>用户明确同意下载并安装或重启后才运行。</summary>
    public ICommand InstallCommand { get; }

    /// <summary>打开固定仓库的对应发布页，供手动下载或查阅完整说明。</summary>
    public ICommand OpenPageCommand { get; }

    /// <summary>收起本次检查结果，下一次检查时重新获取发布信息。</summary>
    public ICommand DismissCommand { get; }

    /// <summary>启动稍后检查一次，长期驻留时每天检查；关闭程序时停止等待。</summary>
    /// <param name="enabled">每次请求前读取最新的用户设置。</param>
    /// <returns>应用退出时完成。</returns>
    internal async Task MonitorAsync(Func<bool> enabled)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8), lifetime.Token);
            // 新版已正常运行再清理上次交接的安装包，关闭自动检查也照常清理。
            if (Idle && WindowsInstaller.IsInstalled)
                SetupLauncher.ClearPending();
            var initial = true;
            while (!lifetime.IsCancellationRequested)
            {
                if (enabled() && (!initial || !HasMessage))
                    await CheckAsync(automatic: true);
                initial = false;
                await Task.Delay(TimeSpan.FromDays(1), lifetime.Token);
            }
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
    }

    /// <summary>取消等待与尚未交接的网络操作，不阻塞程序退出。</summary>
    internal void Stop() => lifetime.Cancel();

    /// <summary>手动操作优先查询正式版，自动检查失败保持安静，手动失败允许立即重试。</summary>
    /// <param name="automatic">是否来自后台计划。</param>
    /// <returns>检查和界面状态同步后完成。</returns>
    internal async Task CheckAsync(bool automatic = false)
    {
        if (client is null || lifetime.IsCancellationRequested) return;
        if (automatic ? !Idle : !CanCheck) return;

        // 先交接状态再取消旧请求，避免网络恢复后还要等启动时的请求超时。
        using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        var previous = operation;
        operation = request;
        checkingAutomatically = automatic;
        previous?.Cancel();
        if (!automatic)
        {
            release = null;
            CanRetry = false;
            message = "正在检查更新…";
        }
        Refresh();
        try
        {
            var latest = await client.CheckAsync(request.Token);
            // 即使底层请求在取消时已经返回，旧结果也不能覆盖用户刚发起的手动检查。
            if (request.IsCancellationRequested) return;
            release = latest;
            CanRetry = false;
            if (release is null)
                message = automatic ? "" : "当前已是最新正式版。";
            else if (!CanInstall)
                message = $"发现新版 v{release.Version}，请前往 GitHub 下载对应版本。";
            else
                message = WindowsInstaller.IsInstalled
                    ? $"发现新版 v{release.Version}，下载后将退出并启动安装程序。"
                    : $"发现新版 v{release.Version}，下载后将重启 PassVibe。";
        }
        catch (Exception ex)
        {
            if (!automatic && !request.IsCancellationRequested)
            {
                CanRetry = true;
                message = ex is System.Net.Http.HttpRequestException or OperationCanceledException
                    ? "无法检查更新，请检查网络连接后重试。"
                    : "无法读取版本信息，请重试或访问 GitHub 发布页。";
            }
        }
        finally
        {
            if (operation == request)
            {
                operation = null;
                checkingAutomatically = false;
                Refresh();
            }
        }
    }

    /// <summary>仅在点击安装后后台准备文件，助手就绪后才请求正常退出。</summary>
    /// <returns>准备失败则恢复按钮并保留手动下载入口。</returns>
    private async Task InstallAsync()
    {
        if (!Idle || !CanInstall || client is null || release is not { } target || lifetime.IsCancellationRequested) return;
        using var download = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        operation = download;
        message = $"正在下载 v{target.Version}…";
        Refresh();
        var progress = new Progress<int>(percent =>
        {
            // 失败后的重试可能已有新任务，丢弃上一轮排队的界面进度。
            if (operation != download) return;
            message = percent < 100 ? $"正在下载 v{target.Version} · {percent}%"
                : WindowsInstaller.IsInstalled ? "正在校验并准备安装…" : "正在校验并准备重启…";
            PropertyChanged?.Invoke(this, new(nameof(Message)));
        });
        try
        {
            await Task.Run(() => WindowsInstaller.PrepareAsync(client, target, progress, download.Token));
            shutdown!();
        }
        catch (Exception ex)
        {
            message = ex switch
            {
                InvalidDataException => "更新包校验失败，已停止安装。",
                UnauthorizedAccessException => "安装目录不可写，请前往 GitHub 手动更新。",
                System.Net.Http.HttpRequestException or OperationCanceledException => "下载失败或超时，请稍后重试。",
                _ => "无法准备更新，请前往 GitHub 手动更新。"
            };
            operation = null;
            Refresh();
        }
    }

    /// <summary>通过默认浏览器打开发布页，浏览器不可用时保留可读地址。</summary>
    private void OpenPage()
    {
        if (client is null) return;
        var url = release?.Page ?? AppRelease.Repository + "/releases/latest";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (Exception)
        {
            message = url;
            Refresh();
        }
    }

    /// <summary>仅在更新操作的状态切换时刷新本面板及托盘菜单。</summary>
    private void Refresh() => PropertyChanged?.Invoke(this, new(string.Empty));
}
