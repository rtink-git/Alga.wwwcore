using NUglify;
using NUglify.JavaScript;
using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.PageJsFile;

public class Builder
{
    const string _jsType = ".js";

    public void Create(Req req)
    {
        var scriptsToBundle = new List<string>();
        var minType = $".{req.Version}.min";

        var prefix = Path.DirectorySeparatorChar.ToString();

        var pagePath = Path.Combine(
            req.DirectoryPath,
            req.Key.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

        if (!Directory.Exists(pagePath)) return;

        foreach (var moduleKey in req.PageModel.modules ?? [])
        {
            var normalizedModuleKey = moduleKey.Replace('\\', '/');

            if (!normalizedModuleKey.StartsWith('/'))
                normalizedModuleKey = "/" + normalizedModuleKey;

            if (!req.PageModules.TryGetValue(
                    normalizedModuleKey,
                    out var files))
            {
                continue;
            }

            foreach (var file in files)
            {
                if (!file.EndsWith(
                        _jsType,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                var fullPath = Path.Combine(
                    req.DirectoryPath,
                    file.TrimStart('/')
                        .Replace('/', Path.DirectorySeparatorChar));

                if (File.Exists(fullPath))
                    scriptsToBundle.Add(fullPath);
            }
        }

        foreach (var file in Directory.GetFiles(pagePath))
        {
            if (Path.GetFileName(file)
                .Contains(".min.js", StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }

        var pageScript = Path.Combine(
            pagePath,
            "script.js");

        if (File.Exists(pageScript))
            scriptsToBundle.Add(pageScript);

        if (scriptsToBundle.Count == 0) return;

        var bundledJs = BundleFiles(scriptsToBundle);
        var jsMinify = Uglify.Js(
            bundledJs,
            _minifySettings);

        var jssp = $"script{minType}{_jsType}";

        var jsMinPath = Path.Combine(
            pagePath,
            jssp);

        File.WriteAllText(
            jsMinPath,
            jsMinify.Code);

        req.PageModel.script = $"{req.Key}/{jssp}";
    }

    static string BundleFiles(List<string> files)
    {
        var sb = new StringBuilder();

        foreach (var file in files)
        {
            sb.AppendLine(File.ReadAllText(file));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    static readonly CodeSettings _minifySettings = new()
    {
        PreserveImportantComments = false,
        TermSemicolons = true,
        MinifyCode = true,
        LocalRenaming = LocalRenaming.KeepAll
    };
}