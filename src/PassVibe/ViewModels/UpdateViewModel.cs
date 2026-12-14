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
    private bool busy;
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
            if (busy) return;
            message = "";
            release = null;
            Refresh();
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>设置顶部显示的当前版本与手动查询入口。</summary>
    public string CheckLabel => $"v{GitHubUpdates.Current} · 检查更新";

    /// <summary>托盘菜单提示用户可在设置窗口查看新版。</summary>
    public string TrayLabel => release is null ? "打开设置" : $"打开设置 · 新版 v{release.Version}";

    /// <summary>查询或安装期间禁用重复操作。</summary>
    public bool Idle => !busy;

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

    /// <summary>手动查询不受后台检查开关限制。</summary>
    public ICommand CheckCommand { get; }

    /// <summary>用户明确同意下载并重启后才运行。</summary>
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

    /// <summary>串行查询正式版，自动检查失败保持安静，手动检查展示可操作的反馈。</summary>
    /// <param name="automatic">是否来自后台计划。</param>
    /// <returns>检查和界面状态同步后完成。</returns>
    internal async Task CheckAsync(bool automatic = false)
    {
        if (busy || client is null || lifetime.IsCancellationRequested) return;
        busy = true;
        if (!automatic)
        {
            release = null;
            message = "正在检查更新…";
        }
        Refresh();
        try
        {
            release = await client.CheckAsync(lifetime.Token);
            message = release is null ? (automatic ? "" : "当前已是最新正式版。")
                : CanInstall ? $"发现新版 v{release.Version} · 下载后将重启 PassVibe"
                : $"发现新版 v{release.Version}，请前往 GitHub 下载对应版本。";
        }
        catch (Exception)
        {
            if (!automatic && !lifetime.IsCancellationRequested)
                message = "无法检查更新，请稍后重试或访问 GitHub。";
        }
        finally
        {
            busy = false;
            Refresh();
        }
    }

    /// <summary>仅在点击安装后后台准备文件，助手就绪后才请求正常退出。</summary>
    /// <returns>准备失败则恢复按钮并保留手动下载入口。</returns>
    private async Task InstallAsync()
    {
        if (busy || !CanInstall || client is null || release is not { } target || lifetime.IsCancellationRequested) return;
        busy = true;
        message = $"正在下载 v{target.Version}…";
        Refresh();
        var progress = new Progress<int>(percent =>
        {
            if (!busy) return;
            message = percent == 100 ? "正在校验并准备重启…" : $"正在下载 v{target.Version} · {percent}%";
            PropertyChanged?.Invoke(this, new(nameof(Message)));
        });
        try
        {
            await Task.Run(() => WindowsInstaller.PrepareAsync(client, target, progress, lifetime.Token));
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
            busy = false;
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
