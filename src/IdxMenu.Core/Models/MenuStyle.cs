namespace IdxMenu.Core.Models;

/// <summary>Available start menu layouts.</summary>
public enum MenuStyle
{
    /// <summary>The current Windows 11 start menu: one scrolling page, all apps as categories, grid or list.</summary>
    Windows11Current,
    /// <summary>Improved Windows 11 layout: pinned grid with pages and folders, all apps, recommended.</summary>
    Modern,
    /// <summary>Windows 10 layout: app list plus resizable live-tile-like groups.</summary>
    Windows10,
    /// <summary>Classic Windows 7 two column layout.</summary>
    Windows7,
    /// <summary>KDE Plasma Kickoff: category sidebar, favorites, places.</summary>
    Kickoff,
    /// <summary>KDE Plasma Application Dashboard: full screen launcher.</summary>
    Dashboard,
}

public enum ThemeMode { System, Light, Dark }

/// <summary>Background material of the menu window.</summary>
public enum BackdropKind
{
    /// <summary>Windows 11 acrylic (blurred, tinted) – like the real start menu.</summary>
    Acrylic,
    /// <summary>Windows 11 Mica (wallpaper tinted).</summary>
    Mica,
    /// <summary>Classic blur-behind (works with any tint and transparency).</summary>
    Blur,
    /// <summary>No transparency at all.</summary>
    Solid,
    /// <summary>Clear glass: strong blur, very light tint, light edges and a soft sheen.</summary>
    Glass,
}

/// <summary>Horizontal placement of the menu relative to the taskbar.</summary>
public enum MenuPlacement { FollowTaskbar, Left, Center }

/// <summary>Which modifier (held together with the Win key) opens the original Windows start menu.</summary>
public enum OriginalMenuModifier { Shift, Control, None }

/// <summary>Size of a Windows 10 style tile.</summary>
public enum TileSize { Small, Medium, Wide, Large }

/// <summary>Taskbar effect, applied per desktop state.</summary>
public enum TaskbarEffect { Default, Clear, Blur, Acrylic, Opaque }

/// <summary>How the "All" section of the current Windows 11 style shows the apps.</summary>
public enum AllAppsView { Category, Grid, List }
