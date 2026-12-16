using System.Buffers;
using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

namespace Alga.wwwcore.Helpers;

/// <summary>
/// JSON/Schema.org builder with an explicit, reflection-free value contract.
/// Custom DTOs use the overloads accepting source-generated JsonTypeInfo.
/// </summary>
public class JsonBuilder
{
    // Keep the protected field for existing subclasses.
    protected readonly Dictionary<string, object?> _properties = new();

    public JsonBuilder Add(string key, object? value)
    {
        if (!string.IsNullOrEmpty(key) && value is not null)
            _properties[key] = value is JsonElement element ? element.Clone() : value;
        return this;
    }

    /// <summary>Serialize a custom DTO with metadata supplied by the caller.</summary>
    public JsonBuilder Add<T>(string key, T value, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        if (!string.IsNullOrEmpty(key) && value is not null)
            _properties[key] = JsonSerializer.SerializeToNode(value, typeInfo);
        return this;
    }

    public JsonBuilder AddBool(string key, bool? value)
    {
        if (value.HasValue) _properties[key] = value.Value;
        return this;
    }

    public JsonBuilder AddDecimal(string key, decimal? value)
    {
        if (value.HasValue) _properties[key] = value.Value;
        return this;
    }

    public JsonBuilder AddString(string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) _properties[key] = value;
        return this;
    }

    public JsonBuilder AddInt(string key, int? value)
    {
        if (value.HasValue) _properties[key] = value.Value;
        return this;
    }

    public JsonBuilder AddNested(string key, Action<JsonBuilder> buildAction)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        var builder = new JsonBuilder();
        buildAction(builder);
        _properties[key] = builder.BuildJsonObject();
        return this;
    }

    public JsonBuilder AddArray(string key, params object?[] items)
    {
        if (string.IsNullOrEmpty(key)) return this;
        var array = new JsonArray();
        foreach (var item in items) array.Add(ToNode(item));
        _properties[key] = array;
        return this;
    }

    public JsonBuilder AddArrayFrom<T>(string key, IEnumerable<T?> source)
    {
        if (string.IsNullOrEmpty(key)) return this;
        var array = new JsonArray();
        foreach (var item in source) array.Add(ToNode(item));
        _properties[key] = array;
        return this;
    }

    public JsonBuilder AddArrayFrom<T>(string key, IEnumerable<T> source, JsonTypeInfo<T> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);
        if (string.IsNullOrEmpty(key)) return this;
        var array = new JsonArray();
        foreach (var item in source) array.Add(JsonSerializer.SerializeToNode(item, typeInfo));
        _properties[key] = array;
        return this;
    }

    public JsonBuilder AddDictionary(IDictionary<string, object?> dict)
    {
        foreach (var (key, value) in dict)
            if (!string.IsNullOrEmpty(key))
                _properties[key] = value is JsonElement element ? element.Clone() : value;
        return this;
    }

    public JsonBuilder AddDate(string key, DateTime date)
        => Add(key, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    public JsonBuilder AddDateTime(string key, DateTime dateTime)
        => Add(key, dateTime.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    public JsonObject BuildJsonObject()
    {
        var result = new JsonObject();
        foreach (var (key, value) in _properties)
            result[key] = ToNode(value);
        return result;
    }

    /// <summary>
    /// Writes directly to a caller-owned writer, without building or cloning a
    /// second JsonObject. The caller decides when to flush.
    /// </summary>
    public void WriteTo(Utf8JsonWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteStartObject();
        foreach (var (key, value) in _properties)
        {
            writer.WritePropertyName(key);
            WriteValue(writer, value);
        }
        writer.WriteEndObject();
    }

    public string ToJson(bool indented = true)
        => Encoding.UTF8.GetString(BuildJsonBuffer(indented).WrittenSpan);

    /// <summary>Compact UTF-8 output suitable for Root.WriteHtmlUtf8.</summary>
    public byte[] ToUtf8Json(bool indented = false) => BuildJsonBuffer(indented).WrittenSpan.ToArray();

    private ArrayBufferWriter<byte> BuildJsonBuffer(bool indented)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = indented });
        WriteTo(writer);
        writer.Flush();
        return buffer;
    }

    public override string ToString() => ToJson();

    // All of these overloads have a statically known type; none needs runtime
    // contract discovery for object. JsonNode is supplied by the caller or by
    // the explicit source-generated DTO overload.
    private static void WriteValue(Utf8JsonWriter w, object? value)
    {
        switch (value)
        {
            case null: w.WriteNullValue(); return;
            case JsonNode node: node.WriteTo(w); return;
            case JsonElement element: element.WriteTo(w); return;
            case string text: w.WriteStringValue(text); return;
            case char character: w.WriteStringValue(character.ToString()); return;
            case bool flag: w.WriteBooleanValue(flag); return;
            case byte n: w.WriteNumberValue((int)n); return;
            case sbyte n: w.WriteNumberValue((int)n); return;
            case short n: w.WriteNumberValue((int)n); return;
            case ushort n: w.WriteNumberValue((int)n); return;
            case int n: w.WriteNumberValue(n); return;
            case uint n: w.WriteNumberValue(n); return;
            case long n: w.WriteNumberValue(n); return;
            case ulong n: w.WriteNumberValue(n); return;
            case float n: w.WriteNumberValue(n); return;
            case double n: w.WriteNumberValue(n); return;
            case decimal n: w.WriteNumberValue(n); return;
            case Enum n: w.WriteNumberValue(Convert.ToDecimal(n, CultureInfo.InvariantCulture)); return;
            case DateTime date: w.WriteStringValue(date); return;
            case DateTimeOffset date: w.WriteStringValue(date); return;
            case Guid guid: w.WriteStringValue(guid); return;
            case DateOnly date: w.WriteStringValue(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); return;
            case TimeOnly time: w.WriteStringValue(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture)); return;
            case TimeSpan time: w.WriteStringValue(time.ToString("c", CultureInfo.InvariantCulture)); return;
            case Uri uri: w.WriteStringValue(uri.OriginalString); return;
            case byte[] bytes: w.WriteBase64StringValue(bytes); return;
            case ReadOnlyMemory<byte> bytes: w.WriteBase64StringValue(bytes.Span); return;
            case Memory<byte> bytes: w.WriteBase64StringValue(bytes.Span); return;
            case IDictionary dict:
                w.WriteStartObject();
                foreach (DictionaryEntry item in dict)
                {
                    if (item.Key is not string key)
                        throw new NotSupportedException("JSON dictionary keys must be strings. Supply JsonTypeInfo for other key types.");
                    w.WritePropertyName(key);
                    WriteValue(w, item.Value);
                }
                w.WriteEndObject();
                return;
            case IReadOnlyDictionary<string, object?> dict:
                w.WriteStartObject();
                foreach (var (key, item) in dict)
                {
                    w.WritePropertyName(key);
                    WriteValue(w, item);
                }
                w.WriteEndObject();
                return;
            case IEnumerable items:
                // JsonWriter's max depth also bounds nested/cyclic collections.
                w.WriteStartArray();
                foreach (var item in items) WriteValue(w, item);
                w.WriteEndArray();
                return;
            default:
                throw Unsupported(value);
        }
    }

    // JsonObject-returning API still yields independent nodes. Primitive
    // overloads avoid constructing a serializer contract; complex collection
    // values use the same WriteValue pipeline and are parsed once.
    private static JsonNode? ToNode(object? value)
    {
        switch (value)
        {
            case null: return null;
            case JsonNode node: return node.DeepClone();
            case JsonElement element: return JsonNode.Parse(element.GetRawText());
            case string text: return JsonValue.Create(text);
            case char character: return JsonValue.Create(character.ToString());
            case bool flag: return JsonValue.Create(flag);
            case byte n: return JsonValue.Create((int)n);
            case sbyte n: return JsonValue.Create((int)n);
            case short n: return JsonValue.Create((int)n);
            case ushort n: return JsonValue.Create((int)n);
            case int n: return JsonValue.Create(n);
            case uint n: return JsonValue.Create(n);
            case long n: return JsonValue.Create(n);
            case ulong n: return JsonValue.Create(n);
            case float n: return JsonValue.Create(n);
            case double n: return JsonValue.Create(n);
            case decimal n: return JsonValue.Create(n);
            case Enum n: return JsonValue.Create(Convert.ToDecimal(n, CultureInfo.InvariantCulture));
            case DateTime date: return JsonValue.Create(date);
            case DateTimeOffset date: return JsonValue.Create(date);
            case Guid guid: return JsonValue.Create(guid);
            case DateOnly date: return JsonValue.Create(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            case TimeOnly time: return JsonValue.Create(time.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture));
            case TimeSpan time: return JsonValue.Create(time.ToString("c", CultureInfo.InvariantCulture));
            case Uri uri: return JsonValue.Create(uri.OriginalString);
            case byte[] bytes: return JsonValue.Create(Convert.ToBase64String(bytes));
            case ReadOnlyMemory<byte> bytes: return JsonValue.Create(Convert.ToBase64String(bytes.Span));
            case Memory<byte> bytes: return JsonValue.Create(Convert.ToBase64String(bytes.Span));
            default:
                var buffer = new ArrayBufferWriter<byte>(128);
                using (var writer = new Utf8JsonWriter(buffer))
                {
                    WriteValue(writer, value);
                    writer.Flush();
                }
                return JsonNode.Parse(buffer.WrittenSpan);
        }
    }

    private static NotSupportedException Unsupported(object value)
        => new($"Type '{value.GetType().FullName}' has no implicit JSON mapping. Use Add(key, value, sourceGeneratedJsonTypeInfo), or supply a JsonNode.");
}
