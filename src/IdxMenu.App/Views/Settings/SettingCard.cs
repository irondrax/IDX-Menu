using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using IdxMenu.App.Localization;

namespace IdxMenu.App.Views.Settings;

/// <summary>
/// One setting in the settings window: symbol, title, plain-language description and the control on the right
/// (<see cref="ContentControl.Content"/>), optionally with more content below (<see cref="Footer"/>).
/// Cards marked <see cref="IsAdvanced"/> only show while "Show advanced options" is on.
/// <see cref="Key"/> is the resource key of the title and the key the settings search jumps to.
/// </summary>
public sealed class SettingCard : ContentControl
{
    // The look comes from the implicit style in SettingsStyles.xaml.

    // Header and Description first: Key and DescriptionKey bind them.
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(string), typeof(SettingCard));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingCard));

    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(
        nameof(Key), typeof(string), typeof(SettingCard), new PropertyMetadata(null, (d, e) =>
            ((SettingCard)d).BindText(HeaderProperty, e.NewValue as string)));

    public static readonly DependencyProperty DescriptionKeyProperty = DependencyProperty.Register(
        nameof(DescriptionKey), typeof(string), typeof(SettingCard), new PropertyMetadata(null, (d, e) =>
            ((SettingCard)d).BindText(DescriptionProperty, e.NewValue as string)));

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(SettingCard));

    public static readonly DependencyProperty FooterProperty = DependencyProperty.Register(
        nameof(Footer), typeof(object), typeof(SettingCard));

    public static readonly DependencyProperty IsAdvancedProperty = DependencyProperty.Register(
        nameof(IsAdvanced), typeof(bool), typeof(SettingCard), new PropertyMetadata(false, (d, _) => ((SettingCard)d).UpdateVisibility()));

    public static readonly DependencyProperty IsHighlightedProperty = DependencyProperty.Register(
        nameof(IsHighlighted), typeof(bool), typeof(SettingCard));

    /// <summary>Inherited flag set once on the window: show advanced cards.</summary>
    public static readonly DependencyProperty ShowAdvancedProperty = DependencyProperty.RegisterAttached(
        "ShowAdvanced", typeof(bool), typeof(SettingCard),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits, (d, _) => (d as SettingCard)?.UpdateVisibility()));

    public static bool GetShowAdvanced(DependencyObject d) => (bool)d.GetValue(ShowAdvancedProperty);
    public static void SetShowAdvanced(DependencyObject d, bool value) => d.SetValue(ShowAdvancedProperty, value);

    public string? Key { get => (string?)GetValue(KeyProperty); set => SetValue(KeyProperty, value); }
    public string? DescriptionKey { get => (string?)GetValue(DescriptionKeyProperty); set => SetValue(DescriptionKeyProperty, value); }
    public string? Header { get => (string?)GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
    public string? Description { get => (string?)GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public string? Glyph { get => (string?)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public object? Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }
    public bool IsAdvanced { get => (bool)GetValue(IsAdvancedProperty); set => SetValue(IsAdvancedProperty, value); }
    public bool IsHighlighted { get => (bool)GetValue(IsHighlightedProperty); set => SetValue(IsHighlightedProperty, value); }

    /// <summary>Screen readers read the title of the card for its switch, list or slider.</summary>
    protected override void OnContentChanged(object oldContent, object newContent)
    {
        base.OnContentChanged(oldContent, newContent);
        if (newContent is Control control && string.IsNullOrEmpty(AutomationProperties.GetName(control)))
            control.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(Header)) { Source = this });
    }

    private void BindText(DependencyProperty target, string? key)
    {
        if (string.IsNullOrEmpty(key)) ClearValue(target);
        else SetBinding(target, new Binding($"[{key}]") { Source = LocalizationSource.Instance, Mode = BindingMode.OneWay });
    }

    private void UpdateVisibility() =>
        Visibility = IsAdvanced && !GetShowAdvanced(this) ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Scrolls the card into view and flashes its border (settings search).</summary>
    public void Highlight()
    {
        BringIntoView();
        IsHighlighted = true;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            IsHighlighted = false;
        };
        timer.Start();
    }
}
