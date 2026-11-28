using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PassVibe.ViewModels;
using AtomWindow = AtomUI.Desktop.Controls.Window;

namespace PassVibe.Views;

/// <summary>基于 AtomUI 的跨平台主设置窗口，仅保留窗口生命周期、托盘隐藏和定时快照刷新等纯视图行为。</summary>
public partial class SettingsWindow : AtomWindow
{
    private readonly DispatcherTimer? timer;
    private readonly SettingsViewModel? viewModel;
    private readonly Action<string>? onStatusChanged;
    private bool exiting;

    /// <summary>无参构造方法专供 Avalonia 设计器加载，不启动后台轮询定时器。</summary>
    public SettingsWindow()
    {
        InitializeComponent();
    }

    /// <summary>绑定跨平台视图模型并启动周期状态刷新，将实时状态同步到系统托盘提示。</summary>
    /// <param name="viewModel">主设置视图模型实例。</param>
    /// <param name="onStatusChanged">状态文本更新回调，用于同步托盘提示。</param>
    internal SettingsWindow(SettingsViewModel viewModel, Action<string> onStatusChanged)
        : this()
    {
        this.viewModel = viewModel;
        this.onStatusChanged = onStatusChanged;
        DataContext = viewModel;
        timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(140)
        };
        timer.Tick += OnRefreshTick;
        timer.Start();
        onStatusChanged(viewModel.Status);
    }

    /// <summary>从托盘恢复隐藏或最小化的主窗口并将其激活到前台。</summary>
    public void ShowAndActivate()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Activate();
    }

    /// <summary>窗口进入最小化状态后将其隐藏，释放任务栏位置，继续在托盘处理音频。</summary>
    /// <param name="change">Avalonia 已提交的窗口属性变更。</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && WindowState == WindowState.Minimized && !exiting)
        {
            // 等待系统结束最小化回调再隐藏；用户已从托盘恢复时取消此次隐藏。
            Dispatcher.UIThread.Post(() =>
            {
                if (!exiting && WindowState == WindowState.Minimized && IsVisible)
                {
                    Hide();
                }
            });
        }
    }

    /// <summary>标记显式退出并停止界面刷新定时器，使后续关闭动作释放窗口。</summary>
    public void PrepareForExit()
    {
        exiting = true;
        timer?.Stop();
    }

    /// <summary>常规关闭窗口时仅隐藏到系统托盘，显式退出或系统关机时允许真正关闭。</summary>
    /// <param name="e">窗口关闭事件参数。</param>
    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!exiting && e.CloseReason == WindowCloseReason.WindowClosing)
        {
            e.Cancel = true;
            Hide();
        }
    }

    /// <summary>窗口销毁时确保定时器已停止，防止释放后继续访问视图模型。</summary>
    /// <param name="e">窗口关闭完成事件参数。</param>
    protected override void OnClosed(EventArgs e)
    {
        timer?.Stop();
        base.OnClosed(e);
    }

    /// <summary>周期拉取音频引擎最新快照并同步系统托盘提示文本。</summary>
    /// <param name="sender">界面调度定时器。</param>
    /// <param name="e">事件参数。</param>
    private void OnRefreshTick(object? sender, EventArgs e)
    {
        if (viewModel is null)
        {
            return;
        }

        viewModel.UpdateSnapshot();
        onStatusChanged?.Invoke(viewModel.Status);
    }
}
