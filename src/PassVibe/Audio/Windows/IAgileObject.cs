using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

// Windows 音频服务可以在创建回调以外的线程完成异步激活。
[ComVisible(true), Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IAgileObject;
