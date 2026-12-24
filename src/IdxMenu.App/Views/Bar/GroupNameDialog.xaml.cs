using System.Windows;
using System.Windows.Input;
using IdxMenu.Core.Localization;

namespace IdxMenu.App.Views.Bar;

/// <summary>Asks for a name, of an app group unless told otherwise.</summary>
public partial class GroupNameDialog : Window
{
    private GroupNameDialog(string name, string titleKey)
    {
        InitializeComponent();
        Title = Caption.Text = Loc.Get(titleKey);
        NameBox.Text = name;
        Loaded += (_, _) =>
        {
            Activate();
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    /// <summary>The entered name, or null when cancelled.</summary>
    public static string? Ask(string current, string titleKey = "Bar_GroupName")
    {
        var dialog = new GroupNameDialog(current, titleKey);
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
