using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using IdxMenu.Core.Localization;

namespace IdxMenu.App.Localization;

/// <summary>
/// Bindable source for localized strings. Raising PropertyChanged("Item[]") refreshes every
/// <see cref="TrExtension"/> binding, so the UI language can change without restart.
/// </summary>
public sealed class LocalizationSource : INotifyPropertyChanged
{
    public static LocalizationSource Instance { get; } = new();

    private LocalizationSource()
    {
        Loc.CultureChanged += (_, _) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
    }

    public string this[string key] => Loc.Get(key);

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>XAML usage: <c>Text="{loc:Tr Menu_Pinned}"</c>.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }

    public TrExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    /// <summary>Optional format string, e.g. "{0}:".</summary>
    public string? StringFormat { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationSource.Instance,
            Mode = BindingMode.OneWay,
            StringFormat = StringFormat,
        };
        return binding.ProvideValue(serviceProvider);
    }
}
