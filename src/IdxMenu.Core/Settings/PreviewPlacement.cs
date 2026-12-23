namespace IdxMenu.Core.Settings;

/// <summary>
/// Where the menu preview goes beside the settings window (physical pixels), so both can be seen at once.
/// </summary>
public static class PreviewPlacement
{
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
