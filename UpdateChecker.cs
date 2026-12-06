namespace SelectTrans;

internal sealed record UpdateInfo(Version LatestVersion, string LatestTag, string ReleaseUrl);

internal static class UpdateChecker
{
    internal const string RepositoryUrl = "https://github.com/suboy1219/SelectTrans";
    private const string LatestReleaseUrl = RepositoryUrl + "/releases/latest";
    private const string ReleaseTagUrl = RepositoryUrl + "/releases/tag/";

    public static Version CurrentVersion { get; } =
        typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);

    public static string CurrentVersionText => CurrentVersion.ToString(3);

    public static Task<UpdateInfo?> CheckAsync(CancellationToken ct)
        => CheckAsync(CurrentVersion, ct);

    internal static async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, LatestReleaseUrl);
        request.Headers.UserAgent.ParseAdd("SelectTrans/" + CurrentVersionText);
        request.Headers.Accept.ParseAdd("text/html");

        using HttpResponseMessage response = await Http.Client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"GitHub 返回 {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        if (!TryParseTag(response.RequestMessage?.RequestUri, out string tag, out Version latest))
        {
            return null;
        }

        return latest > current
            ? new UpdateInfo(latest, tag, ReleaseTagUrl + Uri.EscapeDataString(tag))
            : null;
    }

    private static bool TryParseTag(Uri? uri, out string tag, out Version version)
    {
        tag = "";
        version = new Version(0, 0);
        const string releaseMarker = "/releases/tag/";
        if (uri is null
            || !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string path = uri.AbsolutePath.TrimEnd('/');
        int markerIndex = path.IndexOf(releaseMarker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
        {
            return false;
        }

        tag = Uri.UnescapeDataString(path[(markerIndex + releaseMarker.Length)..]);
        return tag.Length > 0 && TryParseVersion(tag, out version);
    }

    private static bool TryParseVersion(string tag, out Version version)
    {
        version = new Version(0, 0);
        string text = tag.Trim();
        if (text.Length > 1 && (text[0] == 'v' || text[0] == 'V') && char.IsDigit(text[1]))
        {
            text = text[1..];
        }

        int suffix = text.IndexOfAny(['-', '+']);
        if (suffix >= 0)
        {
            text = text[..suffix];
        }

        if (!Version.TryParse(text, out Version? parsed) || parsed is null)
        {
            return false;
        }

        version = new Version(
            parsed.Major,
            parsed.Minor,
            Math.Max(parsed.Build, 0),
            Math.Max(parsed.Revision, 0));
        return true;
    }
}
