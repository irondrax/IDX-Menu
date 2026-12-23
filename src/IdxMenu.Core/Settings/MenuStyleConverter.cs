using System.Text.Json;
using System.Text.Json.Serialization;
using IdxMenu.Core.Models;

namespace IdxMenu.Core.Settings;

/// <summary>
/// Reads menu styles that no longer exist (Windows 10, KDE Dashboard; removed in 0.4.1) as the closest remaining
/// one. Without this, one unknown name would make the whole settings file unreadable.
/// </summary>
public sealed class MenuStyleConverter : JsonConverter<MenuStyle>
{
    public override MenuStyle Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            reader.Skip();
            return MenuStyle.Modern;
        }
        var name = reader.GetString();
        if (string.Equals(name, "Dashboard", StringComparison.OrdinalIgnoreCase)) return MenuStyle.Kickoff;
        return Enum.TryParse<MenuStyle>(name, ignoreCase: true, out var style) && Enum.IsDefined(style) ? style : MenuStyle.Modern;
    }

    public override void Write(Utf8JsonWriter writer, MenuStyle value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
