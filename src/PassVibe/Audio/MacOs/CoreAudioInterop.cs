using System.Runtime.InteropServices;
using System.Text;

namespace PassVibe.Audio.MacOs;

/// <summary>封装 macOS CoreAudio、AudioToolbox 与 CoreFoundation 的原生 P/Invoke 声明与常量。</summary>
internal static class CoreAudioInterop
{
    private const string CoreAudioLib = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string AudioToolboxLib = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    private const string CoreFoundationLib = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <summary>系统根音频对象标识。</summary>
    public const uint SystemObjectId = 1;

    /// <summary>全局属性作用域 'glob'。</summary>
    public const uint ScopeGlobal = 0x676C6F62;

    /// <summary>输入属性作用域 'inpt'。</summary>
    public const uint ScopeInput = 0x696E7074;

    /// <summary>主元素索引。</summary>
    public const uint ElementMain = 0;

    /// <summary>硬件设备数组属性 'dev#'。</summary>
    public const uint PropertyDevices = 0x64657623;

    /// <summary>系统默认输入设备属性 'dIn '。</summary>
    public const uint PropertyDefaultInputDevice = 0x64496E20;

    /// <summary>对象本地化名称属性 'lnam'。</summary>
    public const uint PropertyObjectName = 0x6C6E616D;

    /// <summary>设备唯一标识属性 'uid '。</summary>
    public const uint PropertyDeviceUid = 0x75696420;

    /// <summary>设备传输类型属性 'tran'。</summary>
    public const uint PropertyTransportType = 0x7472616E;

    /// <summary>流配置列表属性 'slay'，用于统计输入声道数。</summary>
    public const uint PropertyStreamConfiguration = 0x736C6179;

    /// <summary>设备是否正在被任意进程占用 'gone'。</summary>
    public const uint PropertyDeviceIsRunningSomewhere = 0x676F6E65;

    /// <summary>AudioQueue 绑定特定输入设备 UID 的属性 'aqcd'。</summary>
    public const uint AudioQueuePropertyCurrentDevice = 0x61716364;

    /// <summary>线性 PCM 编码格式标识 'lpcm'。</summary>
    public const uint FormatLinearPcm = 0x6C70636D;

    /// <summary>线性 PCM 有符号整数标志。</summary>
    public const uint LinearPcmFlagIsSignedInteger = 1u << 2;

    /// <summary>线性 PCM 紧凑打包标志。</summary>
    public const uint LinearPcmFlagIsPacked = 1u << 3;

    /// <summary>CoreFoundation UTF-8 编码标识。</summary>
    public const uint CfStringEncodingUtf8 = 0x08000100;

    /// <summary>内置硬件传输类型 'bltn'。</summary>
    public const uint TransportBuiltIn = 0x626C746E;

    /// <summary>有线 USB 传输类型 'usb '。</summary>
    public const uint TransportUsb = 0x75736220;

    /// <summary>雷电接口传输类型 'thun'。</summary>
    public const uint TransportThunderbolt = 0x7468756E;

    /// <summary>PCIe 接口传输类型 'pci '。</summary>
    public const uint TransportPci = 0x70636920;

    /// <summary>传统蓝牙传输类型 'blue'。</summary>
    public const uint TransportBluetooth = 0x626C7565;

    /// <summary>低功耗蓝牙传输类型 'blea'。</summary>
    public const uint TransportBluetoothLe = 0x626C6561;

    /// <summary>虚拟音频设备传输类型 'virt'。</summary>
    public const uint TransportVirtual = 0x76697274;

    /// <summary>聚合音频设备传输类型 'grup'。</summary>
    public const uint TransportAggregate = 0x67727570;

    /// <summary>AirPlay 无线传输类型 'airp'。</summary>
    public const uint TransportAirPlay = 0x61697270;

