using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using PassVibe.Audio.Services;
using PassVibe.ViewModels;
using PassVibe.Views;
using PassVibe.Startup;
using PassVibe.Updates;

namespace PassVibe;

/// <summary>跨平台 Avalonia 应用对象，负责组合音频降音引擎、主窗口与原生系统托盘生命周期。</summary>
public partial class App : Application
{
    private IDuckingEngine? engine;
    private SettingsWindow? settingsWindow;
    private IClassicDesktopStyleApplicationLifetime? desktopLifetime;

    /// <summary>加载声明式 App.axaml 样式与系统托盘资源。</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>在框架初始化完成后创建平台对应的音频引擎、视图模型和主设置窗口。</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktopLifetime = desktop;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.Exit += OnDesktopExit;

            engine = DuckingEngineFactory.Create();
            var executable = Path.Combine(AppContext.BaseDirectory, "PassVibe.exe");
            var loginStartup = OperatingSystem.IsWindows() && File.Exists(executable)
                ? new WindowsLoginStartup(executable) : null;
            var viewModel = new SettingsViewModel(engine, new SettingsStore(), loginStartup)
            {
                Updates = new UpdateViewModel(new GitHubUpdates(), Shutdown,
                    desktop.Args?.Contains("--update-failed") == true)
            };
            DataContext = viewModel;

            settingsWindow = new SettingsWindow(viewModel, UpdateTrayTooltip);
            // 登录启动时先留在托盘；桌面生命周期会自动显示 MainWindow，因此只在需要展示时设置它。
            if (!OperatingSystem.IsWindows() || desktop.Args?.Contains(WindowsLoginStartup.TrayArgument) != true)
            {
                desktop.MainWindow = settingsWindow;
                settingsWindow.Show();
            }

            _ = viewModel.Updates.MonitorAsync(() => viewModel.AutoCheckUpdates);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>更新托盘图标悬停提示文本，使其同步显示当前降音状态。</summary>
    /// <param name="status">当前引擎状态摘要。</param>
    private void UpdateTrayTooltip(string status)
    {
        var icons = TrayIcon.GetIcons(this);
        var tray = icons?.FirstOrDefault();
        if (tray is null)
        {
            return;
        }

        var label = "通透律动 · " + status;
        var tooltip = label.Length <= 63 ? label : label[..63];
        if (tray.ToolTipText != tooltip)
        {
            tray.ToolTipText = tooltip;
        }
    }

    /// <summary>响应托盘图标单击，唤起并前置设置窗口。</summary>
    /// <param name="sender">触发事件的托盘图标。</param>
    /// <param name="e">事件参数。</param>
    private void OnTrayIconClicked(object? sender, EventArgs e) => settingsWindow?.ShowAndActivate();

    /// <summary>响应托盘菜单中的“打开设置”项。</summary>
    /// <param name="sender">菜单项。</param>
    /// <param name="e">事件参数。</param>
    private void OnOpenSettingsClicked(object? sender, EventArgs e) => settingsWindow?.ShowAndActivate();

    /// <summary>响应托盘菜单中的“退出”项，允许窗口真正关闭并结束应用进程。</summary>
    /// <param name="sender">菜单项。</param>
    /// <param name="e">事件参数。</param>
    private void OnExitClicked(object? sender, EventArgs e) => Shutdown();

    /// <summary>托盘退出与更新重启共用正常关闭路径，确保引擎归还音量。</summary>
    private void Shutdown()
    {
        settingsWindow?.PrepareForExit();
        desktopLifetime?.Shutdown();
    }

    /// <summary>在桌面生命周期退出时安全停止引擎并恢复受控媒体音量。</summary>
    /// <param name="sender">桌面生命周期对象。</param>
    /// <param name="e">退出参数。</param>
    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        (DataContext as SettingsViewModel)?.Updates.Stop();
        settingsWindow?.PrepareForExit();
        engine?.Dispose();
        engine = null;
    }
}
