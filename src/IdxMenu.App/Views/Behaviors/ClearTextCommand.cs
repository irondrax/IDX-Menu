using System.Windows.Controls;
using System.Windows.Input;

namespace IdxMenu.App.Views.Behaviors;

/// <summary>Empties the text box given as parameter and keeps typing possible (the x in the search box).</summary>
public sealed class ClearTextCommand : ICommand
{
    public static ClearTextCommand Instance { get; } = new();

    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter)
    {
        if (parameter is not TextBox box) return;
        box.Clear();
        box.Focus();
    }
}
