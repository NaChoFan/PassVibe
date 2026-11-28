namespace PassVibe.Startup;

/// <summary>访问当前用户的登录启动项，使设置窗口能显示并修改实际注册状态。</summary>
internal interface ILoginStartup
{
    /// <summary>读取当前程序是否已注册，写入时立即创建或移除其登录启动项。</summary>
    bool IsRegistered { get; set; }
}
