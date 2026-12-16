using System.Buffers;
using System.IO.Pipelines;
using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator;

// Writes trusted markup and escapes dynamic values without intermediate strings.
internal readonly struct Utf8HtmlWriter(PipeWriter writer)
{
    private static readonly SearchValues<char> HtmlSpecial = SearchValues.Create("&<>\"'");

    public void Write(ReadOnlySpan<byte> bytes) => writer.Write(bytes);

    public void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value)) Write(value.AsSpan());
    }

    private void Write(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return;
        int count = Encoding.UTF8.GetByteCount(value);
        int written = Encoding.UTF8.GetBytes(value, writer.GetSpan(count));
        writer.Advance(written);
    }

    public void Html(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        var remaining = value.AsSpan();
        while (true)
        {
            int index = remaining.IndexOfAny(HtmlSpecial);
            if (index < 0) { Write(remaining); return; }
            Write(remaining[..index]);
            switch (remaining[index])
            {
                case '&': Write("&amp;"u8); break;
                case '<': Write("&lt;"u8); break;
                case '>': Write("&gt;"u8); break;
                case '"': Write("&quot;"u8); break;
                case '\'': Write("&#39;"u8); break;
            }
            remaining = remaining[(index + 1)..];
        }
    }

    // Input must be valid JSON. Escaping '<' prevents closing the script element,
    // including mixed-case closing tags, without changing the parsed JSON value.
    public void Json(string value)
    {
        var remaining = value.AsSpan();
        while (true)
        {
            int index = remaining.IndexOf('<');
            if (index < 0) { Write(remaining); return; }
            Write(remaining[..index]);
            Write("\\u003C"u8);
            remaining = remaining[(index + 1)..];
        }
    }
}
