namespace IdxMenu.Core.Taskbar.Bar;

/// <summary>A button of IDX-Menu's own quick settings.</summary>
public enum QuickButton
{
    Wifi,
    Bluetooth,
    PowerMode,
    NightLight,
    DarkStyle,
    DoNotDisturb,
    Airplane,
    /// <summary>The quick settings of Windows.</summary>
    Windows,
    Screenshot,
    Settings,
    Lock,
    Power,
    Project,
    Cast,
    Hotspot,
    Accessibility,
    TaskManager,
    Calculator,
}

/// <summary>Which buttons the quick settings show: round ones in the first row, tiles below the sliders.</summary>
public static class QuickButtons
{
    public static List<QuickButton> DefaultTop() => [QuickButton.Screenshot, QuickButton.Settings, QuickButton.Lock, QuickButton.Power];

    public static List<QuickButton> DefaultTiles() =>
    [
        QuickButton.Wifi, QuickButton.Bluetooth, QuickButton.PowerMode, QuickButton.NightLight,
        QuickButton.DarkStyle, QuickButton.DoNotDisturb, QuickButton.Airplane, QuickButton.Windows,
    ];

    /// <summary>The buttons that are shown nowhere and can be added.</summary>
    public static IReadOnlyList<QuickButton> Unused(BarSettings bar) =>
        Enum.GetValues<QuickButton>().Except(bar.QuickTop).Except(bar.QuickTiles).ToList();

    public static void Remove(BarSettings bar, QuickButton button)
    {
        bar.QuickTop.Remove(button);
        bar.QuickTiles.Remove(button);
    }

    /// <summary>
    /// Puts a button (shown already or not) at the place of <paramref name="target"/>, which makes room for it;
    /// without a target at the end.
    /// </summary>
    public static void Place(BarSettings bar, QuickButton button, bool top, QuickButton? target)
    {
        if (target == button) return;
        var list = top ? bar.QuickTop : bar.QuickTiles;
        var index = target is { } t ? list.IndexOf(t) : -1; // before the removal: moving on also reaches the last place
        Remove(bar, button);
        list.Insert(index < 0 ? list.Count : Math.Min(index, list.Count), button);
    }

    public static void Reset(BarSettings bar)
    {
        bar.QuickTop = DefaultTop();
        bar.QuickTiles = DefaultTiles();
    }

    /// <summary>Missing lists get the defaults (empty ones are wanted); every button is shown once at most.</summary>
    public static void Sanitize(BarSettings bar)
    {
        var seen = new HashSet<QuickButton>();
        bar.QuickTop = (bar.QuickTop ?? DefaultTop()).Where(b => Enum.IsDefined(b) && seen.Add(b)).ToList();
        bar.QuickTiles = (bar.QuickTiles ?? DefaultTiles()).Where(b => Enum.IsDefined(b) && seen.Add(b)).ToList();
    }
}
