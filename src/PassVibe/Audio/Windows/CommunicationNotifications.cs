using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace PassVibe.Audio.Windows;

[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
internal sealed class CommunicationNotifications : IAudioDuckNotification, IAgileObject
{
    private readonly ConcurrentDictionary<string, byte> active = new(StringComparer.Ordinal);

    /// <summary>提供音频线程可独立枚举的当前通讯会话标识。</summary>
    public string[] Active => active.Keys.ToArray();

    /// <summary>保留 Windows 发出的会话身份，不在 COM 回调线程查询音频或触发写入。</summary>
    /// <param name="sessionId">通讯会话的实际实例标识。</param>
    /// <param name="count">系统报告的活动通讯会话数量。</param>
    /// <returns>始终返回成功。</returns>
    public int OnVolumeDuckNotification(string sessionId, uint count)
    {
        if (count != 0 && !string.IsNullOrEmpty(sessionId))
        {
            active.TryAdd(sessionId, 0);
        }

        return 0;
    }

    /// <summary>删除已经结束的通讯会话证据。</summary>
    /// <param name="sessionId">系统通知已结束的通讯实例。</param>
    /// <returns>始终返回成功。</returns>
    public int OnVolumeUnduckNotification(string sessionId)
    {
        if (!string.IsNullOrEmpty(sessionId))
        {
            active.TryRemove(sessionId, out _);
        }

        return 0;
    }

    /// <summary>通讯端点切换后丢弃旧订阅对应的活动证据。</summary>
    public void Clear() => active.Clear();
}
