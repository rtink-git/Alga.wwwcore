using System.Security.Cryptography;
using System.Text;
using Alga.wwwcore.Core.FileGenerators;

namespace Alga.wwwcore.Core.HtmlGenerator;

// Instance belongs to a single initialization only: no unbounded global cache.
internal sealed class AssetBuildCache
{
    private readonly Dictionary<string, string> _sources = new(StringComparer.Ordinal);
    internal string Read(string path)
    {
        if (!_sources.TryGetValue(path, out var text))
        {
            text = File.ReadAllText(path);
            _sources.Add(path, text);
        }
        return text;
    }

    private readonly Dictionary<string, string> _sourceHashes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CssResourceRebaser.Result> _rebasedCss = new(StringComparer.Ordinal);

    internal CssResourceRebaser.Result RebaseCss(string root, string path)
    {
        if (!_rebasedCss.TryGetValue(path, out var text))
        {
            text = CssResourceRebaser.TryRebase(root, path, Read(path));
            _rebasedCss.Add(path, text);
        }
        return text;
    }

    internal sealed record PageInputs(List<string> Scripts, List<string> Styles, string Generation);

    internal PageInputs GetPageInputs(string root, string key, SchemesGenerator.PageModel model,
        IReadOnlyDictionary<string, HashSet<string>> modules)
    {
        var scripts = Collect(root, key, model, modules, ".js", "script.js");
        var styles = Collect(root, key, model, modules, ".css", "style.css");
        // One version for the entire page (JS + CSS), shared by both filenames.
        // Paths and order matter because relative URLs and the cascade depend on them.
        var identity = new StringBuilder("alga-page-v3|")
            .Append(_cacheKey.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append(':').Append(_cacheKey).Append('|');
        Append("js", scripts);
        Append("css", styles);
        return new PageInputs(scripts, styles, Hash(identity.ToString()));

        void Append(string kind, List<string> paths)
        {
            identity.Append(kind).Append(':').Append(paths.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('|');
            foreach (var path in paths)
            {
                var url = Url(root, path);
                if (!_sourceHashes.TryGetValue(path, out var hash))
                {
                    hash = Hash(Read(path));
                    _sourceHashes.Add(path, hash);
                }
                identity.Append(url.Length.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .Append(':').Append(url).Append(':').Append(hash).Append('|');
            }
        }
    }

    private static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private readonly IAssetMinifier? _minifier;
    private readonly string _cacheKey;
    private readonly bool _requirePrebuilt;
    private readonly bool _failOnMinificationError;

    internal int MinifiedCount { get; private set; }
    internal int ReusedCount { get; private set; }
    internal int RawCount { get; private set; }

    internal AssetBuildCache(IAssetMinifier? minifier = null,
        string cacheKey = AssetMinification.DefaultCacheKey,
        bool requirePrebuilt = false, bool failOnMinificationError = false)
    {
        _minifier = minifier;
        _cacheKey = cacheKey;
        _requirePrebuilt = requirePrebuilt;
        _failOnMinificationError = failOnMinificationError;

        if (string.IsNullOrWhiteSpace(cacheKey))
            throw new ArgumentException("Asset minifier cache key cannot be empty.", nameof(cacheKey));
        if (minifier is not null && !StringComparer.Ordinal.Equals(minifier.CacheKey, cacheKey))
            throw new ArgumentException("Asset minifier CacheKey does not match AssetMinifierCacheKey.");
        if (requirePrebuilt && minifier is not null)
            throw new ArgumentException("RequirePrebuiltAssets cannot be combined with a runtime AssetMinifier.");
    }

    // A normal page's existing single bundle can be detected before joining or
    // rewriting its sources. Raw output is reused only when no minifier is active.
    internal bool TryReuse(string folder, string stem, string extension, string hash, out string name)
    {
        name = $"{stem}.{hash}.min{extension}";
        if (File.Exists(Path.Combine(folder, name)))
        {
            ReusedCount++;
            return true;
        }
        if (_minifier is null)
        {
            name = $"{stem}.{hash}.raw{extension}";
            if (File.Exists(Path.Combine(folder, name)))
            {
                ReusedCount++;
                return true;
            }
        }
        return false;
    }

    internal string Build(string folder, string stem, string extension, string source, string generation, string? part = null)
    {
        // Both ordinary bundles share the exact same hash. Exceptionally isolated
        // CSS pieces have a unique derived hash, still tied to the page generation.
        var hash = part is null ? generation : Hash(generation + "|" + part);
        if (TryReuse(folder, stem, extension, hash, out var existing)) return existing;

        var name = $"{stem}.{hash}.min{extension}";
        var path = Path.Combine(folder, name);
        var rawName = $"{stem}.{hash}.raw{extension}";
        var rawPath = Path.Combine(folder, rawName);
        if (_minifier is not null)
        {
            var result = _minifier.Minify(source, extension);
            if (result.Succeeded && result.Code is { } code &&
                (code.Length != 0 || string.IsNullOrWhiteSpace(source)))
            {
                AtomicFile.WriteText(path, code);
                MinifiedCount++;
                return name;
            }
            var reason = result.Error ?? "minifier produced empty output";
            if (_failOnMinificationError)
                throw new InvalidOperationException($"Minification failed for {path}: {reason}");
            Console.Error.WriteLine($"[Alga.wwwcore] Minification skipped for {path}: {reason}");
            // Raw output is never published under a .min filename. A later
            // successful prebuild can replace it with the preferred .min URL.
        }
        else if (_requirePrebuilt)
        {
            throw new FileNotFoundException(
                $"Prebuilt asset missing: {path}. Run the asset compiler for the same wwwroot and scope before publishing.",
                path);
        }

        if (!File.Exists(rawPath))
        {
            AtomicFile.WriteText(rawPath, source);
            RawCount++;
        }
        else ReusedCount++;
        return rawName;
    }

    internal static List<string> Collect(string root, string key, SchemesGenerator.PageModel model,
        IReadOnlyDictionary<string, HashSet<string>> modules, string extension, string pageFile)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in model.modules ?? [])
        {
            if (!modules.TryGetValue(module, out var files) &&
                !modules.TryGetValue("/" + module.Trim().Replace('\\', '/').Trim('/'), out files)) continue;
            foreach (var file in files)
                if (file.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) Add(file);
        }
        Add(key.TrimEnd('/') + "/" + pageFile);
        return result;

        void Add(string url)
        {
            var path = SchemesGenerator.Builder.LocalPath(root, url);
            if (seen.Add(path) && File.Exists(path)) result.Add(path);
        }
    }

    internal static string Url(string root, string path) => "/" + Path.GetRelativePath(root, path).Replace('\\', '/');
}
