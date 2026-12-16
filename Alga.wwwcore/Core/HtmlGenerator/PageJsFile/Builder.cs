using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.PageJsFile;

public class Builder
{
    public void Create(Req req)
    {
        var cache = new AssetBuildCache(req.Minifier, req.MinifierCacheKey, req.RequirePrebuilt);
        Create(req, cache, cache.GetPageInputs(req.DirectoryPath, req.Key, req.PageModel, req.PageModules));
    }

    internal void Create(Req req, AssetBuildCache cache, AssetBuildCache.PageInputs inputs)
    {
        var pagePath = SchemesGenerator.Builder.LocalPath(req.DirectoryPath, req.Key);
        if (!Directory.Exists(pagePath)) return;
        var files = inputs.Scripts;
        if (files.Count == 0) return;
        if (cache.TryReuse(pagePath, "script", ".js", inputs.Generation, out var existing))
        {
            req.PageModel.script = req.Key.TrimEnd('/') + "/" + existing;
            return;
        }

        var sb = new StringBuilder();
        foreach (var file in files)
        {
            sb.Append(cache.Read(file));
            // Preserve boundaries between independent scripts (ASI and line comments).
            sb.Append("\n;\n");
        }
        var name = cache.Build(pagePath, "script", ".js", sb.ToString(), inputs.Generation);
        req.PageModel.script = req.Key.TrimEnd('/') + "/" + name;
    }
}
