namespace IdxMenu.Core.Models;

/// <summary>Well known places/system links shown in the side columns and footers of the menu styles.</summary>
public enum QuickLinkKind
{
    Home,
    Documents,
    Downloads,
    Pictures,
    Music,
    Videos,
    ThisPC,
    Network,
    RecycleBin,
    Explorer,
    Settings,
    ControlPanel,
    DevicesAndPrinters,
    TaskManager,
    Run,
}

public sealed class QuickLinkSetting
{
    public QuickLinkKind Kind { get; set; }
    public bool Visible { get; set; } = true;
}

public static class QuickLinks
{
    /// <summary>Shell target used to open a quick link.</summary>
    public static string Target(QuickLinkKind kind) => kind switch
    {
        QuickLinkKind.Home => "shell:UsersFilesFolder",
        QuickLinkKind.Documents => "shell:Personal",
        QuickLinkKind.Downloads => "shell:Downloads",
        QuickLinkKind.Pictures => "shell:My Pictures",
        QuickLinkKind.Music => "shell:My Music",
        QuickLinkKind.Videos => "shell:My Video",
        QuickLinkKind.ThisPC => "shell:MyComputerFolder",
        QuickLinkKind.Network => "shell:NetworkPlacesFolder",
        QuickLinkKind.RecycleBin => "shell:RecycleBinFolder",
        QuickLinkKind.Explorer => "explorer.exe",
        QuickLinkKind.Settings => "ms-settings:",
        QuickLinkKind.ControlPanel => "shell:ControlPanelFolder",
        QuickLinkKind.DevicesAndPrinters => "ms-settings:printers",
        QuickLinkKind.TaskManager => "taskmgr.exe",
        QuickLinkKind.Run => "shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}",
        _ => "explorer.exe",
    };

    /// <summary>Segoe Fluent Icons glyph for a quick link.</summary>
    public static string Glyph(QuickLinkKind kind) => kind switch
    {
        QuickLinkKind.Home => "",
        QuickLinkKind.Documents => "",
        QuickLinkKind.Downloads => "",
        QuickLinkKind.Pictures => "",
        QuickLinkKind.Music => "",
        QuickLinkKind.Videos => "",
        QuickLinkKind.ThisPC => "",
        QuickLinkKind.Network => "",
        QuickLinkKind.RecycleBin => "",
        QuickLinkKind.Explorer => "",
        QuickLinkKind.Settings => "",
        QuickLinkKind.ControlPanel => "",
        QuickLinkKind.DevicesAndPrinters => "",
        QuickLinkKind.TaskManager => "",
        QuickLinkKind.Run => "",
        _ => "",
    };

    public static List<QuickLinkSetting> Defaults() =>
    [
        new() { Kind = QuickLinkKind.Home, Visible = false },
        new() { Kind = QuickLinkKind.Documents },
        new() { Kind = QuickLinkKind.Downloads },
        new() { Kind = QuickLinkKind.Pictures },
        new() { Kind = QuickLinkKind.Music, Visible = false },
        new() { Kind = QuickLinkKind.Videos, Visible = false },
        new() { Kind = QuickLinkKind.ThisPC },
        new() { Kind = QuickLinkKind.Network, Visible = false },
        new() { Kind = QuickLinkKind.RecycleBin, Visible = false },
        new() { Kind = QuickLinkKind.Explorer },
        new() { Kind = QuickLinkKind.Settings },
        new() { Kind = QuickLinkKind.ControlPanel, Visible = false },
        new() { Kind = QuickLinkKind.DevicesAndPrinters, Visible = false },
        new() { Kind = QuickLinkKind.TaskManager, Visible = false },
        new() { Kind = QuickLinkKind.Run, Visible = false },
    ];
}
