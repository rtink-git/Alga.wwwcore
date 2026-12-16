using System.Text;
using System.Text.RegularExpressions;

namespace Alga.wwwcore.Core.HtmlGenerator.PageCssFile;

public partial class Builder
{
    // Conservative: keep CSS that may resolve relative resources in its own directory.
    // False positives only cost an extra stylesheet request instead of broken images/fonts.
    [GeneratedRegex(@"url\s*\(|(?:-webkit-)?image-set\s*\(|@import|@charset", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResourceReference();

    public void Create(Req req) => Create(req, new AssetBuildCache(req.Minifier, req.MinifierCacheKey, req.RequirePrebuilt));

    internal void Create(Req req, AssetBuildCache cache)
    {
        req.PageModel.Styles = null;
        var pagePath = SchemesGenerator.Builder.LocalPath(req.DirectoryPath, req.Key);
        if (!Directory.Exists(pagePath)) return;
        var files = AssetBuildCache.Collect(req.DirectoryPath, req.Key, req.PageModel, req.PageModules, ".css", "style.css");
        if (files.Count == 0) return;
        var separate = files.Any(f => ResourceReference().IsMatch(cache.Read(f))) &&
            (files.Count > 1 || Path.GetDirectoryName(files[0]) != pagePath);
        if (separate)
        {
            var urls = new List<string>(files.Count);
            foreach (var file in files)
            {
                var directory = Path.GetDirectoryName(file)!;
                var name = cache.Build(directory, Path.GetFileNameWithoutExtension(file), ".css", cache.Read(file));
                urls.Add(AssetBuildCache.Url(req.DirectoryPath, Path.Combine(directory, name)));
            }
            req.PageModel.Styles = urls;
            return;
        }

        var sb = new StringBuilder();
        foreach (var file in files) sb.Append(cache.Read(file)).Append('\n');
        var cssName = cache.Build(pagePath, "style", ".css", sb.ToString());
        req.PageModel.style = req.Key.TrimEnd('/') + "/" + cssName;
    }
}
