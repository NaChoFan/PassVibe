using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using PassVibe.Audio.Detection;

namespace PassVibe.Audio.Windows;

internal sealed class ProcessTree
{
    private readonly Dictionary<uint, ProcessEntry> processes;

    /// <summary>将一次 Windows 进程枚举结果保存为只读关系供本轮捕获规划使用。</summary>
    /// <param name="processes">进程 ID 至 Windows 快照记录的映射。</param>
    internal ProcessTree(Dictionary<uint, ProcessEntry> processes) => this.processes = processes;

    /// <summary>标记 Windows 进程枚举是否成功。</summary>
    public bool Available => processes.Count != 0;

    /// <summary>返回内核进程快照中的映像名称，避免把窗口名或会话标签当作播放器身份。</summary>
    /// <param name="pid">Windows 报告的音频会话进程 ID。</param>
    /// <returns>可执行文件名，进程已离开时为空。</returns>
    public string? Executable(uint pid) => processes.TryGetValue(pid, out var process) ? process.ExecutableName : null;

    /// <summary>读取 Windows 进程快照，失败时让调用方使用单会话电平模式。</summary>
    /// <returns>本轮进程关系。</returns>
    public static ProcessTree Read()
    {
        var processes = new Dictionary<uint, ProcessEntry>();
        using var handle = CreateToolhelp32Snapshot(2, 0);
        var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
        if (!handle.IsInvalid && Process32First(handle, ref entry))
        {
            do
            {
                processes[entry.ProcessId] = entry;
            }
            while (Process32Next(handle, ref entry));
        }

        return new ProcessTree(processes);
    }

    /// <summary>判断进程是否位于指定根进程的包含树中。</summary>
    /// <param name="root">准备进行 Windows 进程回录的根。</param>
    /// <param name="pid">待判定的播放进程。</param>
    /// <returns>根进程本身或已知子孙进程返回真。</returns>
    public bool Includes(uint root, uint pid)
    {
        // 限定父链深度，避免系统 PID 重用时的异常环。
        for (var depth = 0; pid != 0 && depth < 64; depth++)
        {
            if (root == pid)
            {
                return true;
            }

            if (!processes.TryGetValue(pid, out var entry))
            {
                return false;
            }

            pid = entry.ParentId;
        }

        return false;
    }

    /// <summary>向上识别音频进程的桌面应用所有者，遇到普通浏览器则保留为手动来源。</summary>
    /// <param name="pid">Windows 为播放或录音会话报告的进程 ID。</param>
    /// <returns>已识别的应用及其进程范围，否则为空。</returns>
    public AppOwner? FindOwner(uint pid)
    {
        AppOwner? owner = null;
        for (var depth = 0; depth < 32 && processes.TryGetValue(pid, out var entry); depth++)
        {
            var name = entry.ExecutableName;
            if (name.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase)
                || name.Equals("msedge.exe", StringComparison.OrdinalIgnoreCase)
                || name.Equals("firefox.exe", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (KnownAudioApp.FromExecutable(name) is KnownAudioApp app)
            {
                if (owner is not null && owner.App != app)
                {
                    break;
                }

                owner = new AppOwner(app, pid);
            }

            if (entry.ParentId == pid)
            {
                break;
            }

            pid = entry.ParentId;
        }

        return owner;
    }

    /// <summary>请求 Windows 的进程快照，由 SafeHandle 释放。</summary>
    /// <param name="flags">快照包含的条目类型。</param>
    /// <param name="processId">系统级进程枚举时传入零。</param>
    /// <returns>快照句柄，失败时为无效值。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);

    /// <summary>读取快照中的第一条进程记录。</summary>
    /// <param name="handle">进程快照句柄。</param>
    /// <param name="entry">已填写结构大小的结果缓冲区。</param>
    /// <returns>成功读到记录时返回真。</returns>
    [DllImport("kernel32.dll", EntryPoint = "Process32FirstW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32First(SafeFileHandle handle, ref ProcessEntry entry);

    /// <summary>读取快照中的下一条进程记录。</summary>
    /// <param name="handle">进程快照句柄。</param>
    /// <param name="entry">可复用的结果缓冲区。</param>
    /// <returns>成功读到记录时返回真。</returns>
    [DllImport("kernel32.dll", EntryPoint = "Process32NextW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Process32Next(SafeFileHandle handle, ref ProcessEntry entry);
}
