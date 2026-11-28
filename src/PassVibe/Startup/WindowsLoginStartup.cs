using System.Runtime.Versioning;
using Microsoft.Win32;

namespace PassVibe.Startup;

/// <summary>使用 Windows 当前用户的 Run 启动项，登录后将本程序启动到托盘。</summary>
[SupportedOSPlatform("windows")]
internal sealed class WindowsLoginStartup : ILoginStartup
{
    internal const string TrayArgument = "--start-in-tray";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string EntryName = "PassVibe";
    private readonly string command;

    /// <summary>为当前发布位置生成带引号的绝对启动命令，兼容路径中的空格。</summary>
    /// <param name="executable">含应用宿主文件名的绝对路径。</param>
    public WindowsLoginStartup(string executable) => command = $"\"{executable}\" {TrayArgument}";

    /// <summary>查询此副本的实际启动项；选中时注册当前路径，取消时仅移除本程序的条目。</summary>
    /// <exception cref="IOException">启动命令超过 Windows Run 项限制，或注册表无法读写。</exception>
    public bool IsRegistered
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(EntryName) as string, command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            if (value)
            {
                if (command.Length > 260)
                {
                    throw new IOException("程序路径过长，请把程序移到较短的路径后再开启。");
                }

                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                key.SetValue(EntryName, command, RegistryValueKind.String);
            }
            else
            {
                // 取消设置无需创建注册表项，也不会移除其他应用的自启配置。
                using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                key?.DeleteValue(EntryName, throwOnMissingValue: false);
            }
        }
    }
}
