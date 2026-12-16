using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator;

/// <summary>
/// Rebase ordinary CSS resource URLs to wwwroot-relative URLs before concatenation.
/// CSS token boundaries matter: comments, content strings and nested functions
/// must not be rewritten as if they were URL tokens. Uncertain constructs are
/// isolated in the original stylesheet directory rather than guessed at.
/// </summary>
internal static class CssResourceRebaser
{
    internal readonly record struct Result(string? Text, bool PreservePageDirectories = false,
        string? Reason = null, bool HasImport = false, bool UsesVariables = false);

    internal static Result TryRebase(string root, string path, string css)
    {
        var sourceUrl = "/" + string.Join("/", Path.GetRelativePath(root, path)
            .Split(Path.DirectorySeparatorChar).Select(Uri.EscapeDataString));
        var sourceDirectory = sourceUrl[..(sourceUrl.LastIndexOf('/') + 1)];
        StringBuilder? output = null;
        var copied = 0;
        var functions = new Stack<bool>();
        var braces = 0;
        var brackets = 0;
        var customPropertyDepth = -1;
        var relativeCustomProperty = false;
        string? isolationReason = null;
        var hasImport = false;
        var usesVariables = false;

        // Unparseable tokens may hide a relative URL in a custom property.
        // Do not guess in that case. Recognizable at-rules, however, do not
        // require abandoning the scan merely because color variables exist.
        Result Unsupported(string reason = "unrecognized or unbalanced syntax") =>
            new(null, relativeCustomProperty || css.Contains("--", StringComparison.Ordinal),
                relativeCustomProperty ? "relative URL in CSS custom property" : reason,
                hasImport || css.Contains("@import", StringComparison.OrdinalIgnoreCase),
                usesVariables || css.Contains("var(", StringComparison.OrdinalIgnoreCase));

        for (var i = 0; i < css.Length;)
        {
            var ch = css[i];
            if (ch == '/' && i + 1 < css.Length && css[i + 1] == '*')
            {
                var end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) return Unsupported();
                i = end + 2;
                continue;
            }
            if (ch is '"' or '\'')
            {
                if (!ReadString(css, i, out var end, out var escaped)) return Unsupported();
                // image-set("a.png" 1x), image("a.png"), src("a.woff2").
                // A nested type("image/png") or an ordinary content string is not a URL.
                if (functions.TryPeek(out var urlString) && urlString &&
                    (escaped || !Rebase(i + 1, end - 1))) return Unsupported();
                i = end;
                continue;
            }
            // Escaped identifiers can spell url(), @import, etc. Do not attempt
            // to interpret them with a partial CSS grammar.
            if (ch == '\\') return Unsupported();
            if (ch == '@')
            {
                var start = ++i;
                while (i < css.Length && IsName(css[i])) i++;
                var rule = css.AsSpan(start, i - start);
                if (EqualsName(rule, "import"))
                {
                    hasImport = true;
                    isolationReason ??= "@import";
                }
                else if (EqualsName(rule, "namespace") || EqualsName(rule, "charset"))
                    isolationReason ??= "@" + rule.ToString();
                // Continue tokenizing to distinguish ordinary CSS variables
                // from relative URL tokens in custom-property declarations.
                continue;
            }
            if (IsName(ch))
            {
                var start = i++;
                while (i < css.Length && IsName(css[i])) i++;
                var name = css.AsSpan(start, i - start);
                if (braces > 0 && brackets == 0 && functions.Count == 0 &&
                    name.StartsWith("--", StringComparison.Ordinal) && FollowedByColon(css, i))
                    customPropertyDepth = braces;
                if (i == css.Length || css[i] != '(') continue;
                if (EqualsName(name, "var")) usesVariables = true;
                if (EqualsName(name, "url"))
                {
                    if (!ReadUrl(css, i + 1, out var from, out var to, out var end) ||
                        !Rebase(from, to)) return Unsupported();
                    i = end;
                    continue;
                }
                functions.Push(EqualsName(name, "image-set") || EqualsName(name, "-webkit-image-set") ||
                    EqualsName(name, "image") || EqualsName(name, "src"));
                i++;
                continue;
            }
            switch (ch)
            {
                case '(': functions.Push(false); break;
                case ')': if (!functions.TryPop(out _)) return Unsupported(); break;
                case '{': braces++; break;
                case '}':
                    if (--braces < 0) return Unsupported();
                    if (customPropertyDepth > braces) customPropertyDepth = -1;
                    break;
                case ';':
                    if (customPropertyDepth == braces && functions.Count == 0 && brackets == 0)
                        customPropertyDepth = -1;
                    break;
                case '[': brackets++; break;
                case ']': if (--brackets < 0) return Unsupported(); break;
            }
            i++;
        }
        if (braces != 0 || brackets != 0 || functions.Count != 0) return Unsupported();
        if (isolationReason is not null)
            return new Result(null, relativeCustomProperty, isolationReason, hasImport, usesVariables);
        if (output is null) return new Result(css, UsesVariables: usesVariables);
        return new Result(output.Append(css, copied, css.Length - copied).ToString(), UsesVariables: usesVariables);

