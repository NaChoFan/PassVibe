namespace PassVibe.Updates;

/// <summary>经正式版标签和平台筛选后的发布信息，缺少可信摘要时仅允许查看发布页。</summary>
/// <param name="Version">三段式版本号。</param>
/// <param name="Notes">以纯文本显示的更新说明。</param>
/// <param name="Size">匹配的 Windows 更新文件字节数，无法自动安装时为零。</param>
/// <param name="Sha256">GitHub 给出的十六进制摘要，缺失时为空。</param>
/// <param name="IsSetup">安装版只允许使用安装向导，便携版保留原有 ZIP 渠道。</param>
internal sealed record AppRelease(Version Version, string Notes, long Size = 0, string? Sha256 = null, bool IsSetup = false)
{
    internal const string Repository = "https://github.com/NaChoFan/PassVibe";

    /// <summary>仅使用固定仓库和规范化的版本号生成发布页地址。</summary>
    public string Page => $"{Repository}/releases/tag/v{Version}";

    /// <summary>查询、下载和安装前检查共用的准确资产名，禁止按扩展名猜测程序用途。</summary>
    internal string FileName => $"PassVibe-{Version}-win-x64" + (IsSetup ? "-setup.exe" : ".zip");

    /// <summary>只拼接固定仓库的版本化资产地址，忽略远端提供的任意链接。</summary>
    public string Package => $"{Repository}/releases/download/v{Version}/{FileName}";
}
