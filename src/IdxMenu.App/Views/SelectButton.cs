using System.Windows.Controls.Primitives;

namespace IdxMenu.App.Views;

/// <summary>
/// One of several choices. Only the binding decides whether it is highlighted: a plain toggle button
/// switches its highlight off when the current choice is clicked again.
/// </summary>
public sealed class SelectButton : ToggleButton
{
    protected override void OnToggle() { }
}
