namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>Notification area icons of Windows itself that the IDX bar shows as its own status symbols.</summary>
public static class SystemTrayIcons
{
    private static readonly HashSet<Guid> StatusIcons =
    [
        new("7820ae73-23e3-4229-82c1-e41cb67d5b9c"), // volume
        new("7820ae74-23e3-4229-82c1-e41cb67d5b9c"), // network
        new("7820ae75-23e3-4229-82c1-e41cb67d5b9c"), // power / battery
    ];

    /// <summary>True for the volume, network and battery icon of Windows; icons of other apps never match.</summary>
    public static bool IsStatusIcon(Guid id) => StatusIcons.Contains(id);
}
