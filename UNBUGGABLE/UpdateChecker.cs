using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Avalonia.Data;

namespace UNBUGGABLE;

public class GithubReleaseInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";
    
    [JsonPropertyName("tag_name")]
    public string TagName { get; set; } = "";
    
    [JsonPropertyName("html_url")]
    public string HtmlUrl { get; set; } = "";
    
    [JsonPropertyName("prerelease")]
    public bool IsPrerelease { get; set; }
    
    [JsonPropertyName("published_at")]
    public DateTime PublishDate { get; set; }

    public Version Version { get; init; }

    public string GetFormattedString()
    {
        return $"""
               name: {Name}
               tag name: {TagName}
               html url: {HtmlUrl}
               is prerelease: {IsPrerelease}
               publish data: {PublishDate}
               """;
    }
}

public class UpdateChecker
{
    private const string ReleasesUrl =
        "https://api.github.com/repos/JustASideQuestNPC/UNBUGGABLE/releases";
    
    public EventHandler<GithubReleaseInfo>? GotNewRelease;
    
    private readonly HttpClient _httpClient;

    private static Version? ParseVersion(string versionString)
    {
        versionString = versionString.TrimStart('v', 'V');
        
        // i have a habit of ending alpha releases with "-alpha"
        var lastNumber = versionString.LastIndexOfAny(
            ['0', '1', '2', '3', '4', '5', '6', '7', '8', '9']);
        if (lastNumber != -1 && lastNumber < versionString.Length - 1)
        {
            versionString = versionString[..(lastNumber + 1)];
        }
        
        return Version.TryParse(versionString, out var version) ? version : null;
    }
    
    public UpdateChecker()
    {
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("UNBUGGABLE Update Checker");
    }

    public async Task CheckForUpdateAsync(Version currentVersion, string maxIgnoredTag,
        bool includePrereleases)
    {
        var response = await _httpClient.GetAsync(ReleasesUrl);
        if (!response.IsSuccessStatusCode)
        {
            return;
        }

        var json = await response.Content.ReadAsStringAsync();
        // "best practice" is probably to create the serializer option and put it in a field, but
        // this method runs exactly once so it doesn't matter
        var releases = JsonSerializer.Deserialize<GithubReleaseInfo[]>(
            json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        var latestRelease = releases?.Where(r => !r.IsPrerelease || includePrereleases)
                                    .Select(r => new
                                    {
                                        Release = r,
                                        Version = ParseVersion(r.TagName)
                                    })
                                    .Where(r => r.Version != null)
                                    .OrderByDescending(r => r.Version)
                                    .FirstOrDefault();

        var maxIgnoredVersion = ParseVersion(maxIgnoredTag);
        if (latestRelease != null && latestRelease.Version > currentVersion &&
            (maxIgnoredVersion == null || latestRelease.Version > maxIgnoredVersion))
        {
            GotNewRelease?.Invoke(this, latestRelease.Release);
        }
    }
}