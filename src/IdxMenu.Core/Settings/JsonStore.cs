using System.Text.Json;
using System.Text.Json.Serialization;

namespace IdxMenu.Core.Settings;

/// <summary>Small helper to load/save JSON files atomically and robustly.</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new MenuStyleConverter(), new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Loads <paramref name="path"/>. Returns null if the file does not exist. A corrupt file is
    /// moved aside (*.corrupt) so the user's data is not silently lost, and null is returned.
    /// </summary>
    public static T? Load<T>(string path) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            try { File.Copy(path, path + ".corrupt", overwrite: true); } catch (IOException) { }
            return null;
        }
    }

    /// <summary>Writes to a temp file first and then replaces the target, so a crash never leaves half a file.</summary>
    public static void Save<T>(string path, T value)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
        {
            JsonSerializer.Serialize(stream, value, Options);
        }
        File.Move(tmp, path, overwrite: true);
    }
}
