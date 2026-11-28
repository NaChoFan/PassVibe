using System.Runtime.InteropServices;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface ICoreSessionEnumerator
{
    /// <summary>读取当前枚举快照中的会话数量。</summary>
    /// <param name="count">结果数量。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetCount(out int count);

    /// <summary>读取单个音频会话的控制对象，可用于状态、会话身份和音量。</summary>
    /// <param name="index">基于零的序号。</param>
    /// <param name="control">会话控制对象。</param>
    /// <returns>Windows HRESULT。</returns>
    [PreserveSig]
    int GetSession(int index, out IAudioSessionControl control);
}
