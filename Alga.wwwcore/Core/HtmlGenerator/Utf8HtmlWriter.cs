using System.Buffers;
using System.IO.Pipelines;
using System.Globalization;
using System.Text;

namespace Alga.wwwcore.Core.HtmlGenerator;

// Writes trusted markup and escapes dynamic values without intermediate strings.
internal readonly struct Utf8HtmlWriter(PipeWriter writer)
{
    private static readonly SearchValues<char> HtmlSpecial = SearchValues.Create("&<>\"'");

    public void Write(ReadOnlySpan<byte> bytes)
    {
        // Avoid asking a response pipe for one enormous contiguous segment.
        const int chunkSize = 16 * 1024;
        while (bytes.Length > chunkSize)
        {
            writer.Write(bytes[..chunkSize]);
            bytes = bytes[chunkSize..];
        }
        if (!bytes.IsEmpty) writer.Write(bytes);
    }

    public void Write(string? value)
    {
        if (!string.IsNullOrEmpty(value)) Write(value.AsSpan());
    }

    private void Write(scoped ReadOnlySpan<char> value)
    {
        // Large page models should not require a single large contiguous buffer.
        // Preserve surrogate pairs across boundaries (UTF-8 replacement behavior
        // for malformed UTF-16 stays the same as Encoding.UTF8).
        const int chunkChars = 4096;
        while (value.Length > chunkChars)
        {
            var length = chunkChars;
            if (char.IsHighSurrogate(value[length - 1]) && char.IsLowSurrogate(value[length])) length--;
            WriteChunk(value[..length]);
            value = value[length..];
        }
        WriteChunk(value);
    }

    private void WriteChunk(scoped ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return;
        int count = Encoding.UTF8.GetByteCount(value);
        int written = Encoding.UTF8.GetBytes(value, writer.GetSpan(count));
        writer.Advance(written);
    }

    public void Invariant(int value)
    {
        Span<char> buffer = stackalloc char[16];
        if (value.TryFormat(buffer, out var written, provider: CultureInfo.InvariantCulture))
            Write(buffer[..written]);
        else Write(value.ToString(CultureInfo.InvariantCulture));
    }

    public void Invariant(decimal value)
    {
        Span<char> buffer = stackalloc char[64];
        if (value.TryFormat(buffer, out var written, provider: CultureInfo.InvariantCulture))
            Write(buffer[..written]);
        else Write(value.ToString(CultureInfo.InvariantCulture));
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

    // Valid UTF-8 JSON supplied by the caller. Never copy a literal '<' into
    // the raw-text HTML script element, even for relaxed/custom JSON encoders.
    public void Json(ReadOnlySpan<byte> value)
    {
        while (true)
        {
            var index = value.IndexOf((byte)'<');
            if (index < 0) { Write(value); return; }
            Write(value[..index]);
            Write("\\u003C"u8);
            value = value[(index + 1)..];
        }
    }
}
