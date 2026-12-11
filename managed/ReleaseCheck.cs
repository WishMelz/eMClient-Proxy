using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class ReleaseCheck
{
    private const string Repository = "WishMelz/eMClient-Proxy";
    private const string ApiUrl = "https://api.github.com/repos/" + Repository + "/releases/latest";
    private static readonly HttpClient Client = CreateClient();

    internal string Tag { get; }
    internal Uri Page => new Uri("https://github.com/" + Repository + "/releases/tag/" + Tag);
    private ReleaseCheck(string tag) { Tag = tag; }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(8),
            MaxResponseContentBufferSize = 512 * 1024
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("eMClient-Proxy/" + BuildVersion.FileVersion);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    internal static async Task<ReleaseCheck> FindUpdate()
    {
        using (var response = await Client.GetAsync(ApiUrl).ConfigureAwait(false))
        {
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            string content = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            return Parse(content, new Version(BuildVersion.FileVersion));
        }
    }

    internal static ReleaseCheck Parse(string content, Version current)
    {
        var release = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(content);
        if (release == null || !release.TryGetValue("tag_name", out var tagValue) || !(tagValue is string tag) ||
            !Regex.IsMatch(tag, @"\Av(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\z") ||
            !Version.TryParse(tag.Substring(1), out var version))
            throw new InvalidDataException("GitHub returned an invalid release tag.");
        if ((release.TryGetValue("prerelease", out var pre) && true.Equals(pre)) ||
            (release.TryGetValue("draft", out var draft) && true.Equals(draft))) return null;
        var normalized = new Version(version.Major, version.Minor, version.Build, 0);
        return normalized > current ? new ReleaseCheck(tag) : null;
    }
}
