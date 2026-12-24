using System.Windows;
using System.Windows.Controls;
using IdxMenu.App.Localization;
using IdxMenu.Platform.Shell;

namespace IdxMenu.App.Views.Bar;

/// <summary>The symbols of the system in the notification area.</summary>
public enum SystemSymbol
{
    None,
    Network,
    Volume,
    Battery,
    Clock,
}

/// <summary>
/// The context menu Windows 11 has for a symbol of the system: <c>bar:SystemMenu.For="Volume"</c>. Entries and
/// targets are those of its SystemTray.dll, without the troubleshooters.
/// </summary>
public static class SystemMenu
{
    public static readonly DependencyProperty ForProperty = DependencyProperty.RegisterAttached(
        "For", typeof(SystemSymbol), typeof(SystemMenu), new PropertyMetadata(SystemSymbol.None, OnForChanged));

    public static SystemSymbol GetFor(DependencyObject d) => (SystemSymbol)d.GetValue(ForProperty);
    public static void SetFor(DependencyObject d, SystemSymbol value) => d.SetValue(ForProperty, value);

    internal static IReadOnlyList<(string Text, string Glyph, string Target)> Entries(SystemSymbol symbol) => symbol switch
    {
        SystemSymbol.Network => [("SysMenu_NetworkSettings", "\uE774", "ms-settings:network")],
        SystemSymbol.Volume =>
        [
            ("SysMenu_VolumeMixer", "\uE9E9", "ms-settings:apps-volume"),
            ("SysMenu_SoundSettings", "\uE767", "ms-settings:sound"),
        ],
        SystemSymbol.Battery => [("SysMenu_PowerSettings", "\uE7E8", "ms-settings:powersleep")],
        SystemSymbol.Clock =>
        [
            ("SysMenu_DateSettings", "\uE787", "ms-settings:dateandtime"),
            ("SysMenu_NotificationSettings", "\uEA8F", "ms-settings:notifications"),
        ],
        _ => [],
    };

    private static void OnForChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        var menu = new ContextMenu();
        foreach (var (text, glyph, target) in Entries((SystemSymbol)e.NewValue))
        {
            var item = new MenuItem { Icon = glyph };
            item.SetBinding(HeaderedItemsControl.HeaderProperty, new System.Windows.Data.Binding($"[{text}]") { Source = LocalizationSource.Instance });
            item.Click += (_, _) => Launcher.Launch(target);
            menu.Items.Add(item);
        }
        element.ContextMenu = menu.Items.Count > 0 ? menu : null;
    }
}
