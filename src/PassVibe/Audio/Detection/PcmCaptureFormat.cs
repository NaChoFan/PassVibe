using System.Buffers.Binary;
using System.Runtime.InteropServices;
using NAudio.Wave;

namespace PassVibe.Audio.Detection;

internal sealed class PcmCaptureFormat
{
    private readonly bool floatSamples;
    private readonly int bytesPerSample;
    private byte[] bytes = [];

    /// <summary>核对 Windows 当前的共享采样格式，只解码录音缓冲，不改变设备格式。</summary>
    /// <param name="format">音频客户端现行的共享混音格式。</param>
    /// <exception cref="NotSupportedException">设备报告了工具无法安全解释的样本格式。</exception>
    public PcmCaptureFormat(WaveFormat format)
    {
        var encoding = format.Encoding;
        if (format is WaveFormatExtensible extended)
        {
            var subtype = extended.SubFormat;
            encoding = subtype == new Guid("00000003-0000-0010-8000-00AA00389B71") ? WaveFormatEncoding.IeeeFloat
                : subtype == new Guid("00000001-0000-0010-8000-00AA00389B71") ? WaveFormatEncoding.Pcm
                : WaveFormatEncoding.Unknown;
        }

        floatSamples = encoding == WaveFormatEncoding.IeeeFloat;
        bytesPerSample = format.BitsPerSample / 8;
        if (format.BlockAlign != bytesPerSample * format.Channels ||
            (floatSamples ? bytesPerSample != 4 : encoding != WaveFormatEncoding.Pcm || bytesPerSample is < 1 or > 4))
        {
            throw new NotSupportedException("当前设备使用了不支持的共享录音格式。");
        }
    }

    /// <summary>将仅供本地语音判定的 PCM 缓冲转换为检测流程可用的 16 位临时采样。</summary>
    /// <param name="source">WASAPI 当前录音包的指针。</param>
    /// <param name="destination">可复用的目标采样缓冲。</param>
    /// <param name="count">本包实际包含的采样数，含全部声道。</param>
    public void Read(nint source, short[] destination, int count)
    {
        if (!floatSamples && bytesPerSample == 2)
        {
            Marshal.Copy(source, destination, 0, count);
            return;
        }

        var length = checked(count * bytesPerSample);
        if (bytes.Length < length)
        {
            bytes = new byte[length];
        }

        Marshal.Copy(source, bytes, 0, length);
        for (var i = 0; i < count; i++)
        {
            var offset = i * bytesPerSample;
            if (floatSamples)
            {
                var value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset, 4)));
                destination[i] = float.IsFinite(value) ? (short)Math.Round(Math.Clamp(value, -1f, 1f) * 32767) : (short)0;
            }
            else
            {
                destination[i] = bytesPerSample == 1 ? (short)((bytes[offset] - 128) << 8) :
                    BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset + bytesPerSample - 2, 2));
            }
        }
    }
}
