using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GunshipMidiPlayer.Data;
using GunshipMidiPlayer.WPF.Core;
using GunshipMidiPlayer.WPF.Views;
using JetBrains.Annotations;
using ModernWpf;
using Stylet;
using StyletIoC;
using Wpf.Ui.Appearance;
using Wpf.Ui.Common;
using Wpf.Ui.Controls;
using Wpf.Ui.Controls.Interfaces;
using Wpf.Ui.Mvvm.Contracts;
using AutoSuggestBox = Wpf.Ui.Controls.AutoSuggestBox;

namespace GunshipMidiPlayer.WPF.ViewModels;

[UsedImplicitly]
public class MainWindowViewModel : Conductor<IScreen>
{
    private readonly IContainer _ioc;
    private readonly IThemeService _theme;
    private GlobalHotkeys? _hotkeys;

    public MainWindowViewModel(IContainer ioc, IThemeService theme)
    {
        // Versions are 1.x: the title shows "1.0", "1.1" and so on from <Version> in the .csproj.
        var version = SettingsPageViewModel.ProgramVersion;
        Title = $"Gunship MIDI Player {version.Major}.{version.Minor}";

        _ioc   = ioc;
        _theme = theme;

        PlaylistView   = new(ioc, this);
        SettingsView   = new(ioc, this);
        PianoSheetView = new(this);

        PlayerView = new(ioc, this);

        // The app opens on All songs.
        ActiveItem = PlaylistView;

        // Playlists can have their own colours, font and pictures; switch looks with the page.
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ActiveItem))
            {
                SettingsView.LoadLook();
                NotifyOfPropertyChange(() => ShowUpdate);
            }
        };
    }

    public bool ShowUpdate => SettingsView.NeedsUpdate && ActiveItem != SettingsView;

    public LyrePlayerViewModel PlayerView { get; }

    public PianoSheetViewModel PianoSheetView { get; }

    public PlaylistViewModel PlaylistView { get; }

    public SettingsPageViewModel SettingsView { get; }

    public string Title { get; set; }

    public void NavigateToSettings()
    {
        ActivateItem(SettingsView);
        NotifyOfPropertyChange(() => ShowUpdate);
    }

    [UsedImplicitly]
    public void ShowSongTracks() => ActivateItem(PlayerView);

    [UsedImplicitly]
    public void ShowSheet() => ActivateItem(PianoSheetView);

    public void ToggleTheme()
    {
        ThemeManager.Current.ApplicationTheme = _theme.GetTheme() switch
        {
            ThemeType.Unknown      => ApplicationTheme.Dark,
            ThemeType.Dark         => ApplicationTheme.Light,
            ThemeType.Light        => ApplicationTheme.Dark,
            ThemeType.HighContrast => ApplicationTheme.Dark,
            _                      => ApplicationTheme.Dark
        };

        SettingsView.OnThemeChanged();
    }

    public void SearchSong(AutoSuggestBox sender, TextChangedEventArgs e)
    {
        ShowPlaylistPage();
        PlaylistView.FilterText = sender.Text;
    }

    /// <summary>Only MIDI files (or folders) can be dropped on the window.</summary>
    public void OnFilesDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    public async void OnFilesDropped(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths) return;
        e.Handled = true;

        // A dropped folder adds every MIDI file inside it.
        var files = paths.SelectMany(path => Directory.Exists(path)
            ? Directory.EnumerateFiles(path, "*.*", SearchOption.AllDirectories).Where(PlaylistViewModel.IsMidiFile)
            : new[] { path });

        await PlaylistView.AddFiles(files.ToList());
    }

    [UsedImplicitly]
    public void ShowAllSongs()
    {
        PlaylistView.SelectedPlaylist = null;
        ShowPlaylistPage();
    }

    [UsedImplicitly]
    public void NavigateToPlaylist()
    {
        if (PlaylistView.SelectedPlaylist is not null)
            ShowPlaylistPage();
    }

    private void ShowPlaylistPage()
    {
        if (ActiveItem != PlaylistView) ActivateItem(PlaylistView);
    }

    /// <summary>Global Stop / Resume keys. Returns true when the key was used, so it isn't passed on.</summary>
    private bool OnHotkey(Hotkey pressed)
    {
        // Typing a new hotkey in Settings shouldn't trigger the old one.
        if (SettingsView.RecordingHotkey is not null) return false;

        if (pressed == SettingsView.StopHotkey)
            return PlayerView.StopFromHotkey();

        if (pressed == SettingsView.ResumeHotkey)
            return PlayerView.ResumeFromHotkey();

        return false;
    }

    protected override void OnClose()
    {
        _hotkeys?.Dispose();
        base.OnClose();
    }

    protected override async void OnViewLoaded()
    {
        SettingsView.OnThemeChanged();

        _hotkeys = new GlobalHotkeys { Pressed = OnHotkey };

        // Waited for, so the missing songs window below doesn't open on top of it.
        if (!await SettingsView.TryGetLocationAsync()) await SettingsView.LocationMissing();
        if (SettingsView.AutoCheckUpdates)
        {
            _ = SettingsView.CheckForUpdate()
                .ContinueWith(_ => { NotifyOfPropertyChange(() => ShowUpdate); });
        }

        await using var db = _ioc.Get<LyreContext>();
        await PlaylistView.LoadLibrary(db.History.ToList());
    }
}