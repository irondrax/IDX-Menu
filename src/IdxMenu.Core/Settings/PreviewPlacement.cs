namespace IdxMenu.Core.Settings;

/// <summary>
/// Where the menu preview goes and the settings window has to (physical pixels), so both can be seen at once.
/// </summary>
public static class PreviewPlacement
{
    /// <summary>
    /// The menu stays at its place at the taskbar and the settings window makes room. When the screen is too narrow
    /// for that, a menu at the top or bottom slides along the bar.
    /// </summary>
    /// <param name="alongBar">The bar is at the top or bottom.</param>
    public static (int MenuLeft, int SettingsLeft)? AtBar(int menuLeft, int menuWidth, bool alongBar, int settingsLeft, int settingsWidth, int gap, int workLeft, int workRight, bool mayMove)
    {
        if (settingsLeft + settingsWidth <= menuLeft || settingsLeft >= menuLeft + menuWidth) return (menuLeft, settingsLeft);
        if (mayMove)
        {
            var (before, after) = (menuLeft - gap - settingsWidth, menuLeft + menuWidth + gap);
            var (fitsBefore, fitsAfter) = (before >= workLeft, after + settingsWidth <= workRight);
            if (fitsBefore && (!fitsAfter || settingsLeft - before <= after - settingsLeft)) return (menuLeft, before);
            if (fitsAfter) return (menuLeft, after);
        }
        return alongBar ? Beside(settingsLeft, settingsWidth, menuWidth, gap, workLeft, workRight, mayMove) : null;
    }

    /// <param name="settingsLeft">Left edge of the settings window.</param>
    /// <param name="mayMove">The settings window may move sideways to make room.</param>
    /// <returns>New left edges of menu and settings window, or null when both do not fit side by side.</returns>
    public static (int MenuLeft, int SettingsLeft)? Beside(int settingsLeft, int settingsWidth, int menuWidth, int gap, int workLeft, int workRight, bool mayMove)
    {
        var roomRight = workRight - (settingsLeft + settingsWidth);
        var roomLeft = settingsLeft - workLeft;
        var needed = menuWidth + 2 * gap;
        var right = roomRight >= roomLeft;
        if (Math.Max(roomRight, roomLeft) < needed)
        {
            if (!mayMove || workRight - workLeft < needed + settingsWidth) return null;
            settingsLeft = right ? workRight - needed - settingsWidth : workLeft + needed;
        }
        return (right ? settingsLeft + settingsWidth + gap : settingsLeft - gap - menuWidth, settingsLeft);
    }
}
