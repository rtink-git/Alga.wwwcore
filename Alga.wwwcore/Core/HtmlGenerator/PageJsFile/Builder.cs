using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.PageJsFile;

public class Builder
{
    public void Create(Req req) => Create(req, new AssetBuildCache(req.Minifier, req.MinifierCacheKey, req.RequirePrebuilt));

    internal void Create(Req req, AssetBuildCache cache)
    {
        var pagePath = SchemesGenerator.Builder.LocalPath(req.DirectoryPath, req.Key);
        if (!Directory.Exists(pagePath)) return;
        var files = AssetBuildCache.Collect(req.DirectoryPath, req.Key, req.PageModel, req.PageModules, ".js", "script.js");
        if (files.Count == 0) return;

        var sb = new StringBuilder();
        foreach (var file in files)
        {
            sb.Append(cache.Read(file));
            // Preserve boundaries between independent scripts (ASI and line comments).
            sb.Append("\n;\n");
        }
        var name = cache.Build(pagePath, "script", ".js", sb.ToString());
        req.PageModel.script = req.Key.TrimEnd('/') + "/" + name;
    }
}
