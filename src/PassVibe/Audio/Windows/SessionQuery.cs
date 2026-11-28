using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace PassVibe.Audio.Windows;

[SupportedOSPlatform("windows")]
internal sealed class SessionQuery : IDisposable
{
    private readonly ICoreDeviceEnumerator devices = (ICoreDeviceEnumerator)Activator.CreateInstance(
        Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), throwOnError: true)!)!;
    private readonly CommunicationNotifications observer = new();
    private readonly Dictionary<string, ICoreSessionManager> communicationManagers = new(StringComparer.Ordinal);

    /// <summary>Windows 通知过且尚未关闭的通讯会话实例。</summary>
    public string[] CommunicationSessions => observer.Active;

    /// <summary>直接激活端点的 IAudioSessionManager2 并逐个交出当前会话，避免旧包装层返回空集合。</summary>
    /// <param name="deviceId">目标播放或输入设备的 Windows ID。</param>
    /// <returns>由调用方逐个处置的 Core Audio 会话。</returns>
    public IEnumerable<SessionControlInfo> Read(string deviceId)
    {
        var manager = OpenManager(deviceId);
        try
        {
            Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out var sessions));
            try
            {
                Marshal.ThrowExceptionForHR(sessions.GetCount(out var count));
                for (var i = 0; i < count; i++)
                {
                    if (sessions.GetSession(i, out var control) >= 0 && control is not null)
                    {
                        var version2 = control as IAudioSessionControl2;
                        uint pid = 0;
                        var ownership = version2?.GetProcessId(out pid) ?? -1;
                        // AUDCLNT_S_NO_SINGLE_PROCESS 也会报告一个 PID，但该会话可以包含其他应用声音。
                        yield return new SessionControlInfo(new AudioSessionControl(control), ownership >= 0 ? pid : 0,
                            ownership == 0 && pid != 0);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(sessions);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(manager);
        }
    }

    /// <summary>订阅默认通讯输入和输出上的 Windows 会话开始与结束事件。</summary>
    /// <param name="endpointIds">当前可用的默认通讯端点 ID。</param>
    public void WatchCommunications(IEnumerable<string> endpointIds)
    {
        var requested = endpointIds.ToHashSet(StringComparer.Ordinal);
        var removed = communicationManagers.Keys.Where(id => !requested.Contains(id)).ToArray();
        if (removed.Length != 0)
        {
            foreach (var id in removed)
            {
                var manager = communicationManagers[id];
                manager.UnregisterDuckNotification(observer);
                Marshal.ReleaseComObject(manager);
                communicationManagers.Remove(id);
            }

            observer.Clear();
        }

        foreach (var id in requested.Where(id => !communicationManagers.ContainsKey(id)))
        {
            ICoreSessionManager? manager = null;
            try
            {
                manager = OpenManager(id);
                if (manager.RegisterDuckNotification(null, observer) >= 0)
                {
                    communicationManagers.Add(id, manager);
                    manager = null;
                }
            }
            catch (Exception ex) when (ex is COMException or UnauthorizedAccessException)
            {
                // 此途径缺失时仍可使用配对的播放和录音状态，不修改系统通讯策略。
            }
            finally
            {
                if (manager is not null)
                {
                    Marshal.ReleaseComObject(manager);
                }
            }
        }
    }

    /// <summary>激活当前设备的会话管理器。该接口不启动录音或播放。</summary>
    /// <param name="deviceId">Windows 音频端点。</param>
    /// <returns>由调用方持有和释放的会话管理器。</returns>
    private ICoreSessionManager OpenManager(string deviceId)
    {
        Marshal.ThrowExceptionForHR(devices.GetDevice(deviceId, out var device));
        try
        {
            var iid = typeof(ICoreSessionManager).GUID;
            Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, 0, out var active));
            return (ICoreSessionManager)active;
        }
        finally
        {
            Marshal.ReleaseComObject(device);
        }
    }

    /// <summary>注销通讯通知并释放后台原生枚举器。</summary>
    public void Dispose()
    {
        WatchCommunications([]);
        Marshal.ReleaseComObject(devices);
    }
}
