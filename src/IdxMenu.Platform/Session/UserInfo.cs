using System.Security.Principal;
using Microsoft.Win32;
using IdxMenu.Platform.Interop;

namespace IdxMenu.Platform.Session;

/// <summary>Display name and account picture of the signed in user.</summary>
public static class UserInfo
{
    public static string DisplayName
    {
        get
        {
            try
            {
                uint size = 0;
                NativeMethods.GetUserNameEx(NativeMethods.NameDisplay, null, ref size);
                if (size > 0)
                {
                    var buffer = new char[size];
                    if (NativeMethods.GetUserNameEx(NativeMethods.NameDisplay, buffer, ref size))
                    {
                        var name = new string(buffer, 0, (int)size).TrimEnd('\0');
                        if (!string.IsNullOrWhiteSpace(name)) return name;
                    }
                }
            }
            catch (DllNotFoundException) { }
            return Environment.UserName;
        }
    }

    /// <summary>Path of the account picture (largest available), or null.</summary>
    public static string? PicturePath
    {
        get
        {
            try
            {
                var sid = WindowsIdentity.GetCurrent().User?.Value;
                if (sid is not null)
                {
                    using var key = Registry.LocalMachine.OpenSubKey(
                        $@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\{sid}");
                    foreach (var name in new[] { "Image448", "Image240", "Image208", "Image192", "Image96" })
                    {
                        if (key?.GetValue(name) is string path && File.Exists(path)) return path;
                    }
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
            }

            var fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Microsoft\User Account Pictures\user-192.png");
            return File.Exists(fallback) ? fallback : null;
        }
    }
}
