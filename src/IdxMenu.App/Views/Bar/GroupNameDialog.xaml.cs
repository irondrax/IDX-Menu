using System.Windows;
using System.Windows.Input;

namespace IdxMenu.App.Views.Bar;

/// <summary>Asks for the name of an app group.</summary>
public partial class GroupNameDialog : Window
{
    private GroupNameDialog(string name)
    {
        InitializeComponent();
        NameBox.Text = name;
        Loaded += (_, _) =>
        {
            Activate();
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    /// <summary>The entered name, or null when cancelled.</summary>
    public static string? Ask(string current)
    {
        var dialog = new GroupNameDialog(current);
        if (dialog.ShowDialog() != true) return null;
        var name = dialog.NameBox.Text.Trim();
        return name.Length == 0 ? null : name;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        DialogResult = true;
        e.Handled = true;
    }
}
