using System.Collections.ObjectModel;
using PassVibe.Audio.Models;

namespace PassVibe.ViewModels;

internal sealed class AudioOptions : ObservableCollection<AudioOption>
{
    /// <summary>按键查找下拉框条目，包括自动及关闭选项。</summary>
    /// <param name="key">草稿中保留的选项标识。</param>
    /// <returns>列表对应的稳定条目，首次枚举前可能为空。</returns>
    public AudioOption? Find(string key) => this.FirstOrDefault(option => option.Key == key);

    /// <summary>原地刷新列表并保留当前选择和等待重连的会话，防止 WPF 清空显示。</summary>
    /// <param name="live">系统当前可用的实际选项。</param>
    /// <param name="selectedKey">需要保留的草稿选择。</param>
    /// <param name="saved">已应用配置中的显示信息。</param>
    /// <param name="emptyLabel">没有固定选项时的说明。</param>
    /// <returns>首次获得选择条目时返回真，提示视图模型更新 WPF 的选择绑定。</returns>
    public bool Synchronize(AudioChoice[] live, string selectedKey, AudioChoice? saved, string emptyLabel)
    {
        var previous = Find(selectedKey);
        var next = new List<AudioChoice> { new("", emptyLabel) };
        next.AddRange(live);
        if (selectedKey.Length != 0 && !next.Any(x => x.Key == selectedKey))
        {
            var missing = previous?.Choice ?? saved ?? new AudioChoice(selectedKey, "所选设备或会话");
            const string waiting = "等待出现 · ";
            var label = missing.Label.StartsWith(waiting, StringComparison.Ordinal) ? missing.Label : waiting + missing.Label;
            next.Add(missing with { Key = selectedKey, Label = label });
        }

        var keys = next.Select(x => x.Key).ToHashSet(StringComparer.Ordinal);
        foreach (var choice in next)
        {
            var option = Find(choice.Key);
            if (option is null)
            {
                Add(new AudioOption(choice));
            }
            else
            {
                option.Update(choice);
            }
        }

        for (var index = Count - 1; index >= 0; index--)
        {
            if (!keys.Contains(this[index].Key))
            {
                RemoveAt(index);
            }
        }

        return previous is null && Find(selectedKey) is not null;
    }
}
