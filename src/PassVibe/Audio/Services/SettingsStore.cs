using System.Text.Json;
using PassVibe.Audio.Models;

namespace PassVibe.Audio.Services;

internal sealed class SettingsStore
{
    private readonly string file = Path.Combine(
        OperatingSystem.IsMacOS()
            ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PassVibe", "settings.json");

    /// <summary>读取本地用户的设备选择和参数。损坏文件或访问故障时使用默认参数。</summary>
    /// <returns>供界面编辑的配置以及可选的读取失败提示。</returns>
    public (DuckingSettings Settings, string? Warning) Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<DuckingSettings>(File.ReadAllText(file));
            return (settings?.Normalize() ?? Defaults(), null);
        }
        catch (FileNotFoundException)
        {
            return (Defaults(), null);
        }
        catch (DirectoryNotFoundException)
        {
            return (Defaults(), null);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return (Defaults(), "未能读取本地设置，已载入默认值。");
        }
    }

    /// <summary>首次启动使用安全的自动实体麦克风，等待背景音乐、通话或手动来源后开始检测。</summary>
    /// <returns>首次启动的默认配置。</returns>
    private static DuckingSettings Defaults() => new(Microphone: new("default", "自动选择实体麦克风"));

    /// <summary>先写入同目录临时文件，再替换设置文件。只保存参数与设备标识。</summary>
    /// <param name="settings">已通过校验的配置。</param>
    /// <exception cref="IOException">磁盘不可用或替换文件失败。</exception>
    /// <exception cref="UnauthorizedAccessException">当前用户没有设置目录写入权限。</exception>
    public void Save(DuckingSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temporary = file + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temporary, file, overwrite: true);
    }
}
