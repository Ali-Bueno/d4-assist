using D4Assist.Update;
using D4Data.Casc;
using D4Data.Tests;

namespace D4Assist.Tests;

/// <summary>Reads the local Diablo IV install; each test returns early (passes vacuously) when the install or definitions.json is absent.</summary>
public class SchemaUpdaterRealDataTests
{
    [Fact]
    public void Downloaded_definitions_that_fit_the_game_are_used_and_kept()
    {
        if (!SnoStore.TryLocateInstall(out var install) || RealData.FindDefinitions() is not { } definitions) return;
        using var store = new SnoStore(install);
        var folder = Directory.CreateTempSubdirectory("d4assist-schema").FullName;
        try
        {
            var schema = SchemaUpdater.FindFitting(store, folder, mayDownload: true, _ => { },
                (_, path) => { File.Copy(definitions, path, overwrite: true); return true; });

            Assert.NotNull(schema);
            Assert.True(File.Exists(Path.Combine(folder, SchemaUpdater.CacheFileName)));
            // The next start uses the kept file without downloading.
            Assert.NotNull(SchemaUpdater.FindFitting(store, folder, mayDownload: true, _ => { }, (_, _) => throw new InvalidOperationException()));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    [Fact]
    public void A_download_that_is_no_definitions_changes_nothing()
    {
        if (!SnoStore.TryLocateInstall(out var install) || RealData.FindDefinitions() is null) return;
        using var store = new SnoStore(install);
        var folder = Directory.CreateTempSubdirectory("d4assist-schema").FullName;
        try
        {
            var schema = SchemaUpdater.FindFitting(store, folder, mayDownload: true, _ => { },
                (_, path) => { File.WriteAllText(path, "<html>rate limited</html>"); return true; });

            Assert.Null(schema);
            Assert.False(File.Exists(Path.Combine(folder, SchemaUpdater.CacheFileName)));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
