using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct ProcessEntry
{
    public uint Size;
    public uint Usage;
    public uint ProcessId;
    public nint DefaultHeap;
    public uint ModuleId;
    public uint Threads;
    public uint ParentId;
    public int Priority;
    public uint Flags;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
    public string ExecutableName;
}
