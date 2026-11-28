using System.Runtime.InteropServices;

namespace PassVibe.Audio.MacOs;

/// <summary>对应 macOS AudioToolbox 的 AudioQueueBuffer 头部布局，供非托管回调读取 PCM 数据。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct AudioQueueBufferNative
{
    /// <summary>缓冲区总容量，单位字节。</summary>
    public uint AudioDataBytesCapacity;

    /// <summary>指向原生 PCM 采样数据的内存指针。</summary>
    public nint AudioData;

    /// <summary>本次回调实际写入的有效字节数。</summary>
    public uint AudioDataByteSize;

    /// <summary>调用方自定义上下文指针。</summary>
    public nint UserData;

    /// <summary>压缩音频包描述容量，线性 PCM 下为 0。</summary>
    public uint PacketDescriptionCapacity;

    /// <summary>压缩音频包描述数组指针。</summary>
    public nint PacketDescriptions;

    /// <summary>实际包描述数量。</summary>
    public uint PacketDescriptionCount;
}
