using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Echoes;

using RailworksForge.Core.Config;
using RailworksForge.Services;
using RailworksForge.Translations;
using RailworksForge.Util;

using Serilog;

namespace RailworksForge.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGameDirectorySet))]
    [NotifyPropertyChangedFor(nameof(IsGameDirectoryValid))]
    [NotifyPropertyChangedFor(nameof(IsGameDirectoryInvalid))]
    public partial string GameDirectoryPath { get; set; }

    [ObservableProperty]
    public partial bool IsRestartRequired { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SettingsOption> Themes { get; set; } = [];

    [ObservableProperty]
    public partial SettingsOption? SelectedTheme { get; set; }

    [ObservableProperty]
    public partial SettingsOption? SelectedLanguage { get; set; }

    [ObservableProperty]
    public partial bool UseInternalSerz { get; set; }

    [ObservableProperty]
    public partial bool IsTableSortingReset { get; set; }

    public IReadOnlyList<SettingsOption> Languages { get; } =
    [
        new ("en-GB", "English"),
        new ("de-DE", "Deutsch"),
        new ("es-ES", "Español"),
        new ("fr-FR", "Français"),
    ];

    private const string WebsiteUri = "https://railworksforge.com";

    public string VersionDescription => string.Format(Strings.app_version_description.CurrentValue, AppInfo.Version);

    public bool IsGameDirectorySet => !string.IsNullOrWhiteSpace(GameDirectoryPath);

    public bool IsGameDirectoryValid => _gameDirectory.IsValid(GameDirectoryPath);

    public bool IsGameDirectoryInvalid => IsGameDirectorySet && !IsGameDirectoryValid;

    private readonly IThemeService _themeService;
    private readonly ILauncherService _launcher;
    private readonly IStoragePickerService _picker;
    private readonly IAppLifetimeService _lifetime;
    private readonly ISettingsService _settings;
    private readonly IGameDirectoryService _gameDirectory;
    private readonly AppDirectories _appDirectories;

    public SettingsViewModel(
        IThemeService themes,
        ILauncherService launcher,
        IStoragePickerService picker,
        IAppLifetimeService lifetime,
        ISettingsService settings,
        IGameDirectoryService gameDirectory,
        AppDirectories appDirectories)
    {
        _themeService = themes;
        _launcher = launcher;
        _picker = picker;
        _lifetime = lifetime;
        _settings = settings;
        _gameDirectory = gameDirectory;
        _appDirectories = appDirectories;

        var config = settings.Current;

        GameDirectoryPath = gameDirectory.Current;
        UseInternalSerz = config.UseInternalSerz;
        SelectedLanguage = FindLanguage(config.Language);

        BuildThemes(config.Theme);
    }

    [RelayCommand]
    private async Task BrowseGameDirectory()
    {
        var folder = await _picker.PickFolder(Strings.game_directory.CurrentValue);

        if (folder is null)
        {
            return;
        }

        SetGameDirectory(folder);
    }

    [RelayCommand]
    private void OpenSourceCode()
    {
        _launcher.OpenUri(AppInfo.SourceCodeUri);
    }

    [RelayCommand]
    private void OpenWebsite()
    {
        _launcher.OpenUri(WebsiteUri);
    }

    [RelayCommand]
    private void OpenGameDirectory()
    {
        _launcher.OpenDirectory(GameDirectoryPath);
    }

    [RelayCommand]
    private void Restart()
    {
        _lifetime.Restart();
    }

    [RelayCommand]
    private void ResetTableSorting()
    {
        _settings.Update(config => config with { DataGrids = [] });
        IsTableSortingReset = true;
    }

    [RelayCommand]
    private void OpenSettingsFolder()
    {
        _launcher.OpenOrCreateDirectory(_appDirectories.Configuration);
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        _launcher.OpenOrCreateDirectory(_appDirectories.Logs);
    }

    [RelayCommand]
    private void OpenCacheFolder()
    {
        _launcher.OpenOrCreateDirectory(_appDirectories.Cache);
    }

    partial void OnSelectedThemeChanged(SettingsOption? value)
    {
        var isNewTheme = value is not null && value.Key != _settings.Current.Theme;

        if (!isNewTheme)
        {
            return;
        }

        _themeService.Apply(value!.Key);
        Save(config => config with { Theme = value.Key });
    }

    partial void OnSelectedLanguageChanged(SettingsOption? value)
    {
        var isNewLanguage = value is not null && value.Key != _settings.Current.Language;

        if (!isNewLanguage)
        {
            return;
        }

        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo(value!.Key));
        Save(config => config with { Language = value.Key });

        // The theme names come from translations, so rebuild them in the new language.
        BuildThemes(_settings.Current.Theme);
        OnPropertyChanged(nameof(VersionDescription));
    }

    partial void OnUseInternalSerzChanged(bool value)
    {
        var isUnchanged = value == _settings.Current.UseInternalSerz;

        if (isUnchanged)
        {
            return;
        }

        Save(config => config with { UseInternalSerz = value });
    }

    // These settings also change while the page is being created, where a failed save would stop the app.
    private void Save(Func<ConfigurationOptions, ConfigurationOptions> change)
    {
        try
        {
            _settings.Update(change);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Could not save the settings");

            var message = ErrorMessages.Describe(exception);

            LoadingOperation.ReportUnobservedFailure(new LoadingFailure(message, exception));
        }
    }

    // Windows may be set to a regional variant such as de-AT, which the app shows in German.
    private SettingsOption FindLanguage(string? language)
    {
        var prefix = (language ?? string.Empty).Split('-')[0] + "-";
        var exact = Languages.FirstOrDefault(option => option.Key == language);
        var sameLanguage = Languages.FirstOrDefault(option => option.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return exact ?? sameLanguage ?? Languages[0];
    }

    private void SetGameDirectory(string selectedPath)
    {
        var path = _gameDirectory.Locate(selectedPath) ?? selectedPath;

        GameDirectoryPath = path;

        var change = _gameDirectory.Change(path);

        if (change is GameDirectoryChange.Invalid)
        {
            return;
        }

        IsRestartRequired = change is GameDirectoryChange.RestartRequired;
    }

    private void BuildThemes(string selectedKey)
    {
        Themes =
        [
            new ("System", Strings.system.CurrentValue),
            new ("Light", Strings.light.CurrentValue),
            new ("Dark", Strings.dark.CurrentValue),
        ];

        SelectedTheme = Themes.FirstOrDefault(theme => theme.Key == selectedKey) ?? Themes[0];
    }
}
