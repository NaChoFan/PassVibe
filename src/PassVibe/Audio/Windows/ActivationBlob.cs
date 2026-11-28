using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

// 目标仅为 Windows x64。PROPVARIANT 的 VT_BLOB 数据在偏移 8，数据指针在偏移 16。
[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct ActivationBlob
{
    [FieldOffset(0)] public ushort Type;
    [FieldOffset(8)] public uint Size;
    [FieldOffset(16)] public nint Data;
}
