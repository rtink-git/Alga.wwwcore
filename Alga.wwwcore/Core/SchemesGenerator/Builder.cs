using System.Text.Json;

namespace Alga.wwwcore.Core.SchemesGenerator;

sealed class Builder
{
    public Res Do(Req req)
    {
        var root = Path.GetFullPath(req.DirectoryPath);
        var scope = NormalizeScope(req.ScopeSegment);
        var scanPath = LocalPath(root, scope);
        if (!Directory.Exists(scanPath))
            throw new DirectoryNotFoundException($"Scope directory not found: {scanPath}");

        var pages = new Dictionary<string, PageModel>(StringComparer.Ordinal);
        var pageModules = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var missingModules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(scanPath, "scheme.json", new EnumerationOptions
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        }))
        {
            var pageDirectory = Path.GetDirectoryName(file)!;
            if (!File.Exists(Path.Combine(pageDirectory, "script.js"))) continue;
            using var fs = File.OpenRead(file);
            var scheme = JsonSerializer.Deserialize(fs, PageModelJsonContext.Default.PageModel) ?? new PageModel();

            var relative = Path.GetRelativePath(root, pageDirectory).Replace('\\', '/');
            var key = relative == "." ? "/" : "/" + relative;
            var prefix = key.TrimEnd('/');
            scheme.script = prefix + "/script.js";
            scheme.style = File.Exists(Path.Combine(pageDirectory, "style.css")) ? prefix + "/style.css" : null;
            scheme.EntryName = Path.GetFileName(pageDirectory) + "UIS";

            var normalized = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var module in scheme.modules ?? [])
            {
                if (string.IsNullOrWhiteSpace(module)) continue;
                var keyModule = NormalizeModule(module, scope);
                if (!seen.Add(keyModule)) continue;
                if (!pageModules.ContainsKey(keyModule) && !missingModules.Contains(keyModule))
                {
                    var fullPath = LocalPath(root, keyModule);
                    var files = new HashSet<string>(StringComparer.Ordinal);
                    if (File.Exists(fullPath) && (keyModule.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                                                 keyModule.EndsWith(".css", StringComparison.OrdinalIgnoreCase)))
                        files.Add(keyModule);
                    else
                    {
                        if (File.Exists(Path.Combine(fullPath, "script.js"))) files.Add(keyModule + "/script.js");
                        if (File.Exists(Path.Combine(fullPath, "style.css"))) files.Add(keyModule + "/style.css");
                    }
                    if (files.Count > 0) pageModules.Add(keyModule, files);
                    else
                    {
                        missingModules.Add(keyModule);
                        Console.Error.WriteLine($"[Alga.wwwcore] Module not found: {keyModule}");
                    }
                }
                if (pageModules.ContainsKey(keyModule)) normalized.Add(keyModule);
            }
            scheme.modules = normalized;
            pages.Add(key, scheme);
        }
        return new Res(pages, pageModules);
    }

    internal static string NormalizeScope(string? scope)
    {
        var cleaned = (scope ?? "").Replace('\\', '/').Trim().Trim('/');
        if (cleaned.Length != 0) ValidateSegments(cleaned);
        return cleaned;
    }

    private static string NormalizeModule(string module, string scope)
    {
        var relative = module.Trim().Replace('\\', '/').Trim('/');
        ValidateSegments(relative);
        if (scope.Length != 0 && !relative.StartsWith(scope + "/", StringComparison.Ordinal) && relative != scope)
            relative = scope + "/" + relative;
        return "/" + relative;
    }

    private static void ValidateSegments(string relative)
    {
        if (relative.Split('/').Any(s => s is "" or "." or ".." || s.Contains(':') || s.Contains('?') || s.Contains('#')))
            throw new ArgumentException($"Invalid wwwroot-relative path: {relative}");
    }

    internal static string LocalPath(string root, string relative)
    {
        var trimmed = relative.TrimStart('/');
        if (trimmed.Length != 0) ValidateSegments(trimmed);
        var fullPath = Path.GetFullPath(Path.Combine(root, trimmed.Replace('/', Path.DirectorySeparatorChar)));
        var relativeCheck = Path.GetRelativePath(root, fullPath);
        if (relativeCheck == ".." || relativeCheck.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
            Path.IsPathRooted(relativeCheck))
            throw new ArgumentException($"Path leaves wwwroot: {relative}");
        return fullPath;
    }
}
