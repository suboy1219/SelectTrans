using System.Net;

namespace SelectTrans;

internal enum UpdateStatus
{
    UpdateAvailable,
    UpToDate,
    NoRelease
}

internal sealed record UpdateCheckResult(
    UpdateStatus Status,
    Version CurrentVersion,
    Version? LatestVersion,
    string? LatestTag,
    string? ReleaseUrl);

internal static class UpdateChecker
{
    internal const string RepositoryUrl = "https://github.com/suboy1219/SelectTrans";
    private const string LatestReleaseUrl = RepositoryUrl + "/releases/latest";
    private const string ReleaseTagUrl = RepositoryUrl + "/releases/tag/";
    private const string ReleaseTagPath = "/suboy1219/SelectTrans/releases/tag/";

    public static Version CurrentVersion { get; } =
        typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0);

    public static string CurrentVersionText => CurrentVersion.ToString(3);

    public static Task<UpdateCheckResult> CheckAsync(CancellationToken ct)
        => CheckAsync(CurrentVersion, ct);

    internal static async Task<UpdateCheckResult> CheckAsync(Version current, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, LatestReleaseUrl);
        request.Headers.UserAgent.ParseAdd("SelectTrans/" + CurrentVersionText);
        request.Headers.Accept.ParseAdd("text/html");

        using HttpResponseMessage response = await Http.Client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            ct).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return NoRelease(current);
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"GitHub 返回 {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        if (!TryGetReleaseTag(response.RequestMessage?.RequestUri, out string tag))
        {
            // GitHub redirects /releases/latest to /releases when no stable release exists.
            return NoRelease(current);
        }

        if (!TryParseVersion(tag, out Version latest))
        {
            throw new InvalidDataException($"无法识别发布版本号：{tag}");
        }

        if (latest > current)
        {
            return new UpdateCheckResult(
                UpdateStatus.UpdateAvailable,
                current,
                latest,
                tag,
                ReleaseTagUrl + Uri.EscapeDataString(tag));
        }

        return new UpdateCheckResult(UpdateStatus.UpToDate, current, latest, tag, null);
    }

    private static UpdateCheckResult NoRelease(Version current) =>
        new(UpdateStatus.NoRelease, current, null, null, null);

    private static bool TryGetReleaseTag(Uri? uri, out string tag)
    {
        tag = "";
        if (uri is null
            || !uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || !uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string path = uri.AbsolutePath.TrimEnd('/');
        if (!path.StartsWith(ReleaseTagPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        tag = Uri.UnescapeDataString(path[ReleaseTagPath.Length..]);
        return tag.Length > 0;
    }

    private static bool TryParseVersion(string tag, out Version version)
    {
        version = new Version(0, 0);
        string text = tag.Trim();
        if (text.Length > 1 && (text[0] == 'v' || text[0] == 'V') && char.IsDigit(text[1]))
        {
            text = text[1..];
        }

        int buildMetadata = text.IndexOf('+');
        if (buildMetadata >= 0)
        {
            text = text[..buildMetadata];
        }

        if (text.Length == 0 || text.Contains('-') ||
            !Version.TryParse(text, out Version? parsed) || parsed is null)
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
