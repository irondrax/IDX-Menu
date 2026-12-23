using System.Security.Cryptography;
using System.Windows.Media.Imaging;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Services;

/// <summary>
/// The user's own Start icon. The picture is copied next to the settings, so the icon stays when the original file is
/// moved or deleted.
/// </summary>
public static class StartIconStore
{
    private const string Prefix = "start-icon-";
    private const long MaxBytes = 20 * 1024 * 1024;
    /// <summary>Larger pictures are scaled down when loading; the icon is at most 48 DIP.</summary>
    private const int MaxPixels = 256;

    public const string Extensions = "*.png;*.ico;*.jpg;*.jpeg;*.bmp;*.gif";

    /// <summary>Copies the picture and returns its file name; null if it is not a usable picture.</summary>
    public static string? Import(string path, string? directory = null)
    {
        directory ??= SettingsStore.DefaultDirectory;
        try
        {
            if (new FileInfo(path).Length > MaxBytes || Read(path) is null) return null;
            // The name depends on the content: another picture gets another name, and the bar notices the change.
            var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))[..12].ToLowerInvariant();
            var name = Prefix + hash + Path.GetExtension(path).ToLowerInvariant();
            Directory.CreateDirectory(directory);
            var target = Path.Combine(directory, name);
            if (!File.Exists(target)) File.Copy(path, target);
            return name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Deletes the copy; the file the user chose is left alone.</summary>
    public static void Remove(string? name, string? directory = null)
    {
        if (name is null || !name.StartsWith(Prefix, StringComparison.Ordinal)) return;
        try
        {
            File.Delete(Path.Combine(directory ?? SettingsStore.DefaultDirectory, Path.GetFileName(name)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A small picture is left behind that nobody uses.
        }
    }

    public static BitmapSource? Load(string? name, string? directory = null) =>
        string.IsNullOrEmpty(name) ? null : Read(Path.Combine(directory ?? SettingsStore.DefaultDirectory, Path.GetFileName(name)));

    private static BitmapSource? Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = new MemoryStream(File.ReadAllBytes(path));
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad);
            // Icon files hold several sizes: take the largest, in the best color depth.
            BitmapSource image = decoder.Frames.OrderByDescending(f => f.PixelWidth).ThenByDescending(f => f.Format.BitsPerPixel).First();
            var largest = Math.Max(image.PixelWidth, image.PixelHeight);
            if (largest > MaxPixels)
            {
                var scale = (double)MaxPixels / largest;
                image = new CachedBitmap(new TransformedBitmap(image, new System.Windows.Media.ScaleTransform(scale, scale)),
                    BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            }
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null; // damaged or not a picture at all: the decoders throw many different exceptions
        }
    }
}
