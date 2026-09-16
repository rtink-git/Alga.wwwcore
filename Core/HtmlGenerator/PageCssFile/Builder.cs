using NUglify;
using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator.PageCssFile;

public class Builder
{
    const string _cssType = ".css";

    public void Create(Req req)
    {
        var minType = $".{req.Version}.min";

        var stylesToBundle = new List<string>();

        var pagePath = Path.Combine(
            req.DirectoryPath,
            req.Key.TrimStart('/').Replace(
                '/',
                Path.DirectorySeparatorChar));

        if (!Directory.Exists(pagePath)) return;

        foreach (var moduleKey in req.PageModel.modules ?? [])
        {
            var normalizedModuleKey = moduleKey.Replace('\\', '/');

            if (!normalizedModuleKey.StartsWith('/'))
                normalizedModuleKey = "/" + normalizedModuleKey;

            Console.WriteLine(
                $"[PCF] Module: {normalizedModuleKey}");

            if (!req.PageModules.TryGetValue(
                    normalizedModuleKey,
                    out var files))
            {
                Console.WriteLine("[PCF] Contains: False");
                continue;
            }

            Console.WriteLine("[PCF] Contains: True");

            foreach (var file in files)
            {
                if (!file.EndsWith(
                        _cssType,
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                var fullPath = Path.Combine(
                    req.DirectoryPath,
                    file.TrimStart('/')
                        .Replace('/', Path.DirectorySeparatorChar));

                Console.WriteLine($"[PCF] File: {file}");
                Console.WriteLine($"[PCF] Full: {fullPath}");
                Console.WriteLine(
                    $"[PCF] Exists: {File.Exists(fullPath)}");

                if (File.Exists(fullPath))
                    stylesToBundle.Add(fullPath);
            }
        }

        foreach (var file in Directory.GetFiles(pagePath))
        {
            if (Path.GetFileName(file)
                .Contains(".min.css",
                    StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(file);
            }
        }

        var pageStyle = Path.Combine(
            pagePath,
            "style.css");

        if (req.PageModel.style != null &&
            File.Exists(pageStyle))
        {
            stylesToBundle.Add(pageStyle);
        }

        Console.WriteLine(
            $"[PCF] Bundle files: {stylesToBundle.Count}");

        foreach (var file in stylesToBundle)
            Console.WriteLine($"[PCF] Bundle: {file}");

        if (stylesToBundle.Count == 0)
            return;

        var bundledCss = BundleFiles(stylesToBundle);
        var cssMinify = Uglify.Css(bundledCss);

        var cssName = $"style{minType}{_cssType}";

        var cssMinPath = Path.Combine(
            pagePath,
            cssName);

        File.WriteAllText(
            cssMinPath,
            cssMinify.Code);

        req.PageModel.style = $"{req.Key}/{cssName}";

        Console.WriteLine(
            $"[PCF] Created: {cssMinPath}");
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
}