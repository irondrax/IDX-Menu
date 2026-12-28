using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IdxMenu.App.Services;
using IdxMenu.Core.Localization;
using IdxMenu.Core.Settings;
using Microsoft.Win32;

namespace IdxMenu.App.ViewModels;

/// <summary>Saving all settings to a file and loading them again.</summary>
public sealed partial class SettingsViewModel
{
    /// <summary>The settings as they were before the last loading.</summary>
    private static string BeforeLoadingPath => Path.Combine(SettingsStore.DefaultDirectory, "settings-before-loading.json");

    /// <summary>What happened last, shown in the card.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasBackupFooter))] public partial string? BackupResult { get; private set; }
    public bool CanUndoLoading => File.Exists(BeforeLoadingPath);
    public bool HasBackupFooter => BackupResult is not null || CanUndoLoading;

    private static string BackupFilter => $"{Loc.Get("Set_Backup_Files")}|*.json";

    private static string Documents => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

    [RelayCommand]
    private void SaveBackup()
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.Get("Set_Backup"),
            Filter = BackupFilter,
            InitialDirectory = Documents,
            DefaultExt = ".json",
            FileName = $"Shimsho Shell {DateTime.Now:yyyy-MM-dd}.json",
        };
        if (dialog.ShowDialog() != true) return;
        BackupResult = TryWrite(dialog.FileName)
            ? Loc.Format("Set_Backup_Saved", Path.GetFileName(dialog.FileName))
            : Loc.Get("Set_Backup_SaveFailed");
    }

    [RelayCommand]
    private void LoadBackup()
    {
        var dialog = new OpenFileDialog { Title = Loc.Get("Set_Backup_Load"), Filter = BackupFilter, InitialDirectory = Documents };
        if (dialog.ShowDialog() != true) return;
        if (SettingsBackup.Read(dialog.FileName) is not { } backup)
        {
            BackupResult = Loc.Get("Set_Backup_Invalid");
            return;
        }
        // It may come from someone else.
        var import = SettingsImport.Check(backup.Settings!, S, id => _app.Services.Catalog.Find(id) is not null);
        if (MessageBox.Show(Question(import), Loc.Get("App_Name"), MessageBoxButton.YesNo, import.IsHarmless ? MessageBoxImage.Question : MessageBoxImage.Warning,
                import.IsHarmless ? MessageBoxResult.Yes : MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Use(backup, Loc.Format("Set_Backup_Loaded", Path.GetFileName(dialog.FileName)));
    }

    private static string Question(SettingsImport import)
    {
        const int most = 8;
        var parts = new List<string> { Loc.Get("Set_Backup_Confirm") };
        if (!import.IsHarmless) parts.Add(Loc.Get("Set_Backup_Trust"));
        Add("Set_Backup_NewPrograms", import.NewPrograms);
        Add("Set_Backup_Rejected", import.Rejected);
        if (import.NewSearchHost is { } host) parts.Add(Loc.Format("Set_Backup_NewSearch", SettingsImport.Display(host)));
        return string.Join("\n\n", parts);

        void Add(string key, IReadOnlyList<string> targets)
        {
            if (targets.Count == 0) return;
            var lines = targets.Take(most).Select(t => "• " + SettingsImport.Display(t)).ToList();
            if (targets.Count > most) lines.Add(Loc.Format("Set_Backup_More", targets.Count - most));
            parts.Add(Loc.Get(key) + "\n" + string.Join("\n", lines));
        }
    }

    /// <summary>Back to the settings before the last loading; pressing it again takes that back.</summary>
    [RelayCommand]
    private void UndoLoading()
    {
        if (SettingsBackup.Read(BeforeLoadingPath) is { } backup) Use(backup, Loc.Get("Set_Backup_Undone"));
        else BackupResult = Loc.Get("Set_Backup_Invalid");
    }

    private void Use(SettingsBackup backup, string result)
    {
        // Without the way back nothing is replaced.
        if (!TryWrite(BeforeLoadingPath))
        {
            BackupResult = Loc.Get("Set_Backup_SaveFailed");
            return;
        }
        RestoreStartIcon(backup);
        SettingsBackup.Apply(S, backup.Settings!);
        _app.OnSettingsChanged();
        RefreshAll();
        BackupResult = result;
        OnPropertyChanged(nameof(CanUndoLoading));
    }

    private bool TryWrite(string path)
    {
        try
        {
            SettingsBackup.Write(path, S, SettingsStore.DefaultDirectory, DateTime.Now);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Puts the picture back beside the settings, checked like one the user chooses.</summary>
    private static void RestoreStartIcon(SettingsBackup backup)
    {
        var bar = backup.Settings!.Taskbar.Bar;
        if (backup.StartIcon is not { Length: > 0 } picture || bar.StartIconFile is not { } name) return;
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (!StartIconStore.Extensions.Split(';').Contains("*" + extension)) return;
        var temporary = Path.Combine(Path.GetTempPath(), $"idx-menu-{Guid.NewGuid():N}{extension}");
        try
        {
            File.WriteAllBytes(temporary, picture);
            if (StartIconStore.Import(temporary) is { } imported) bar.StartIconFile = imported;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The bar shows its own icon when the picture is missing.
        }
        finally
        {
            try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
