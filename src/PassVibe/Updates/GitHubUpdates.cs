using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace PassVibe.Updates;

/// <summary>仅访问公开的 PassVibe 正式发布，不收集本地音频或设备信息。</summary>
internal sealed class GitHubUpdates
{
    private const string Latest = "https://api.github.com/repos/NaChoFan/PassVibe/releases/latest";
    private static readonly HttpClient Shared = new() { MaxResponseContentBufferSize = 1024 * 1024 };
    private readonly HttpClient http;
    private readonly bool installed;

    /// <summary>共用连接池，测试时可注入离线响应。</summary>
    /// <param name="http">调用方管理的 HTTP 客户端，默认使用进程共享实例。</param>
    /// <param name="installed">离线测试可指定安装方式；实际运行时根据所在目录和安装标记判断。</param>
    internal GitHubUpdates(HttpClient? http = null, bool? installed = null)
    {
        this.http = http ?? Shared;
        this.installed = installed ?? WindowsInstaller.IsInstalled;
    }

    /// <summary>取应用自身程序集的前三段版本号，避免把生成修订号用于正式版比较。</summary>
    internal static Version Current { get; } = Version.Parse(typeof(GitHubUpdates).Assembly.GetName().Version!.ToString(3));

    /// <summary>异步查询最新正式版，只接受规范的 v主.次.修订 标签。</summary>
    /// <param name="token">退出或取消检查时中止请求。</param>
    /// <returns>比当前版本更高的正式版，已是最新或预发布时返回空。</returns>
    /// <exception cref="InvalidDataException">正式版标签不符合发布约定。</exception>
    internal async Task<AppRelease?> CheckAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var request = new HttpRequestMessage(HttpMethod.Get, Latest);
        request.Headers.UserAgent.ParseAdd("PassVibe");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        // 网络刚恢复时也要重新验证正式版，避免中间缓存直接重放之前的响应。
        request.Headers.CacheControl = new() { NoCache = true };
        using var response = await http.SendAsync(request, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false));
        var root = json.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
            return null;

        var tag = root.GetProperty("tag_name").GetString();
        if (tag is not ['v', ..] || !Version.TryParse(tag.AsSpan(1), out var version)
            || version.Build < 0 || version.Revision >= 0 || tag != $"v{version}")
            throw new InvalidDataException("无法识别正式版标签。");
        if (version <= Current)
            return null;

        var notes = root.TryGetProperty("body", out var body) ? body.GetString()?.Trim() ?? "" : "";
        var release = new AppRelease(version, notes.Length > 500 ? notes[..500] + "…" : notes, IsSetup: installed);
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != release.FileName
                || asset.GetProperty("state").GetString() != "uploaded"
                || !asset.TryGetProperty("digest", out var digest)
                || digest.GetString() is not { Length: 71 } hash
                || !hash.StartsWith("sha256:", StringComparison.Ordinal) || !hash[7..].All(Uri.IsHexDigit))
                continue;

            var size = asset.GetProperty("size").GetInt64();
            if (size is > 0 and <= 512 * 1024 * 1024)
                return release with { Size = size, Sha256 = hash[7..] };
        }
        return release;
    }

    /// <summary>分块下载到临时文件并同步校验摘要，限制磁盘占用和内存峰值。</summary>
    /// <param name="release">带有 GitHub 摘要的目标版本。</param>
    /// <param name="destination">空的可写临时流，调用方负责清理。</param>
    /// <param name="progress">仅在整数百分比变化时报告进度。</param>
    /// <param name="token">关闭应用时中止下载。</param>
    /// <returns>全部字节写入且摘要符合后完成。</returns>
    /// <exception cref="InvalidDataException">缺失校验信息、大小异常或摘要不匹配。</exception>
    internal async Task DownloadAsync(AppRelease release, Stream destination, IProgress<int> progress, CancellationToken token)
    {
        if (release.IsSetup != installed || release.Sha256 is null || release.Size <= 0)
            throw new InvalidDataException("缺少更新包校验信息。");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        using var response = await http.GetAsync(release.Package, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        long total = 0;
        int last = -1;
        int count;
        while ((count = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
        {
            total += count;
            if (total > release.Size)
                throw new InvalidDataException("更新包过大。");
            hash.AppendData(buffer, 0, count);
            await destination.WriteAsync(buffer.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
            var percent = (int)(total * 100 / release.Size);
            if (percent != last)
                progress.Report(last = percent);
        }
        if (total != release.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新包校验失败。");
    }
}
