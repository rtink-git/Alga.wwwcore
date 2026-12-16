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

    internal string Build(string folder, string stem, string extension, string source)
    {
        // A fixed build-format version and explicit minifier key are shared between
        // the JIT asset compiler and the Native AOT application.
        var identity = "alga-bundle-v2|" + _cacheKey.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + _cacheKey + "|" + extension + "|";
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity + source)));
        var name = $"{stem}.{hash}.min{extension}";
        var path = Path.Combine(folder, name);
        if (File.Exists(path))
        {
            ReusedCount++;
            return name;
        }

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
        else if (File.Exists(rawPath))
        {
            ReusedCount++;
            return rawName;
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
