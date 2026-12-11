using IdxMenu.Core.Settings;

namespace IdxMenu.Platform.Taskbar;

/// <summary>Visual state of the desktop that selects which taskbar appearance applies.</summary>
public enum TaskbarState { Desktop, MaximizedWindow, StartMenuOpen }

/// <summary>
/// Customizes the Windows taskbar (milestone 2, see docs/ROADMAP.md). The planned implementation applies
/// accent policies (clear / blur / acrylic / opaque + tint) to Shell_TrayWnd and Shell_SecondaryTrayWnd via
/// SetWindowCompositionAttribute – the approach used by TranslucentTB – reacting to window events
/// (maximize/restore, foreground changes, start menu open) through SetWinEventHook instead of polling.
/// </summary>
public interface ITaskbarStyler : IDisposable
{
    bool IsSupported { get; }
    void Apply(TaskbarSettings settings);
    void SetState(TaskbarState state);
    /// <summary>Restores the original Windows appearance.</summary>
    void Restore();
}

/// <summary>Placeholder until milestone 2: keeps the Windows default appearance.</summary>
public sealed class NullTaskbarStyler : ITaskbarStyler
{
    public bool IsSupported => false;
    public void Apply(TaskbarSettings settings) { }
    public void SetState(TaskbarState state) { }
    public void Restore() { }
    public void Dispose() { }
}
