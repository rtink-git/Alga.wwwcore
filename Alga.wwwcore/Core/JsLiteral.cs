using System.Text.Json;

namespace Alga.wwwcore.Core;

internal static class JsLiteral
{
    // Default encoder protects script delimiters and JavaScript string syntax.
    internal static string String(string? value)
        => value is null ? "null" : "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
}
