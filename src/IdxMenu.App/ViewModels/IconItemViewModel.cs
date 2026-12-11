using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace IdxMenu.App.ViewModels;

/// <summary>
/// Base for everything that shows a shell icon. Icons are loaded lazily on first access – with UI
/// virtualization only visible items ever load an icon, which keeps memory low.
/// </summary>
public abstract class IconItemViewModel(StartMenuViewModel menu) : ObservableObject
{
    private sealed class Slot
    {
        public ImageSource? Image;
        public bool Requested;
    }

    private readonly Slot[] _slots = [new(), new(), new()];

    protected StartMenuViewModel Menu { get; } = menu;

    /// <summary>Shell parsing name used to load the icon (null = no icon, use <see cref="Glyph"/>).</summary>
    protected abstract string? IconSource { get; }

    /// <summary>Fallback glyph (Segoe Fluent Icons) when there is no shell icon.</summary>
    public virtual string Glyph => "";

    public bool HasIconSource => IconSource is not null;

    public ImageSource? SmallIcon => GetIcon(0, Menu.SmallIconPixels, nameof(SmallIcon));
    public ImageSource? LargeIcon => GetIcon(1, Menu.GridIconPixels, nameof(LargeIcon));
    public ImageSource? HugeIcon => GetIcon(2, Menu.HugeIconPixels, nameof(HugeIcon));

    private ImageSource? GetIcon(int index, int pixels, string propertyName)
    {
        var slot = _slots[index];
        if (slot.Image is not null || slot.Requested) return slot.Image;
        var source = IconSource;
        if (source is null) return null;
        slot.Requested = true;

        var cached = Menu.Icons.TryGet(source, pixels);
        if (cached is not null)
        {
            slot.Image = cached;
            return cached;
        }

        var dispatcher = Application.Current.Dispatcher;
        Menu.Icons.GetAsync(source, pixels).ContinueWith(t =>
        {
            if (!t.IsCompletedSuccessfully || t.Result is null) return;
            dispatcher.BeginInvoke(() =>
            {
                slot.Image = t.Result;
                OnPropertyChanged(propertyName);
            });
        }, TaskScheduler.Default);
        return null;
    }

    /// <summary>Forget loaded icons (after a memory trim or icon size change).</summary>
    public void ResetIcons()
    {
        foreach (var s in _slots)
        {
            s.Image = null;
            s.Requested = false;
        }
        OnPropertyChanged(nameof(SmallIcon));
        OnPropertyChanged(nameof(LargeIcon));
        OnPropertyChanged(nameof(HugeIcon));
    }
}
