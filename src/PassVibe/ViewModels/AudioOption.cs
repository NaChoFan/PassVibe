using System.ComponentModel;
using PassVibe.Audio.Models;

namespace PassVibe.ViewModels;

internal sealed class AudioOption : INotifyPropertyChanged
{
    /// <summary>构造用于 WPF 下拉框的稳定条目，设备名称更新时保留条目身份。</summary>
    /// <param name="choice">条目的初始音频标识和显示状态。</param>
    public AudioOption(AudioChoice choice) => Choice = choice;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>用于设置保存和参数校验的当前选项值。</summary>
    public AudioChoice Choice { get; private set; }

    /// <summary>跨枚举快照稳定的选项标识。</summary>
    public string Key => Choice.Key;

    /// <summary>界面中显示的音频端点、应用或等待状态。</summary>
    public string Label => Choice.Label;

    /// <summary>应用同一选项的新元数据，仅在显示名称变化时刷新绑定文本。</summary>
    /// <param name="choice">标识与当前条目相同的最新值。</param>
    public void Update(AudioChoice choice)
    {
        var oldLabel = Label;
        Choice = choice;
        if (oldLabel != Label)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
        }
    }
}
