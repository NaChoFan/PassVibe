using AtomUI;
using AtomUI.DesignLanguages.AntDesign;
using AtomUI.Desktop.Controls;
using AtomUI.Fonts.AlibabaSans;
using AtomUI.Localization;
using Avalonia;
using PassVibe.Diagnostics;

namespace PassVibe;

/// <summary>跨平台 Avalonia 与 AtomUI 桌面应用入口，支持只读音频诊断模式与单实例桌面运行。</summary>
internal static class Program
{
    /// <summary>应用程序主入口：处理 --probe 只读诊断参数，否则启动 AtomUI 桌面生命周期。</summary>
    /// <param name="args">命令行参数数组。</param>
    /// <returns>进程退出码，正常退出为 0。</returns>
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--probe")
        {
            return AudioProbe.Write(args[1]);
        }

        // 在当前登录会话中保持单实例运行，防止多个后台引擎同时改写媒体音量。
        using var singleInstance = new Mutex(true, @"Local\PassVibe.1", out var isFirstInstance);
        if (!isFirstInstance)
        {
            return 0;
        }

        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>构建并配置 Avalonia + AtomUI 桌面应用构建器（同时供设计器与运行时调用）。</summary>
    /// <returns>已完成平台检测、中文字体和 AtomUI 控件注册的 <see cref="AppBuilder"/>。</returns>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseAtomUIPlatformDetect()
        .WithAlibabaSansFont()
        .WithAtomUIDefaultOptions()
        .UseAtomUI(builder =>
        {
            builder.UseLanguages(LanguageTags.ZhCN, [LanguageTags.ZhCN, LanguageTags.EnUS]);
            builder.UseAlibabaSansFont();
            builder.UseDesktopControls();
            builder.UseAntDesign(static ant => ant.WithDefaultTheme(AntDesignThemes.DaybreakBlue));
        });
}
