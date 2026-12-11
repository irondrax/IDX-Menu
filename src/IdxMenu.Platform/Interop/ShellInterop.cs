using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace IdxMenu.Platform.Interop;

/// <summary>Shell COM interfaces (classic built-in COM interop; only used on STA worker threads).</summary>
internal static class ShellIids
{
    public static readonly Guid IShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");
    public static readonly Guid IShellItem2 = new("7e9fb0d3-919f-4307-ab2e-9b1860310c93");
    public static readonly Guid IShellItemImageFactory = new("bcc18b79-ba16-442f-80c4-8a59c30c463b");
    public static readonly Guid IEnumShellItems = new("70629033-e363-4a28-a567-0db78006e6d7");
    public static readonly Guid BHID_EnumItems = new("94f60519-2850-4924-aa5a-d15e84868039");
    public static readonly Guid CLSID_ShellLink = new("00021401-0000-0000-C000-000000000046");
}

internal enum SIGDN : uint
{
    NORMALDISPLAY = 0x00000000,
    PARENTRELATIVEPARSING = 0x80018001,
    DESKTOPABSOLUTEPARSING = 0x80028000,
    FILESYSPATH = 0x80058000,
}

[Flags]
internal enum SIIGBF
{
    RESIZETOFIT = 0x00,
    BIGGERSIZEOK = 0x01,
    MEMORYONLY = 0x02,
    ICONONLY = 0x04,
    THUMBNAILONLY = 0x08,
    INCACHEONLY = 0x10,
    SCALEUP = 0x100,
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct PROPERTYKEY
{
    public Guid fmtid;
    public uint pid;

    public PROPERTYKEY(Guid fmtid, uint pid)
    {
        this.fmtid = fmtid;
        this.pid = pid;
    }

    /// <summary>System.Link.TargetParsingPath – target of a shortcut inside shell:AppsFolder.</summary>
    public static readonly PROPERTYKEY LinkTargetParsingPath = new(new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), 2);

