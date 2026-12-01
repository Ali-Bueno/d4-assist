using System.Net.Http.Headers;
using D4Data.Casc;
using D4Data.Schema;

namespace D4Assist.Update;

/// <summary>
/// The game files' type layout (definitions.json) for a game update that changed it. The app embeds d4data's definitions of the
/// build it was made with; when a patch changes the types the app reads (SchemaCheck fails), the community's d4data repository
/// usually publishes the new build's definitions within hours (3.3.0.74415: the same day). This fetches them once, checks them
/// against the installed game files with the same SchemaCheck, and keeps them next to the exe for later starts. Nothing is used
/// that does not pass the check, so a wrong or partial download changes nothing.
/// </summary>
public static class SchemaUpdater
{
    public const string DefinitionsUrl = "https://raw.githubusercontent.com/DiabloTools/d4data/master/definitions.json";

    /// <summary>The kept download, next to the exe.</summary>
    public const string CacheFileName = "definitions-latest.json";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>A schema that fits the installed game: the kept download when it still fits, else a new download that fits;
    /// null when none does (offline, d4data not updated yet). Never throws.</summary>
    public static TypeSchema? FindFitting(SnoStore store, string folder, bool mayDownload, Action<string> log, Func<string, string, bool>? download = null)
    {
        var cache = Path.Combine(folder, CacheFileName);
        if (TryFitting(store, cache, log, "kept") is { } kept) return kept;
        if (!mayDownload)
        {
            log("Schema: no fitting definitions kept, and update checks are off: not downloading them.");
            return null;
        }

        download ??= Download;
        var temp = Path.Combine(Path.GetTempPath(), $"d4assist-definitions-{Environment.ProcessId}.json");
        try
        {
            log($"Schema: downloading d4data's definitions ({DefinitionsUrl}).");
            if (!download(DefinitionsUrl, temp)) { log("Schema: download failed."); return null; }
            if (TryFitting(store, temp, log, "downloaded") is not { } fresh) return null;
            File.Copy(temp, cache, overwrite: true);
            return fresh;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log($"Schema: could not keep the downloaded definitions: {e.Message}");
            return null;
        }
        finally
        {
            try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static TypeSchema? TryFitting(SnoStore store, string path, Action<string> log, string what)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var schema = TypeSchema.Load(path);
            var result = SchemaCheck.Run(store, schema);
            log(result.Passed
                ? $"Schema: the {what} definitions ({path}) fit game build {store.BuildVersion} ({result.Records} records checked); using them."
                : $"Schema: the {what} definitions don't fit either: {string.Join("; ", result.Failures)}.");
            return result.Passed ? schema : null;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or UnauthorizedAccessException)
        {
            log($"Schema: the {what} definitions are unreadable: {e.Message}");
            return null;
        }
    }

    private static bool Download(string url, string path)
    {
        try
        {
            using var http = new HttpClient { Timeout = Timeout };
            http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("D4Assist", UpdateVersion.Current.ToString(3)));
            using var response = http.GetAsync(url).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode) return false;
            using var file = File.Create(path);
            response.Content.CopyToAsync(file).GetAwaiter().GetResult();
            return true;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
