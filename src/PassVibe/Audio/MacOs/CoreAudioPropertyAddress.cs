using System.Runtime.InteropServices;

namespace PassVibe.Audio.MacOs;

/// <summary>对应 macOS CoreAudio 的 AudioObjectPropertyAddress 结构体，用于寻址设备与系统属性。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct CoreAudioPropertyAddress
{
    /// <summary>属性选择器 FourCC，例如设备列表、默认输入或传输类型。</summary>
    public uint Selector;

    /// <summary>属性作用域 FourCC，例如全局、输入或输出。</summary>
    public uint Scope;

    /// <summary>属性元素索引，通常为主元素 0。</summary>
    public uint Element;

    /// <summary>构造 CoreAudio 属性地址。</summary>
    /// <param name="selector">属性选择器 FourCC。</param>
    /// <param name="scope">属性作用域 FourCC。</param>
    /// <param name="element">属性元素索引，默认为主元素。</param>
    public CoreAudioPropertyAddress(uint selector, uint scope, uint element = 0)
    {
        Selector = selector;
        Scope = scope;
        Element = element;
    }
}
