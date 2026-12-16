using System.Collections.Frozen;
using Alga.wwwcore.Core.HtmlGenerator;
using Alga.wwwcore.Core.SchemesGenerator;

namespace Alga.wwwcore;

public readonly record struct AssetBuildReport(int Pages, int Minified, int Reused, int Raw);

/// <summary>
/// Prepares only page assets, using exactly the same discovery and bundling
/// code as Root. Run on the build machine; no application PWA or HTTP state needed.
/// </summary>
public static class AssetCompiler
{
    /// <summary>Prepare using the same built-in minifier as production startup.</summary>
    public static AssetBuildReport Prepare(string wwwrootPath, string? wwwrootScope = null,
        bool failOnMinificationError = false) =>
        Prepare(wwwrootPath, wwwrootScope, Minification.NUglifyAssetMinifier.Instance, failOnMinificationError);

    public static AssetBuildReport Prepare(string wwwrootPath, string? wwwrootScope,
        IAssetMinifier minifier, bool failOnMinificationError = false)
    {
        ArgumentNullException.ThrowIfNull(minifier);
        var root = Path.GetFullPath(wwwrootPath);
        var scope = Builder.NormalizeScope(wwwrootScope);
        const string version = "7.0.1";
        var schemes = new Builder().Do(new Req(false, root, version, scope));

        return PreparePages(root, scope, version, schemes.Pages.ToFrozenDictionary(),
            schemes.PagesModules.ToFrozenDictionary(), minifier, minifier.CacheKey,
            requirePrebuilt: false, failOnMinificationError: failOnMinificationError);
    }

    internal static AssetBuildReport PreparePages(string root, string scope, string version,
        FrozenDictionary<string, PageModel> pages, FrozenDictionary<string, HashSet<string>> modules,
        IAssetMinifier? minifier, string cacheKey, bool requirePrebuilt, bool failOnMinificationError)
    {
        var cache = new AssetBuildCache(minifier, cacheKey, requirePrebuilt, failOnMinificationError);
        var js = new Core.HtmlGenerator.PageJsFile.Builder();
        var css = new Core.HtmlGenerator.PageCssFile.Builder();
        foreach (var page in pages)
        {
            var inputs = cache.GetPageInputs(root, page.Key, page.Value, modules);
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
        }
        return new AssetBuildReport(pages.Count, cache.MinifiedCount, cache.ReusedCount, cache.RawCount);
    }
}