    /// <summary>System.AppUserModel.ID.</summary>
    public static readonly PROPERTYKEY AppUserModelId = new(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
}

[StructLayout(LayoutKind.Sequential)]
internal struct SIZE
{
    public int cx;
    public int cy;
}

[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem
{
    void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    void GetParent(out IShellItem ppsi);
    void GetDisplayName(SIGDN sigdnName, out IntPtr ppszName);
    void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
    void Compare(IShellItem psi, uint hint, out int piOrder);
}

[ComImport, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem2
{
    // IShellItem
    void BindToHandler(IntPtr pbc, [MarshalAs(UnmanagedType.LPStruct)] Guid bhid, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out object ppv);
    void GetParent(out IShellItem ppsi);
    void GetDisplayName(SIGDN sigdnName, out IntPtr ppszName);
    void GetAttributes(uint sfgaoMask, out uint psfgaoAttribs);
    void Compare(IShellItem psi, uint hint, out int piOrder);

    // IShellItem2
    void GetPropertyStore(int flags, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetPropertyStoreWithCreateObject(int flags, IntPtr punkCreateObject, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetPropertyStoreForKeys(IntPtr rgKeys, uint cKeys, int flags, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void GetPropertyDescriptionList(ref PROPERTYKEY keyType, [MarshalAs(UnmanagedType.LPStruct)] Guid riid, out IntPtr ppv);
    void Update(IntPtr pbc);
    void GetProperty(ref PROPERTYKEY key, IntPtr ppropvar);
    void GetCLSID(ref PROPERTYKEY key, out Guid pclsid);
    void GetFileTime(ref PROPERTYKEY key, out FILETIME pft);
    void GetInt32(ref PROPERTYKEY key, out int pi);
    [PreserveSig]
    int GetString(ref PROPERTYKEY key, out IntPtr ppsz);
}

[ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumShellItems
{
    [PreserveSig]
    int Next(uint celt, [MarshalAs(UnmanagedType.Interface)] out IShellItem? rgelt, out uint pceltFetched);
    void Skip(uint celt);
    void Reset();
    void Clone(out IEnumShellItems ppenum);
}

[ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItemImageFactory
{
    [PreserveSig]
    int GetImage(SIZE size, SIIGBF flags, out IntPtr phbm);
}

[ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellLinkW
{
    void GetPath([Out, MarshalAs(UnmanagedType.LPArray)] char[] pszFile, int cch, IntPtr pfd, uint fFlags);
    void GetIDList(out IntPtr ppidl);
    void SetIDList(IntPtr pidl);
    void GetDescription([Out, MarshalAs(UnmanagedType.LPArray)] char[] pszName, int cch);
    void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
    void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPArray)] char[] pszDir, int cch);
    void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
    void GetArguments([Out, MarshalAs(UnmanagedType.LPArray)] char[] pszArgs, int cch);
    void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
    void GetHotkey(out short pwHotkey);
    void SetHotkey(short wHotkey);
    void GetShowCmd(out int piShowCmd);
    void SetShowCmd(int iShowCmd);
    void GetIconLocation([Out, MarshalAs(UnmanagedType.LPArray)] char[] pszIconPath, int cch, out int piIcon);
    void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
    void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
    void Resolve(IntPtr hwnd, uint fFlags);
    void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
}

/// <summary>Helpers around the shell COM interfaces.</summary>
internal static class ShellApi
{
    public static IShellItem? CreateItem(string parsingName)
    {
        try
        {
            NativeMethods.SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ShellIids.IShellItem, out var obj);
            return (IShellItem)obj;
        }
        catch (Exception ex) when (ex is COMException or FileNotFoundException or ArgumentException or UnauthorizedAccessException or InvalidCastException)
        {
            return null;
        }
    }

    public static string? GetDisplayName(IShellItem item, SIGDN kind)
    {
        try
        {
            item.GetDisplayName(kind, out var ptr);
            try { return Marshal.PtrToStringUni(ptr); }
            finally { Marshal.FreeCoTaskMem(ptr); }
        }
        catch (COMException)
        {
            return null;
        }
    }

    public static string? GetString(IShellItem item, PROPERTYKEY key)
    {
        if (item is not IShellItem2 item2) return null;
        try
        {
            if (item2.GetString(ref key, out var ptr) != 0 || ptr == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(ptr); }
            finally { Marshal.FreeCoTaskMem(ptr); }
        }
        catch (COMException)
        {
            return null;
        }
    }

    public static IEnumerable<IShellItem> EnumerateChildren(IShellItem folder)
    {
        folder.BindToHandler(IntPtr.Zero, ShellIids.BHID_EnumItems, ShellIids.IEnumShellItems, out var obj);
        var enumerator = (IEnumShellItems)obj;
        try
        {
            while (enumerator.Next(1, out var child, out var fetched) == 0 && fetched == 1 && child is not null)
                yield return child;
        }
        finally
        {
            Marshal.ReleaseComObject(enumerator);
        }
    }

    /// <summary>Resolved data of a .lnk file.</summary>
    public readonly record struct LinkInfo(string? TargetPath, string? Arguments, string? Description);

    public static LinkInfo? ReadShortcut(string lnkPath)
    {
        object? obj = null;
        try
        {
            var type = Type.GetTypeFromCLSID(ShellIids.CLSID_ShellLink, throwOnError: true)!;
            obj = Activator.CreateInstance(type)!;
            ((IPersistFile)obj).Load(lnkPath, 0 /* STGM_READ */);
            var link = (IShellLinkW)obj;
            var buffer = new char[1024];
            link.GetPath(buffer, buffer.Length, IntPtr.Zero, 0x4 /* SLGP_RAWPATH */);
            var target = ToString(buffer);
            Array.Clear(buffer);
            link.GetArguments(buffer, buffer.Length);
            var args = ToString(buffer);
            Array.Clear(buffer);
            link.GetDescription(buffer, buffer.Length);
            var description = ToString(buffer);
            if (!string.IsNullOrEmpty(target)) target = Environment.ExpandEnvironmentVariables(target);
            return new LinkInfo(NullIfEmpty(target), NullIfEmpty(args), NullIfEmpty(description));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or FileNotFoundException or IOException)
        {
            return null;
        }
        finally
        {
            if (obj is not null) Marshal.ReleaseComObject(obj);
        }
    }

    private static string ToString(char[] buffer)
    {
        var end = Array.IndexOf(buffer, '\0');
        return new string(buffer, 0, end < 0 ? buffer.Length : end);
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
