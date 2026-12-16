using AlgaVendored.NUglify;
using AlgaVendored.NUglify.JavaScript;

namespace Alga.wwwcore.Helpers;

/// <summary>Minifies assets without external NuGet dependencies.</summary>
public static class MinificationHelper
{
    public static AssetMinificationResult JavaScript(string source) => Minify(source, ".js");
    public static AssetMinificationResult Css(string source) => Minify(source, ".css");
    // Explicit only: the dynamic SEO/HTML response pipeline is not minified on each request.
    public static AssetMinificationResult Html(string source) => Minify(source, ".html");

    public static AssetMinificationResult Minify(string source, string extension)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(extension);
        UglifyResult result = extension.ToLowerInvariant() switch
        {
            ".js" => Uglify.Js(source, new CodeSettings
            {
                PreserveImportantComments = true,
                TermSemicolons = true,
                MinifyCode = true,
                LocalRenaming = LocalRenaming.KeepAll
            }),
            ".css" => Uglify.Css(source),
            ".html" or ".htm" => Uglify.Html(source),
            _ => throw new ArgumentException($"Unsupported asset extension: {extension}", nameof(extension))
        };
        return result.HasErrors || result.Code is null
            ? new AssetMinificationResult(null, result.Errors is null ? "Minification failed" : string.Join("; ", result.Errors))
            : new AssetMinificationResult(result.Code);
    }
}
