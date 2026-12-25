using System.Net.Http;
using System.Text.Json;

namespace WinTrim.Infrastructure.Updates;

/// <summary>
/// #49 GitHub Releases üzerinden yeni sürüm kontrolü.
/// </summary>
public sealed class GitHubUpdateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

    public async Task<(bool HasUpdate, string LatestTag, string Url)> CheckAsync(string ownerRepo, string currentVersion = "v3.0.0")
    {
        try
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("WinTrimPro/3.0");
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{ownerRepo}/releases/latest");
            using var doc = JsonDocument.Parse(json);
            var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? currentVersion;
            var url = doc.RootElement.GetProperty("html_url").GetString() ?? $"https://github.com/{ownerRepo}/releases";
            return (!string.Equals(tag, currentVersion, StringComparison.OrdinalIgnoreCase), tag, url);
        }
        catch
        {
            return (false, currentVersion, $"https://github.com/{ownerRepo}/releases");
        }
    }
}
