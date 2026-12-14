namespace PassVibe.Updates;

/// <summary>经正式版标签和平台筛选后的发布信息，缺少可信摘要时仅允许查看发布页。</summary>
/// <param name="Version">三段式版本号。</param>
/// <param name="Notes">以纯文本显示的更新说明。</param>
/// <param name="Size">Windows 压缩包字节数，无法自动安装时为零。</param>
/// <param name="Sha256">GitHub 给出的十六进制摘要，缺失时为空。</param>
internal sealed record AppRelease(Version Version, string Notes, long Size = 0, string? Sha256 = null)
{
    internal const string Repository = "https://github.com/NaChoFan/PassVibe";

    /// <summary>仅使用固定仓库和规范化的版本号生成发布页地址。</summary>
    public string Page => $"{Repository}/releases/tag/v{Version}";

    /// <summary>按既有发布命名约定拼接地址，忽略远端提供的任意链接。</summary>
    public string Package => $"{Repository}/releases/download/v{Version}/PassVibe-{Version}-win-x64.zip";
}