    /// <summary>AudioQueue 输入缓冲区就绪回调委托。</summary>
    /// <param name="userData">创建队列时传入的上下文指针。</param>
    /// <param name="queue">触发回调的 AudioQueue 句柄。</param>
    /// <param name="buffer">包含新采样数据的缓冲区指针。</param>
    /// <param name="startTime">缓冲区首采样时间戳指针。</param>
    /// <param name="packetCount">压缩包数量，线性 PCM 为 0。</param>
    /// <param name="packetDescriptions">压缩包描述指针。</param>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void AudioQueueInputCallback(
        nint userData,
        nint queue,
        nint buffer,
        nint startTime,
        uint packetCount,
        nint packetDescriptions);

    /// <summary>查询 CoreAudio 对象属性所需的数据字节大小。</summary>
    /// <param name="objectId">目标对象 ID。</param>
    /// <param name="address">属性地址。</param>
    /// <param name="qualifierDataSize">限定符字节数，通常为 0。</param>
    /// <param name="qualifierData">限定符指针，通常为空。</param>
    /// <param name="dataSize">返回属性所需的字节数。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(CoreAudioLib)]
    public static extern int AudioObjectGetPropertyDataSize(
        uint objectId,
        ref CoreAudioPropertyAddress address,
        uint qualifierDataSize,
        nint qualifierData,
        out uint dataSize);

    /// <summary>读取 CoreAudio 对象属性值到非托管内存。</summary>
    /// <param name="objectId">目标对象 ID。</param>
    /// <param name="address">属性地址。</param>
    /// <param name="qualifierDataSize">限定符字节数，通常为 0。</param>
    /// <param name="qualifierData">限定符指针。</param>
    /// <param name="dataSize">输入缓冲区容量，输出实际写入字节数。</param>
    /// <param name="data">接收结果的内存指针。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(CoreAudioLib)]
    public static extern int AudioObjectGetPropertyData(
        uint objectId,
        ref CoreAudioPropertyAddress address,
        uint qualifierDataSize,
        nint qualifierData,
        ref uint dataSize,
        nint data);

    /// <summary>创建新的 AudioQueue 音频输入捕获队列。</summary>
    /// <param name="format">期望采集的线性 PCM 音频格式。</param>
    /// <param name="callback">缓冲区回调委托。</param>
    /// <param name="userData">自定义上下文指针。</param>
    /// <param name="callbackRunLoop">回调运行循环，传 0 使用内部线程。</param>
    /// <param name="runLoopMode">运行循环模式，传 0 使用默认模式。</param>
    /// <param name="flags">保留标志位，固定为 0。</param>
    /// <param name="queue">输出创建的队列句柄。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueNewInput(
        ref AudioStreamBasicDescription format,
        AudioQueueInputCallback callback,
        nint userData,
        nint callbackRunLoop,
        nint runLoopMode,
        uint flags,
        out nint queue);

    /// <summary>为 AudioQueue 设置属性，例如指定捕获硬件 UID。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="propertyId">属性 FourCC 标识。</param>
    /// <param name="data">属性值指针。</param>
    /// <param name="dataSize">属性值字节数。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueSetProperty(nint queue, uint propertyId, nint data, uint dataSize);

    /// <summary>向 AudioQueue 申请指定大小的原生音频缓冲区。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="bufferByteSize">缓冲区字节容量。</param>
    /// <param name="buffer">输出分配的缓冲区指针。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueAllocateBuffer(nint queue, uint bufferByteSize, out nint buffer);

    /// <summary>将空缓冲区重新投入 AudioQueue 录音队列。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="buffer">缓冲区指针。</param>
    /// <param name="packetCount">压缩包描述数量，线性 PCM 为 0。</param>
    /// <param name="packetDescriptions">压缩包描述指针，线性 PCM 为 0。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueEnqueueBuffer(nint queue, nint buffer, uint packetCount, nint packetDescriptions);

    /// <summary>启动 AudioQueue 开始采集音频。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="startTime">开始时间指针，传 0 表示立即启动。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueStart(nint queue, nint startTime);

    /// <summary>停止 AudioQueue 音频采集。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="immediate">是否立即停止而不等待剩余缓冲区。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueStop(nint queue, [MarshalAs(UnmanagedType.I1)] bool immediate);

    /// <summary>销毁 AudioQueue 并释放其所有缓冲区。</summary>
    /// <param name="queue">AudioQueue 句柄。</param>
    /// <param name="immediate">是否立即销毁。</param>
    /// <returns>OSStatus 错误码，0 表示成功。</returns>
    [DllImport(AudioToolboxLib)]
    public static extern int AudioQueueDispose(nint queue, [MarshalAs(UnmanagedType.I1)] bool immediate);

    /// <summary>根据 UTF-8 字符串创建 CoreFoundation CFString 对象。</summary>
    /// <param name="allocator">默认分配器传 0。</param>
    /// <param name="utf8Bytes">以空字符结尾的 UTF-8 字节数组。</param>
    /// <param name="encoding">字符编码标识。</param>
    /// <returns>新创建的 CFString 指针，使用后必须调用 <see cref="CFRelease"/>。</returns>
    [DllImport(CoreFoundationLib)]
    public static extern nint CFStringCreateWithCString(nint allocator, byte[] utf8Bytes, uint encoding);

    /// <summary>读取 CFString 的字符长度。</summary>
    /// <param name="cfString">CFString 指针。</param>
    /// <returns>UTF-16 字符数。</returns>
    [DllImport(CoreFoundationLib)]
    public static extern nint CFStringGetLength(nint cfString);

    /// <summary>计算将 CFString 转为目标编码所需的最大缓冲区字节数。</summary>
    /// <param name="length">字符串字符数。</param>
    /// <param name="encoding">目标编码标识。</param>
    /// <returns>所需最大字节数。</returns>
    [DllImport(CoreFoundationLib)]
    public static extern nint CFStringGetMaximumSizeForEncoding(nint length, uint encoding);

    /// <summary>将 CFString 内容复制为 C 风格字符串。</summary>
    /// <param name="cfString">源 CFString 指针。</param>
    /// <param name="buffer">目标字节缓冲区。</param>
    /// <param name="bufferSize">缓冲区容量。</param>
    /// <param name="encoding">输出编码标识。</param>
    /// <returns>转换成功返回真。</returns>
    [DllImport(CoreFoundationLib)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static extern bool CFStringGetCString(nint cfString, byte[] buffer, nint bufferSize, uint encoding);

    /// <summary>释放 CoreFoundation 对象引用计数。</summary>
    /// <param name="cfObject">待释放的对象指针。</param>
    [DllImport(CoreFoundationLib)]
    public static extern void CFRelease(nint cfObject);

    /// <summary>安全读取 CoreAudio 返回的 CFString 属性并在读取后释放原生引用。</summary>
    /// <param name="cfString">CoreAudio 返回的 CFString 指针。</param>
    /// <returns>解码后的托管字符串，无效指针时返回空串。</returns>
    public static string ReadAndReleaseCfString(nint cfString)
    {
        if (cfString == 0)
        {
            return "";
        }

        try
        {
            var length = CFStringGetLength(cfString);
            if (length <= 0)
            {
                return "";
            }

            var maxBytes = checked((int)CFStringGetMaximumSizeForEncoding(length, CfStringEncodingUtf8) + 1);
            var buffer = new byte[Math.Max(maxBytes, 64)];
            if (!CFStringGetCString(cfString, buffer, buffer.Length, CfStringEncodingUtf8))
            {
                return "";
            }

            var zero = Array.IndexOf(buffer, (byte)0);
            return Encoding.UTF8.GetString(buffer, 0, zero >= 0 ? zero : buffer.Length);
        }
        finally
        {
            CFRelease(cfString);
        }
    }
}
