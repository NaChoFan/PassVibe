using System.Runtime.InteropServices;

namespace PassVibe.Audio.MacOs;

/// <summary>对应 macOS CoreAudio 的 AudioBuffer 结构，用于读取设备输入流声道数。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct AudioBufferNative
{
    /// <summary>该音频缓冲区包含的声道数量。</summary>
    public uint NumberChannels;

    /// <summary>数据字节长度。</summary>
    public uint DataByteSize;

    /// <summary>原生数据指针。</summary>
    public nint Data;
}
