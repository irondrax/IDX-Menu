using System.Windows;
using System.Windows.Controls;
using IdxMenu.Core.Settings;

namespace IdxMenu.App.Views;

/// <summary>Implemented by every menu style (UserControl).</summary>
public interface IMenuView
{
    /// <summary>The search box that receives typed text, if the style has one.</summary>
    TextBox? SearchBox { get; }

    /// <summary>Preferred size in DIP (before the user's size factor); ignored for full screen styles.</summary>
    Size PreferredSize(AppSettings settings);

    /// <summary>Covers the whole monitor (KDE Application Dashboard).</summary>
    bool IsFullScreen { get; }
}
