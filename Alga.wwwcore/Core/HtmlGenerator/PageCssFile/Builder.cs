using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.PageCssFile;

public class Builder
{
    public void Create(Req req)
    {
        var cache = new AssetBuildCache(req.Minifier, req.MinifierCacheKey, req.RequirePrebuilt);
        Create(req, cache, cache.GetPageInputs(req.DirectoryPath, req.Key, req.PageModel, req.PageModules));
    }

    internal void Create(Req req, AssetBuildCache cache, AssetBuildCache.PageInputs inputs)
    {
        req.PageModel.Styles = null;
        req.PageModel.style = null;
        var pagePath = SchemesGenerator.Builder.LocalPath(req.DirectoryPath, req.Key);
        if (!Directory.Exists(pagePath) || inputs.Styles.Count == 0) return;
        if (cache.TryReuse(pagePath, "style", ".css", inputs.Generation, out var existing))
        {
            req.PageModel.style = req.Key.TrimEnd('/') + "/" + existing;
            return;
        }

        // Bundle consecutive compatible stylesheets, retaining the original cascade order.
        // Styles with constructs that cannot safely be moved remain in their own directory.
        var urls = new List<string>();
        var sb = new StringBuilder();
        var pending = false;
        // If a custom property contains a relative URL, consumers in other
        // stylesheets may resolve it against their own original locations.
        var analyses = inputs.Styles.Select(file => cache.RebaseCss(req.DirectoryPath, file)).ToArray();
        var preserveDirectories = analyses.Any(a => a.PreservePageDirectories) ||
            (analyses.Any(a => a.HasImport) && analyses.Any(a => a.UsesVariables));
        if (preserveDirectories && !analyses.Any(a => a.PreservePageDirectories))
            Console.Error.WriteLine($"[Alga.wwwcore] CSS isolation: {req.Key}: @import with variable consumers; preserving original directories");
        for (var i = 0; i < inputs.Styles.Count; i++)
        {
            var file = inputs.Styles[i];
            var rebased = preserveDirectories ? null : analyses[i].Text;
            if (rebased is not null)
            {
                sb.Append(rebased).Append('\n');
                pending = true;
                continue;
            }

            Flush(split: true);
            var folder = Path.GetDirectoryName(file)!;
            var name = cache.Build(folder, Path.GetFileNameWithoutExtension(file), ".css",
                cache.Read(file), inputs.Generation, "css-source:" + AssetBuildCache.Url(req.DirectoryPath, file));
            urls.Add(AssetBuildCache.Url(req.DirectoryPath, Path.Combine(folder, name)));
        }
        Flush(split: urls.Count != 0);

        if (urls.Count == 1) req.PageModel.style = urls[0];
        else req.PageModel.Styles = urls;

        void Flush(bool split)
        {
            if (!pending) return;
            var name = cache.Build(pagePath, "style", ".css", sb.ToString(), inputs.Generation, split ? "css-run:" + urls.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : null);
            urls.Add(req.Key.TrimEnd('/') + "/" + name);
            sb.Clear();
            pending = false;
        }
    }
}
