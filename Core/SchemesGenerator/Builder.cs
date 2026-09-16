using System.Text.Json;

namespace Alga.wwwcore.Core.SchemesGenerator;

sealed class Builder
{
    const string _jsType = ".js";
    const string _cssType = ".css";
    const string scriptName = $"script{_jsType}";
    const string styleName = $"style{_cssType}";
    const string schemeName = "scheme.json";

    public Res Do(Req req)
    {
        var scope = req.ScopeSegment?.Trim('/').Trim('\\') ?? "";

        // Физически сканируем только текущий scope.
        var scanPath = string.IsNullOrEmpty(scope)
            ? req.DirectoryPath
            : Path.Combine(req.DirectoryPath, scope);

        if (!Directory.Exists(scanPath))
            throw new DirectoryNotFoundException(
                $"Scope directory not found: {scanPath}");

        var files = Directory.GetFiles(
            scanPath,
            schemeName,
            SearchOption.AllDirectories);

        var pages = new Dictionary<string, PageModel>();

        foreach (var file in files)
        {
            var scheme = ReadSchemeJson(file) ?? new PageModel();

            var pageDirectory = Path.GetDirectoryName(file)!;

            var scriptFullPath = Path.Combine(
                pageDirectory,
                scriptName);

            if (!File.Exists(scriptFullPath))
                continue;

            var styleFullPath = Path.Combine(
                pageDirectory,
                styleName);

            var relativeToWwwroot = Path.GetRelativePath(
                req.DirectoryPath,
                pageDirectory);

            var key = "/" + relativeToWwwroot
                .Replace('\\', '/')
                .Trim('/');

            scheme.script = $"{key}/script.js";

            if (File.Exists(styleFullPath))
                scheme.style = $"{key}/style.css";

            pages.TryAdd(key, scheme);
        }

        var pageModules = new Dictionary<string, HashSet<string>>();

        foreach (var page in pages.Values)
        {
            if (page.modules?.Count <= 0)
                continue;

            foreach (var module in page.modules)
            {
                var moduleKey = module
                    .Replace('\\', '/')
                    .Trim();

                if (!moduleKey.StartsWith('/'))
                    moduleKey = "/" + moduleKey;

                /*
                 * moduleKey — это URL/key из scheme.json.
                 *
                 * Например:
                 *
                 * /SavvaShopCom/Modules/Base
                 *
                 * Но физически мы уже находимся в:
                 *
                 * /app/wwwroot/SavvaShopCom
                 *
                 * Поэтому для физического пути нужно убрать:
                 *
                 * /SavvaShopCom
                 *
                 * и получить:
                 *
                 * /app/wwwroot/SavvaShopCom/Modules/Base
                 */

                var scopePrefix = string.IsNullOrEmpty(scope)
                    ? ""
                    : $"/{scope}";

                var relativeModulePath = moduleKey;

                if (!string.IsNullOrEmpty(scope) &&
                    relativeModulePath.StartsWith(
                        scopePrefix + "/",
                        StringComparison.OrdinalIgnoreCase))
                {
                    relativeModulePath =
                        relativeModulePath[scopePrefix.Length..];
                }

                relativeModulePath =
                    relativeModulePath.TrimStart('/');

                var moduleFullPath = Path.Combine(
                    scanPath,
                    relativeModulePath);

                if (pageModules.ContainsKey(moduleKey))
                    continue;

                var scriptModuleFullPath = Path.Combine(
                    moduleFullPath,
                    scriptName);

                var styleModuleFullPath = Path.Combine(
                    moduleFullPath,
                    styleName);

                var hasScript = File.Exists(scriptModuleFullPath);
                var hasStyle = File.Exists(styleModuleFullPath);

                var filesForModule = new HashSet<string>();

                if (hasScript)
                    filesForModule.Add(
                        $"{moduleKey}/script.js");

                if (hasStyle)
                    filesForModule.Add(
                        $"{moduleKey}/style.css");

                if (filesForModule.Count > 0)
                    pageModules.Add(
                        moduleKey,
                        filesForModule);
            }
        }

        return new Res(pages, pageModules);
    }

    PageModel? ReadSchemeJson(string filePath)
    {
        using var fs = File.OpenRead(filePath);

        return JsonSerializer.Deserialize(
            fs,
            PageModelJsonContext.Default.PageModel);
    }
}