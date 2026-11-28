using System.Windows.Input;

namespace PassVibe.ViewModels;

internal sealed class RelayCommand : ICommand
{
    private readonly Action execute;

    /// <summary>将视图或视图模型中的同步操作连接到声明式按钮。</summary>
    /// <param name="execute">由 WPF 界面线程调用的操作。</param>
    public RelayCommand(Action execute) => this.execute = execute;

    /// <summary>所有操作始终可调用，参数有效性由业务命令负责说明。</summary>
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    /// <summary>允许调用命令；有效性检查会在调用时返回具体中文提示。</summary>
    /// <param name="parameter">未使用的 WPF 命令参数。</param>
    /// <returns>总为真。</returns>
    public bool CanExecute(object? parameter) => true;

    /// <summary>在界面线程执行预先绑定的操作。</summary>
    /// <param name="parameter">未使用的 WPF 命令参数。</param>
    public void Execute(object? parameter) => execute();
}
