using System.Runtime.InteropServices;

namespace PassVibe.Audio.MacOs;

/// <summary>对应 macOS CoreAudio 的 AudioStreamBasicDescription，用于配置 AudioQueue 采样格式。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct AudioStreamBasicDescription
{
    /// <summary>音频流采样率，单位 Hz。</summary>
    public double SampleRate;

    /// <summary>编码格式 FourCC，线性 PCM 为 'lpcm'。</summary>
    public uint FormatId;

    /// <summary>线性 PCM 标志位，例如有符号整数与紧凑打包。</summary>
    public uint FormatFlags;

    /// <summary>每个音频包占用的字节数。</summary>
    public uint BytesPerPacket;

    /// <summary>每个音频包包含的采样帧数。</summary>
    public uint FramesPerPacket;

    /// <summary>每一帧占用的字节数。</summary>
    public uint BytesPerFrame;

    /// <summary>每帧包含的声道数。</summary>
    public uint ChannelsPerFrame;

    /// <summary>每个采样通道的位宽。</summary>
    public uint BitsPerChannel;

    /// <summary>结构体对齐保留字段，固定为 0。</summary>
    public uint Reserved;
}
