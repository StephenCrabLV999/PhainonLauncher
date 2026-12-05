using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace System.Web.Script.Serialization
{
    // Preserve the legacy JSON value shapes (Int32, dictionaries and object arrays)
    // while running the existing data algorithms on modern .NET.
    internal sealed class JavaScriptSerializer
    {
        public int MaxJsonLength { get; set; } = 32 * 1024 * 1024;
        private static readonly JsonSerializerOptions Options = CreateOptions();
        private static JsonSerializerOptions CreateOptions()
        {
            var options = new JsonSerializerOptions { IncludeFields = true,
                PropertyNameCaseInsensitive = true, MaxDepth = 128 };
            options.Converters.Add(new LegacyObjectConverter());
            return options;
        }
        public string Serialize(object value) { return JsonSerializer.Serialize(value, Options); }
        public T Deserialize<T>(string value)
        {
            if (value.Length > MaxJsonLength) throw new FormatException("JSON 文件过大。");
            return JsonSerializer.Deserialize<T>(value, Options);
        }
        public object DeserializeObject(string value) { return Deserialize<object>(value); }
        private sealed class LegacyObjectConverter : JsonConverter<object>
        {
            public override object Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                using var document = JsonDocument.ParseValue(ref reader);
                return Convert(document.RootElement);
            }
            private static object Convert(JsonElement element)
            {
                switch (element.ValueKind)
                {
                    case JsonValueKind.Object:
                        var map = new Dictionary<string, object>();
                        foreach (var property in element.EnumerateObject()) map[property.Name] = Convert(property.Value);
                        return map;
                    case JsonValueKind.Array:
                        var list = new List<object>();
                        foreach (var item in element.EnumerateArray()) list.Add(Convert(item));
                        return list.ToArray();
                    case JsonValueKind.String: return element.GetString();
                    case JsonValueKind.True: return true;
                    case JsonValueKind.False: return false;
                    case JsonValueKind.Number:
                        if (element.TryGetInt32(out int integer)) return integer;
                        if (element.TryGetInt64(out long large)) return large;
                        return element.GetDouble();
                    default: return null;
                }
            }
            public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
            {
                if (value == null) writer.WriteNullValue();
                else JsonSerializer.Serialize(writer, value, value.GetType(), options);
            }
        }
    }
}
