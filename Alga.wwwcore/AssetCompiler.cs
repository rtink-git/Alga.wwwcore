using System.Collections.Frozen;
using System.Diagnostics;
using Alga.wwwcore.Core.HtmlGenerator;
using Alga.wwwcore.Core.SchemesGenerator;

namespace Alga.wwwcore;

public readonly record struct AssetCompressionReport(int Created, int Reused, int Skipped, int Unavailable, int Errors);
public readonly record struct AssetBuildReport(int Pages, int Minified, int Reused, int Raw)
{
    public AssetCompressionReport Compression { get; init; }
    public TimeSpan BundleElapsed { get; init; }
    public TimeSpan CompressionElapsed { get; init; }
}

/// <summary>The exact generated resources for one page assembly.</summary>
public sealed record PreparedPageAssets(string Page, string Generation, string? Script, IReadOnlyList<string> Styles);

/// <summary>Current assets only, not obsolete files from earlier deployments.</summary>
public sealed record AssetPreparationResult(AssetBuildReport Report,
    IReadOnlyList<PreparedPageAssets> Pages, IReadOnlyList<string> Files);

/// <summary>
/// Optional prebuild of page assets, using the same discovery, bundling and
/// compression as production Root. No application PWA or HTTP state needed.
/// </summary>
public static class AssetCompiler
{
    /// <summary>Prepare using the same built-in minifier as production startup.</summary>
    public static AssetBuildReport Prepare(string wwwrootPath, string? wwwrootScope = null,
        bool failOnMinificationError = false) =>
        Prepare(wwwrootPath, wwwrootScope, Minification.NUglifyAssetMinifier.Instance, failOnMinificationError);

    public static AssetBuildReport Prepare(string wwwrootPath, string? wwwrootScope,
        IAssetMinifier minifier, bool failOnMinificationError = false) =>
        PrepareCore(wwwrootPath, wwwrootScope, minifier, failOnMinificationError, null, null);

    /// <summary>Prepare and return the selected files, for build-time tasks such as precompression.</summary>
    public static AssetPreparationResult PrepareWithFiles(string wwwrootPath, string? wwwrootScope = null,
        bool failOnMinificationError = false)
    {
        var pages = new List<PreparedPageAssets>();
        var files = new HashSet<string>(StringComparer.Ordinal);
        var report = PrepareCore(wwwrootPath, wwwrootScope, Minification.NUglifyAssetMinifier.Instance,
            failOnMinificationError, pages, files);
        return new(report, pages.ToArray(), files.OrderBy(p => p, StringComparer.Ordinal).ToArray());
    }

    private static AssetBuildReport PrepareCore(string wwwrootPath, string? wwwrootScope,
        IAssetMinifier minifier, bool failOnMinificationError,
        List<PreparedPageAssets>? prepared, HashSet<string>? files)
    {
        ArgumentNullException.ThrowIfNull(minifier);
        var root = Path.GetFullPath(wwwrootPath);
        var scope = Builder.NormalizeScope(wwwrootScope);
        const string version = "7.1.0";
        var schemes = new Builder().Do(new Req(false, root, version, scope));

        return PreparePages(root, scope, version, schemes.Pages.ToFrozenDictionary(),
            schemes.PagesModules.ToFrozenDictionary(), minifier, minifier.CacheKey,
            requirePrebuilt: false, failOnMinificationError: failOnMinificationError,
            prepared: prepared, files: files);
    }

    internal static AssetBuildReport PreparePages(string root, string scope, string version,
        FrozenDictionary<string, PageModel> pages, FrozenDictionary<string, HashSet<string>> modules,
        IAssetMinifier? minifier, string cacheKey, bool requirePrebuilt, bool failOnMinificationError,
        List<PreparedPageAssets>? prepared = null, HashSet<string>? files = null)
    {
        var start = Stopwatch.GetTimestamp();
        var selectedFiles = files ?? new HashSet<string>(StringComparer.Ordinal);
        var cache = new AssetBuildCache(minifier, cacheKey, requirePrebuilt, failOnMinificationError);
        var js = new Core.HtmlGenerator.PageJsFile.Builder();
        var css = new Core.HtmlGenerator.PageCssFile.Builder();
        foreach (var page in pages)
        {
            var inputs = cache.GetPageInputs(root, page.Key, page.Value, modules);
            page.Value.AssetGeneration = inputs.Generation;
            js.Create(new Core.HtmlGenerator.PageJsFile.Req
            {
                Version = version,
                Key = page.Key,
                PageModel = page.Value,
                PageModules = modules,
                DirectoryPath = root,
                ScopeSegment = scope
            }, cache, inputs);
            css.Create(new Core.HtmlGenerator.PageCssFile.Req
            {
                Version = version,
                Key = page.Key,
                PageModel = page.Value,
                PageModules = modules,
                DirectoryPath = root,
                ScopeSegment = scope
            }, cache, inputs);

            // Only the optional tooling API needs a per-page snapshot array.
            // Normal Root initialization uses the existing stylesheet collection.
            if (prepared is not null)
            {
                IReadOnlyList<string> styles = page.Value.Styles?.ToArray() ??
                    (page.Value.style is { } style ? new[] { style } : Array.Empty<string>());
                prepared.Add(new(page.Key, inputs.Generation, page.Value.script, styles));
            }
            if (page.Value.script is { } script) selectedFiles.Add(Builder.LocalPath(root, script));
            if (page.Value.Styles is { } sheets)
                foreach (var url in sheets) selectedFiles.Add(Builder.LocalPath(root, url));
            else if (page.Value.style is { } single)
                selectedFiles.Add(Builder.LocalPath(root, single));
        }
        // All page bundles have been built/reused at this point. Compress once
        // per immutable file, including on normal production Root initialization.
        var compressionStart = Stopwatch.GetTimestamp();
        var compression = Core.FileGenerators.AssetSidecars.Prepare(selectedFiles);
        return new AssetBuildReport(pages.Count, cache.MinifiedCount, cache.ReusedCount, cache.RawCount)
        {
            Compression = compression,
            BundleElapsed = Stopwatch.GetElapsedTime(start, compressionStart),
            CompressionElapsed = Stopwatch.GetElapsedTime(compressionStart)
        };
    }
}
