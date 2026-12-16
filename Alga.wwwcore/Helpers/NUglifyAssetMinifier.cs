namespace Alga.wwwcore.Minification;

/// <summary>Built-in minifier using the vendored NUglify sources.</summary>
public sealed class NUglifyAssetMinifier : IAssetMinifier
{
    public static NUglifyAssetMinifier Instance { get; } = new();
    public string CacheKey => AssetMinification.DefaultCacheKey;
    public AssetMinificationResult Minify(string source, string extension) =>
        Helpers.MinificationHelper.Minify(source, extension);
}
