using System.Text.Json;
using System.Text.Json.Serialization;
using Shpargalka.Core.Keys;
using Shpargalka.Core.Model;

namespace Shpargalka.Core.Storage;

internal static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(), new BindingConverter() },
    };

    /// <summary>Записує у тимчасовий файл і замінює ним цільовий.</summary>
    public static void WriteAtomic(string path, string text)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, text);
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Біндінг з невідомою клавішею читається як null і потім відкидається.</summary>
    private sealed class BindingConverter : JsonConverter<Binding?>
    {
        public override bool HandleNull => true;

        public override Binding? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null) return null;
            using var doc = JsonDocument.ParseValue(ref reader);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!root.TryGetProperty("Combo", out var c) || c.ValueKind != JsonValueKind.String) return null;
            if (!KeyCombo.TryParse(c.GetString(), out var combo)) return null;
            var mode = HotkeyMode.Hold;
            if (root.TryGetProperty("Mode", out var m) && m.ValueKind == JsonValueKind.String
                && Enum.TryParse<HotkeyMode>(m.GetString(), true, out var parsed)) mode = parsed;
            return new Binding(combo, mode);
        }

        public override void Write(Utf8JsonWriter writer, Binding? value, JsonSerializerOptions options)
        {
            if (value is null) { writer.WriteNullValue(); return; }
            writer.WriteStartObject();
            writer.WriteString("Combo", value.Combo.ToString());
            writer.WriteString("Mode", value.Mode.ToString());
            writer.WriteEndObject();
        }
    }
}