        bool Rebase(int from, int to)
        {
            var value = css.AsSpan(from, to - from);
            if (value.IsEmpty) return true;
            // Whitespace inside a quoted URL can be interpreted differently by
            // the URL parser. Preserve the whole original sheet if uncertain.
            if (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1])) return false;
            foreach (var c in value)
                if (char.IsControl(c) || c == '\\') return false;
            if (value[0] is '/' or '#' || HasScheme(value)) return true;

            // Relative URLs in unregistered custom properties resolve where
            // var() is consumed, not where the variable was defined. A merged
            // sheet may change that base even if the declaring sheet is isolated.
            if (customPropertyDepth >= 0)
            {
                relativeCustomProperty = true;
                return false;
            }

            var prefix = value[0] == '?' ? sourceUrl : sourceDirectory;
            // The browser normalizes ../ segments, exactly as it did for the
            // original file. Keep query strings, fragments and percent escapes.
            while (value.StartsWith("./", StringComparison.Ordinal)) value = value[2..];
            output ??= new StringBuilder(css.Length + 128);
            output.Append(css, copied, from - copied).Append(prefix).Append(value);
            copied = to;
            return true;
        }
    }

    private static bool ReadUrl(string css, int i, out int from, out int to, out int end)
    {
        from = to = end = 0;
        while (i < css.Length && IsSpace(css[i])) i++;
        if (i == css.Length) return false;
        if (css[i] is '"' or '\'')
        {
            from = i + 1;
            if (!ReadString(css, i, out i, out var escaped) || escaped) return false;
            to = i - 1;
        }
        else
        {
            from = i;
            while (i < css.Length && css[i] != ')' && !IsSpace(css[i]))
            {
                if (css[i] is '\\' or '\'' or '"' or '(' || char.IsControl(css[i])) return false;
                // CSS comments in a URL have subtle tokenization rules.
                if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*') return false;
                i++;
            }
            to = i;
        }
        while (i < css.Length && IsSpace(css[i])) i++;
        if (i == css.Length || css[i] != ')') return false;
        end = i + 1;
        return true;
    }

    private static bool ReadString(string css, int start, out int end, out bool escaped)
    {
        var quote = css[start];
        escaped = false;
        for (var i = start + 1; i < css.Length; i++)
        {
            if (css[i] == quote) { end = i + 1; return true; }
            if (css[i] is '\n' or '\r' or '\f') break;
            if (css[i] != '\\') continue;
            escaped = true;
            if (++i == css.Length) break;
            if (css[i] == '\r' && i + 1 < css.Length && css[i + 1] == '\n') i++;
        }
        end = css.Length;
        return false;
    }

    private static bool FollowedByColon(string css, int i)
    {
        while (i < css.Length)
        {
            if (IsSpace(css[i])) { i++; continue; }
            if (css[i] == '/' && i + 1 < css.Length && css[i + 1] == '*')
            {
                var end = css.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0) return false;
                i = end + 2;
                continue;
            }
            return css[i] == ':';
        }
        return false;
    }

    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\r' or '\f';
    private static bool IsName(char c) => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' || c >= 128;
    private static bool EqualsName(ReadOnlySpan<char> name, string expected) =>
        name.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static bool HasScheme(ReadOnlySpan<char> value)
    {
        if (!char.IsAsciiLetter(value[0])) return false;
        for (var i = 1; i < value.Length; i++)
        {
            if (value[i] == ':') return true;
            if (!char.IsAsciiLetterOrDigit(value[i]) && value[i] is not ('+' or '-' or '.')) return false;
        }
        return false;
    }
}
