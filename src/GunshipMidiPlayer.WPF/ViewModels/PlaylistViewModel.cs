using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using GunshipMidiPlayer.Data;
using GunshipMidiPlayer.Data.Entities;
using GunshipMidiPlayer.Data.Notification;
using GunshipMidiPlayer.WPF.Core;
using GunshipMidiPlayer.WPF.ModernWPF;
using GunshipMidiPlayer.WPF.ModernWPF.Errors;
using JetBrains.Annotations;
using Melanchall.DryWetMidi.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using ModernWpf;
using ModernWpf.Controls;
using Stylet;
using StyletIoC;
using MidiFile = GunshipMidiPlayer.Data.Midi.MidiFile;

namespace GunshipMidiPlayer.WPF.ViewModels;

public class PlaylistViewModel : Screen, IHasPagePicture
{
    public enum LoopMode
    {
        Once,
        Track,
        Playlist,
        All
    }

    private readonly IContainer _ioc;
    private readonly IEventAggregator _events;
    private readonly MainWindowViewModel _main;

    public PlaylistViewModel(IContainer ioc, MainWindowViewModel main)
    {
        _ioc    = ioc;
        _events = ioc.Get<IEventAggregator>();
        _main   = main;

        UserPlaylists = new(PlaylistStore.Load());
        BannerImage   = LoadBanner();
    }

    /// <summary>Songs shown on the page: the open playlist, sorted, and filtered by the search box.</summary>
    public BindableCollection<MidiFile> FilteredTracks => string.IsNullOrWhiteSpace(FilterText)
        ? SortedTracks
        : new(SortedTracks.Where(t => t.Title.Contains(FilterText, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The open playlist in the order picked by clicking a column header (or your own order).</summary>
    public BindableCollection<MidiFile> SortedTracks => SortColumn is null
        ? PlaylistTracks
        : new(SortDescending
            ? PlaylistTracks.OrderByDescending(SortKey, SortComparer)
            : PlaylistTracks.OrderBy(SortKey, SortComparer));

    /// <summary>The column the songs are sorted by, or null for your own (dragged) order.</summary>
    public string? SortColumn { get; private set; }

    public bool SortDescending { get; private set; }

    /// <summary>The arrow shown next to each column header, e.g. SortArrows[Title] = "▲".</summary>
    public Dictionary<string, string> SortArrows => SortColumns.ToDictionary(
        column => column,
        column => column != SortColumn ? string.Empty : SortDescending ? "▼" : "▲");

    private static readonly string[] SortColumns =
        { "Title", "Instrument", "Key", "Transpose", "Playlists", "Speed", "Time" };

    private static readonly IComparer<object> SortComparer = Comparer<object>.Create((a, b) => (a, b) switch
    {
        (string x, string y) => string.Compare(x, y, StringComparison.CurrentCultureIgnoreCase),
        (IComparable x, _)   => x.CompareTo(b),
        _                    => 0
    });

    /// <summary>
    ///     Clicking a header sorts by it: first A to Z (or low to high), then Z to A (or high to low),
    ///     then back to your own order. Clicking # always goes back to your own order.
    /// </summary>
    public void SortBy(string column)
    {
        if (column == "Position" || (column == SortColumn && SortDescending))
        {
            SortColumn     = null;
            SortDescending = false;
        }
        else if (column == SortColumn)
        {
            SortDescending = true;
        }
        else
        {
            SortColumn     = column;
            SortDescending = false;
        }

        if (Shuffle) ShuffledTracks = new(SortedTracks.OrderBy(_ => Guid.NewGuid()));
        NotifyOfPropertyChange(() => SortArrows);
        RefreshPlaylist();
    }

    private object SortKey(MidiFile file) => SortColumn switch
    {
        "Title"      => file.Title,
        "Instrument" => file.Instrument is { } i
            ? Keyboard.InstrumentNames.GetValueOrDefault((Keyboard.Instrument) i, string.Empty)
            : string.Empty,
        "Key"        => file.Key,
        "Transpose"  => (int) (file.Transpose ?? Transpose.Ignore),
        "Playlists"  => file.PlaylistNames,
        "Speed"      => file.Speed ?? _main.SettingsView.Speed,
        "Time"       => file.Duration,
        _            => file.Position
    };

    /// <summary>Songs in the open playlist, or every song when "All songs" is open.</summary>
    public BindableCollection<MidiFile> PlaylistTracks => SelectedPlaylist is null
        ? Tracks
        : new(SelectedPlaylist.Paths
            .Select(path => Tracks.FirstOrDefault(t => t.Path == path))
            .OfType<MidiFile>());

    /// <summary>Playlists the user made, such as genres.</summary>
    public BindableCollection<UserPlaylist> UserPlaylists { get; }

    /// <summary>The open playlist. Null means "All songs".</summary>
    public UserPlaylist? SelectedPlaylist { get; set; }

    public bool IsAllSongs => SelectedPlaylist is null;

    public bool IsUserPlaylist => SelectedPlaylist is not null;

    /// <summary>The main playlist's name ("All songs" until the user renames it).</summary>
    public string LibraryName { get; set; } = PlaylistStore.LoadLibraryName();

    public string PageTitle => SelectedPlaylist?.Name ?? LibraryName;

    public string PageSubtitle => $"{PlaylistTracks.Count} songs";

    /// <summary>Rows the user selected (click, Ctrl/Shift click, or drag across rows).</summary>
    public List<MidiFile> SelectedFiles { get; private set; } = new();

    public bool HasSelection => SelectedFiles.Count > 0;

    public string SelectionText => SelectedFiles.Count == 1 ? "1 selected" : $"{SelectedFiles.Count} selected";

    public SettingsPageViewModel AppSettings => _main.SettingsView;

    public System.Windows.Media.ImageSource? BannerImage { get; set; }

    public bool HasBannerImage => BannerImage is not null;

    /// <summary>Moves a song's key one semitone down. Saved for the song everywhere it appears.</summary>
    [UsedImplicitly]
    public void ShiftKeyDown(MidiFile file) => ShiftKey(file, -1);

    /// <summary>Moves a song's key one semitone up. Saved for the song everywhere it appears.</summary>
    [UsedImplicitly]
    public void ShiftKeyUp(MidiFile file) => ShiftKey(file, +1);

    private static void ShiftKey(MidiFile file, int semitones)
    {
        var keys = SettingsPageViewModel.KeyOffsets.Keys;
        file.Key = Math.Clamp(file.Key + semitones, keys.Min(), keys.Max());
    }

    /// <summary>Used by the drag handle on each row to move a song up or down.</summary>
    public System.Windows.Input.ICommand ReorderCommand => new ActionCommand(o =>
    {
        if (o is ReorderRequest { Item: MidiFile file } request)
            MoveTrack(file, request.NewIndex);
    });

    /// <summary>Used by the Playlists column to drag a playlist up or down.</summary>
    public System.Windows.Input.ICommand PlaylistReorderCommand => new ActionCommand(o =>
    {
        if (o is not ReorderRequest { Item: UserPlaylist playlist } request) return;

        var oldIndex = UserPlaylists.IndexOf(playlist);
        if (oldIndex < 0) return;

        UserPlaylists.Move(oldIndex, Math.Clamp(request.NewIndex, 0, UserPlaylists.Count - 1));
        SavePlaylists();
    });

    /// <summary>Moves a song to a new place in the open playlist (or in All songs).</summary>
    public void MoveTrack(MidiFile file, int newIndex)
    {
        // The order on screen isn't the real order while searching, shuffling or sorting.
        // Dragging only works in your own order; sorting by a column would undo it.
        if (!string.IsNullOrWhiteSpace(FilterText) || Shuffle || SortColumn is not null) return;

        if (SelectedPlaylist is { } playlist)
        {
            var songs = PlaylistTracks.ToList();
            if (!songs.Remove(file)) return;
            songs.Insert(Math.Clamp(newIndex, 0, songs.Count), file);

            // Keep any paths whose files are missing, at the end.
            var paths = songs.Select(s => s.Path).ToList();
            paths.AddRange(playlist.Paths.Where(p => !paths.Contains(p)));
            playlist.Paths = paths;
            SavePlaylists();
        }
        else
        {
            var oldIndex = Tracks.IndexOf(file);
            if (oldIndex < 0) return;
            Tracks.Move(oldIndex, Math.Clamp(newIndex, 0, Tracks.Count - 1));
            PlaylistStore.SaveLibraryOrder(Tracks.Select(t => t.Path));
        }

        RefreshPlaylist();
    }

    private string PageKey => SelectedPlaylist is null ? "library" : "playlist:" + SelectedPlaylist.Name;

    public BindableCollection<MidiFile> Tracks { get; } = new();

    public bool Shuffle { get; set; }

    public IEnumerable<string> TrackTitles => Tracks.Select(t => t.Title);

    public LoopMode Loop { get; set; } = LoopMode.All;

    public MidiFile? OpenedFile { get; set; }

    public MidiFile? SelectedFile { get; set; }

    public SolidColorBrush ShuffleStateColor => Shuffle
        ? new(ThemeManager.Current.ActualAccentColor)
        : Brushes.Gray;

    public Stack<MidiFile> History { get; } = new();

    public string LoopStateString =>
        Loop switch
        {
            LoopMode.Once     => "\xF5E7",
            LoopMode.Track    => "\xE8ED",
            LoopMode.Playlist => "\xEBE7",
            LoopMode.All      => "\xE8EE",
            _                 => string.Empty
        };

    public string? FilterText { get; set; }

    private BindableCollection<MidiFile> ShuffledTracks { get; set; } = new();

    public BindableCollection<MidiFile> GetPlaylist() => Shuffle ? ShuffledTracks : SortedTracks;

    public MidiFile? Next()
    {
        var playlist = GetPlaylist().ToList();
        if (OpenedFile is null) return playlist.FirstOrDefault();

        switch (Loop)
        {
            case LoopMode.Once:
                return null;
            case LoopMode.Track:
                return OpenedFile;
        }

        var next = playlist.IndexOf(OpenedFile) + 1;
        if (Loop is LoopMode.All)
            next %= playlist.Count;

        return playlist.ElementAtOrDefault(next);
    }

    /// <summary>File types the player accepts.</summary>
    public static bool IsMidiFile(string path)
    {
        var extension = System.IO.Path.GetExtension(path);
        return extension.Equals(".mid", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".midi", StringComparison.OrdinalIgnoreCase);
    }

    public async Task AddFiles(IEnumerable<string> files)
    {
        var all  = files.ToList();
        var list = all.Where(IsMidiFile).ToList();

        // Only MIDI files are accepted. Say which other files were left out.
        var skipped = all.Count - list.Count;
        if (skipped > 0)
        {
            await new ContentDialog
            {
                Title = "Only MIDI files can be added",
                Content = skipped == 1
                    ? "1 file was skipped because it isn't a .mid or .midi file."
                    : $"{skipped} files were skipped because they aren't .mid or .midi files.",
                CloseButtonText = "OK"
            }.ShowAsync();
        }

        // Songs that are already in the library aren't added twice.
        var existing = Tracks
            .Where(t => list.Any(f => t.Path.Equals(f, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var newFiles = list
            .Where(f => existing.All(t => !t.Path.Equals(f, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var added = new List<MidiFile>();
        if (newFiles.Count > 0)
        {
            // Every new song is set up first: instrument, key, transpose, speed, hold notes...
            var options = await AskSongSettings(newFiles.Count == 1
                    ? $"How should \"{System.IO.Path.GetFileNameWithoutExtension(newFiles[0])}\" be played? Press Use defaults to skip this."
                    : $"How should these {newFiles.Count} songs be played? Press Use defaults to skip this.",
                _main.SettingsView.DefaultSongOptions,
                newFiles.Count == 1 ? "Add song" : $"Add {newFiles.Count} songs", "Add");
            if (options is null) return;

            foreach (var file in newFiles)
            {
                if (await AddFile(file, options.Value.Options) is { } song) added.Add(song);
            }
        }

        // Added while a playlist is open: they also go to the bottom of that playlist.
        // (Songs that were already in the library are added to it too.)
        if (SelectedPlaylist is { } playlist)
        {
            foreach (var song in existing.Concat(added).Where(song => !playlist.Paths.Contains(song.Path)))
                playlist.Paths.Add(song.Path);

            playlist.Refresh();
            SavePlaylists();
        }

        if (added.Count == 0 && SelectedPlaylist is null) return;

        ShuffledTracks = new(SortedTracks.OrderBy(_ => Guid.NewGuid()));
        RefreshPlaylist();

        var next = Next();
        if (OpenedFile is null && Tracks.Count > 0 && next is not null)
            _events.Publish(Next());
    }

    /// <summary>Opens the song settings again for the selected songs.</summary>
    public async Task EditSongSettings()
    {
        var files = SelectedFiles.Count > 0
            ? SelectedFiles.ToList()
            : SelectedFile is null ? new List<MidiFile>() : new() { SelectedFile };
        if (files.Count == 0) return;

        var first    = files[0];
        var defaults = _main.SettingsView.DefaultSongOptions;
        var current = defaults with
        {
            Instrument       = first.Instrument is { } i ? (Keyboard.Instrument) i : defaults.Instrument,
            AutoKey          = false,
            Key              = first.Key,
            Transpose        = first.Transpose ?? Transpose.Ignore,
            Speed            = first.Speed ?? defaults.Speed,
            HoldMode         = first.HoldMode ?? defaults.HoldMode,
            HoldMilliseconds = first.HoldMilliseconds ?? defaults.HoldMilliseconds,
            MergeNotes       = first.MergeNotes ?? defaults.MergeNotes
        };

        // Settings that aren't the same for every selected song show "Mixed",
        // and are left as they are unless something is picked for them.
        bool Differs<T>(Func<MidiFile, T> value) => files.Select(value).Distinct().Count() > 1;
        var mixed = new HashSet<string>();
        if (Differs(f => f.Instrument ?? (int) defaults.Instrument)) mixed.Add(SongField.Instrument);
        if (Differs(f => f.Key)) mixed.Add(SongField.Key);
        if (Differs(f => f.Transpose ?? Transpose.Ignore)) mixed.Add(SongField.Transpose);
        if (Differs(f => f.Speed ?? defaults.Speed)) mixed.Add(SongField.Speed);
        if (Differs(f => (f.HoldMode ?? defaults.HoldMode, f.HoldMilliseconds ?? defaults.HoldMilliseconds)))
            mixed.Add(SongField.Hold);
        if (Differs(f => f.MergeNotes ?? defaults.MergeNotes)) mixed.Add(SongField.MergeNotes);

        var result = await AskSongSettings(files.Count == 1
                ? $"Settings for \"{first.Title}\"."
                : mixed.Count == 0
                    ? $"These settings will be used for all {files.Count} selected songs."
                    : $"These settings will be used for all {files.Count} selected songs. Settings marked Mixed differ between them and stay as they are unless you change them.",
            current, "Song settings", "Save", mixed);
        if (result is not { } picked) return;

        foreach (var file in files)
        {
            ApplyOptions(file, picked.Options, picked.Unchanged, current);
        }
    }

    public async Task AddFiles(IEnumerable<History> files)
    {
        foreach (var file in files)
        {
            await AddFile(file);
        }

        // Put songs back in the order the user dragged them into last time.
        var order = PlaylistStore.LoadLibraryOrder();
        if (order.Count > 0)
        {
            var sorted = Tracks
                .OrderBy(t => order.IndexOf(t.Path) is var i and >= 0 ? i : int.MaxValue)
                .ToList();
            Tracks.Clear();
            Tracks.AddRange(sorted);
        }

        RefreshPlaylist();
    }

    /// <summary>Songs in the library whose file can't be found. They aren't shown until they're found.</summary>
    public List<History> MissingSongs { get; } = new();

    /// <summary>
    ///     Loads the library when the program starts. Songs whose file was moved, renamed or deleted
    ///     are listed in one window first (unless the user said "Don't show again" for all of them).
    /// </summary>
    public async Task LoadLibrary(IEnumerable<History> library)
    {
        var all = library.ToList();
        MissingSongs.Clear();
        MissingSongs.AddRange(all.Where(h => !System.IO.File.Exists(h.Path)));

        // Songs that are back (or gone from the library) don't need to stay quiet anymore.
        var quiet = Core.MissingSongs.LoadQuiet();
        quiet.IntersectWith(MissingSongs.Select(h => h.Path));
        Core.MissingSongs.SaveQuiet(quiet);

        if (Core.MissingSongs.ShouldAsk(MissingSongs.Select(h => h.Path), quiet))
            await ShowMissingSongs(quiet);

        // A song found at a place that was already in the library was dropped (its Id is cleared).
        await AddFiles(all.Where(h => !MissingSongs.Contains(h) && h.Id != Guid.Empty));
    }

    /// <summary>Settings > Missing songs: shows the window again, even after "Don't show again".</summary>
    public async Task FindMissingSongs()
    {
        if (MissingSongs.Count == 0)
        {
            await new ContentDialog
            {
                Title           = "No missing songs",
                Content         = "Every song is where it should be.",
                CloseButtonText = "OK"
            }.ShowAsync();
            return;
        }

        var before = MissingSongs.ToList();
        await ShowMissingSongs(Core.MissingSongs.LoadQuiet());

        // Found songs go back into the list, in the order they had. (A song found at a place
        // that was already in the list isn't added twice.)
        var found = before.Where(h => !MissingSongs.Contains(h) && h.Id != Guid.Empty).ToList();
        if (found.Count == 0) return;

        await AddFiles(found);
        ShuffledTracks = new(SortedTracks.OrderBy(_ => Guid.NewGuid()));
        RefreshPlaylist();
    }

    private async Task ShowMissingSongs(ISet<string> quiet)
    {
        var model = new MissingSongsDialogViewModel(
            MissingSongs.Select(h => h.Path), quiet, _main.SettingsView.HideFileLocations);

        var dialog = new ContentDialog
        {
            Title               = MissingSongs.Count == 1 ? "A song can't be found" : $"{MissingSongs.Count} songs can't be found",
            Content             = _ioc.Get<IViewManager>().CreateAndBindViewForModelIfNecessary(model),
            PrimaryButtonText   = "Browse...",
            SecondaryButtonText = "Don't show again",
            CloseButtonText     = "Ignore",
            DefaultButton       = ContentDialogButton.Primary
        };

        // Browse... keeps the window open, so the user sees what was found.
        // Once every song is found, it becomes Done.
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (model.AllFound) return;
            args.Cancel = true;
            model.Browse();
        };
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not (nameof(MissingSongsDialogViewModel.AllFound)
                or nameof(MissingSongsDialogViewModel.AnyFound))) return;

            if (model.AllFound)
            {
                dialog.PrimaryButtonText   = "Done";
                dialog.SecondaryButtonText = string.Empty;
                dialog.CloseButtonText     = string.Empty;
            }
            else if (model.AnyFound)
            {
                dialog.SecondaryButtonText = "Don't show the rest again";
                dialog.CloseButtonText     = "Ignore the rest";
            }
        };

        var result = await dialog.ShowAsync();

        // Songs that were found are moved, whichever button closed the window.
        foreach (var (oldPath, newPath) in model.Found)
        {
            if (MissingSongs.FirstOrDefault(h => h.Path == oldPath) is { } history)
                await MoveSong(history, newPath);
        }

        // Don't show again: quiet until a different song goes missing.
        var stillMissing = model.StillMissing.ToList();
        if (result == ContentDialogResult.Secondary)
            quiet.UnionWith(stillMissing);
        quiet.IntersectWith(stillMissing);
        Core.MissingSongs.SaveQuiet(quiet);
    }

    /// <summary>
    ///     A song's file was found somewhere else. Its library entry, playlists, saved order and
    ///     settings all follow it. If the new file is already in the library, the old entry is dropped.
    /// </summary>
    private async Task MoveSong(History history, string newPath)
    {
        var oldPath = history.Path;
        MissingSongs.Remove(history);

        await using var db = _ioc.Get<LyreContext>();
        var duplicate = await db.History.AnyAsync(h => h.Id != history.Id && h.Path == newPath)
            || Tracks.Any(t => t.Path.Equals(newPath, StringComparison.OrdinalIgnoreCase));

        if (duplicate)
        {
            db.History.Remove(history);
            await db.SaveChangesAsync();
            newPath = Tracks.FirstOrDefault(t => t.Path.Equals(newPath, StringComparison.OrdinalIgnoreCase))?.Path ?? newPath;
            history.Path = newPath;
            history.Id   = Guid.Empty;
        }
        else
        {
            history.Path = newPath;
            db.History.Update(history);
            await db.SaveChangesAsync();
            SongSettings.Rename(oldPath, newPath);
        }

        foreach (var playlist in UserPlaylists)
        {
            var paths = playlist.Paths
                .Select(p => p.Equals(oldPath, StringComparison.OrdinalIgnoreCase) ? newPath : p)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            playlist.Paths.Clear();
            playlist.Paths.AddRange(paths);
            playlist.Refresh();
        }
        SavePlaylists();

        var order = PlaylistStore.LoadLibraryOrder();
        if (order.Any(p => p.Equals(oldPath, StringComparison.OrdinalIgnoreCase)))
        {
            PlaylistStore.SaveLibraryOrder(order
                .Select(p => p.Equals(oldPath, StringComparison.OrdinalIgnoreCase) ? newPath : p)
                .Distinct(StringComparer.OrdinalIgnoreCase));
        }
    }

    public async Task ClearPlaylist()
    {
        await using var db = _ioc.Get<LyreContext>();
        db.History.RemoveRange(db.History);
        await db.SaveChangesAsync();

        Tracks.Clear();
        History.Clear();

        OpenedFile    = null;
        SelectedFile  = null;
        SelectedFiles = new();
        RefreshPlaylist();
    }

    public async Task OpenFile()
    {
        var openFileDialog = new OpenFileDialog
        {
            Filter      = "MIDI files (*.mid, *.midi)|*.mid;*.midi",
            Multiselect = true
        };

        if (openFileDialog.ShowDialog() != true)
            return;

        await AddFiles(openFileDialog.FileNames);
    }

    /// <summary>
    ///     In a playlist: takes the selected songs out of that playlist.
    ///     In "All songs": removes them from the app (and from every playlist).
    /// </summary>
    public async Task RemoveTrack()
    {
        var files = SelectedFiles.Count > 0
            ? SelectedFiles.ToList()
            : SelectedFile is null ? new List<MidiFile>() : new() { SelectedFile };
        if (files.Count == 0) return;

        if (SelectedPlaylist is not null)
        {
            SelectedPlaylist.Paths.RemoveAll(path => files.Any(f => f.Path == path));
            SelectedPlaylist.Refresh();
            SavePlaylists();
        }
        else
        {
            await using var db = _ioc.Get<LyreContext>();
            db.History.RemoveRange(files.Select(f => f.History));
            await db.SaveChangesAsync();

            foreach (var file in files)
            {
                if (OpenedFile == file) OpenedFile = null;
                Tracks.Remove(file);
                foreach (var playlist in UserPlaylists)
                    playlist.Paths.Remove(file.Path);
            }

            SavePlaylists();
        }

        SelectedFiles = new();
        RefreshPlaylist();
    }

    [UsedImplicitly]
    [PropertyChanged.SuppressPropertyChangedWarnings]
    public void OnSelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (sender is System.Windows.Controls.ListBox list)
            SelectedFiles = list.SelectedItems.OfType<MidiFile>().ToList();
    }

    [UsedImplicitly]
    public void ShowAllSongs() => SelectedPlaylist = null;

    [UsedImplicitly]
    /// <summary>
    ///     "Add to playlist": shows every playlist (and a + to make one). The selected songs are
    ///     added to the bottom of each playlist picked, after OK is pressed.
    /// </summary>
    public async Task AddSelectionToPlaylists()
    {
        var songs = SelectedFiles.Count > 0
            ? SelectedFiles.Select(f => f.Path).ToList()
            : SelectedFile is null ? new List<string>() : new() { SelectedFile.Path };
        if (songs.Count == 0) return;

        var model = new AddToPlaylistsDialogViewModel(UserPlaylists, songs);
        var dialog = new ContentDialog
        {
            Title             = "Add to playlists",
            Content           = _ioc.Get<IViewManager>().CreateAndBindViewForModelIfNecessary(model),
            PrimaryButtonText = "OK",
            CloseButtonText   = "Cancel",
            DefaultButton     = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        // New playlists are only kept when OK is pressed.
        var picked = model.Picked.ToList();
        foreach (var playlist in model.Created.Where(picked.Contains))
            UserPlaylists.Add(playlist);

        foreach (var playlist in picked)
        {
            foreach (var path in songs.Where(path => !playlist.Paths.Contains(path)))
                playlist.Paths.Add(path);
            playlist.Refresh();
        }

        SavePlaylists();
        RefreshPlaylist();
    }

    public async Task NewPlaylist()
    {
        var name = await AskForName("New playlist", "e.g. Calm, Anime, Classical", string.Empty);
        if (name is null) return;

        var playlist = new UserPlaylist { Name = name };

        // Start the playlist with whatever is selected.
        playlist.Paths.AddRange(SelectedFiles.Select(f => f.Path));

        UserPlaylists.Add(playlist);
        SavePlaylists();
        SelectedPlaylist = playlist;
    }

    /// <summary>Renames the open playlist, or the main one (All songs). Opened by clicking the name on the banner.</summary>
    [UsedImplicitly]
    public async Task RenamePlaylist()
    {
        if (SelectedPlaylist is null)
        {
            var newName = await AskForName("Rename playlist", "All songs", LibraryName);
            if (newName is null) return;

            LibraryName = newName;
            PlaylistStore.SaveLibraryName(newName);
            NotifyOfPropertyChange(nameof(PageTitle));
            _main.SettingsView.LoadLook();
            return;
        }

        var name = await AskForName("Rename playlist", "Name", SelectedPlaylist.Name);
        if (name is null) return;

        PageImages.Rename(PageKey, "playlist:" + name);
        SelectedPlaylist.Name = name;
        SavePlaylists();

        // Refresh the list on the left and the page title.
        var playlist = SelectedPlaylist;
        UserPlaylists.Refresh();
        SelectedPlaylist = null;
        SelectedPlaylist = playlist;
    }

    [UsedImplicitly]
    public async Task DeletePlaylist()
    {
        if (SelectedPlaylist is null) return;

        var dialog = new ContentDialog
        {
            Title               = "Delete playlist?",
            Content             = $"\"{SelectedPlaylist.Name}\" will be deleted. The songs stay in All songs.",
            PrimaryButtonText   = "Delete",
            CloseButtonText     = "Cancel"
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        PageImages.Remove(PageKey);
        UserPlaylists.Remove(SelectedPlaylist);
        SavePlaylists();
        SelectedPlaylist = null;
    }

    [UsedImplicitly]
    public void ChangePicture()
    {
        var image = PageImages.Choose(PageKey);
        if (image is not null) BannerImage = image;
    }

    [UsedImplicitly]
    public void RemovePicture()
    {
        PageImages.Remove(PageKey);
        BannerImage = LoadBanner();
    }

    /// <summary>The playlist's own banner picture, or All songs' picture if it has none.</summary>
    private System.Windows.Media.ImageSource? LoadBanner()
        => PageImages.Get(PageKey) ?? (SelectedPlaylist is null ? null : PageImages.Get("library"));

    private static async Task<string?> AskForName(string title, string placeholder, string current)
    {
        var box = new System.Windows.Controls.TextBox { Text = current, MinWidth = 260 };
        ModernWpf.Controls.Primitives.ControlHelper.SetPlaceholderText(box, placeholder);

        var dialog = new ContentDialog
        {
            Title             = title,
            Content           = box,
            PrimaryButtonText = "Save",
            CloseButtonText   = "Cancel"
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;

        var name = box.Text.Trim();
        return name.Length == 0 ? null : name;
    }

    public void SavePlaylists() => PlaylistStore.Save(UserPlaylists);

    [UsedImplicitly]
    private void OnSelectedPlaylistChanged()
    {
        BannerImage   = LoadBanner();
        _main.SettingsView.LoadLook();
        SelectedFiles = new();

        if (Shuffle)
            ShuffledTracks = new(PlaylistTracks.OrderBy(_ => Guid.NewGuid()));

        RefreshPlaylist();
        NotifyOfPropertyChange(() => FilteredTracks);
        NotifyOfPropertyChange(() => PlaylistTracks);
        NotifyOfPropertyChange(() => PageSubtitle);
    }

    public async Task UpdateHistory()
    {
        await using var db = _ioc.Get<LyreContext>();
        db.UpdateRange(Tracks.Select(t => t.History));
        await db.SaveChangesAsync();
    }

    /// <summary>Double-clicking a song plays it right away.</summary>
    [PropertyChanged.SuppressPropertyChangedWarnings]
    public async void OnFileChanged(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        // Double-clicking inside a row's box (speed, instrument, key arrows...) isn't a request to play.
        for (var element = e.OriginalSource as System.Windows.DependencyObject; element is not null;
             element = element is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                 ? System.Windows.Media.VisualTreeHelper.GetParent(element)
                 : System.Windows.LogicalTreeHelper.GetParent(element))
        {
            if (element is System.Windows.Controls.Primitives.TextBoxBase
                or System.Windows.Controls.ComboBox
                or System.Windows.Controls.Primitives.ButtonBase)
                return;
            if (element is System.Windows.Controls.ListViewItem) break;
        }

        // Only rows count, not the empty space below them.
        if (SelectedFile is null || e.OriginalSource is System.Windows.Controls.ScrollViewer) return;
        await _main.PlayerView.PlaySong(SelectedFile);
    }

    public void OnOpenedFileChanged()
    {
        if (OpenedFile is null) return;

        var transpose = SettingsPageViewModel.TransposeNames
            .FirstOrDefault(e => e.Key == OpenedFile.History.Transpose);

        if (OpenedFile.History.Transpose is not null)
            _main.SettingsView.Transpose = transpose;
        _main.SettingsView.KeyOffset = OpenedFile.History.Key;
        ApplyInstrument(OpenedFile);
    }

    public void Previous()
    {
        History.Pop();
        _events.Publish(History.Pop());
    }

    public void ToggleLoop()
    {
        var loopState = (int) Loop;
        var loopStates = Enum.GetValues(typeof(LoopMode)).Length;

        var newState = (loopState + 1) % loopStates;
        Loop = (LoopMode) newState;
    }

    public void ToggleShuffle()
    {
        Shuffle = !Shuffle;

        if (Shuffle)
            ShuffledTracks = new(PlaylistTracks.OrderBy(_ => Guid.NewGuid()));

        RefreshPlaylist();
    }

    private async Task<MidiFile?> AddFile(History history, ReadingSettings? settings = null)
    {
        try
        {
            var info = SongSettings.Get(history.Path);
            var file = new MidiFile(history, settings)
            {
                Speed            = info.Speed,
                Instrument       = info.Instrument,
                HoldMode         = info.HoldMode,
                HoldMilliseconds = info.HoldMilliseconds,
                MergeNotes       = info.MergeNotes
            };
            file.PropertyChanged += async (_, e) => await OnSongChanged(file, e.PropertyName);

            Tracks.Add(file);
            return file;
        }
        catch (Exception e)
        {
            settings ??= new();
            if (await ExceptionHandler.TryHandleException(e, settings))
                return await AddFile(history, settings);
        }

        return null;
    }

    private async Task<MidiFile?> AddFile(string fileName, NewSongOptions options)
    {
        var history = new History(fileName, options.Key) { Transpose = options.Transpose };

        var file = await AddFile(history);
        if (file is null) return null;

        ApplyOptions(file, options);

        await using var db = _ioc.Get<LyreContext>();
        db.History.Add(history);
        await db.SaveChangesAsync();
        return file;
    }

    /// <summary>Gives a song these settings, except the ones named in <paramref name="unchanged" />.</summary>
    private static void ApplyOptions(MidiFile file, NewSongOptions options, IReadOnlySet<string>? unchanged = null,
        NewSongOptions? shown = null)
    {
        bool Change(string field) => unchanged is null || !unchanged.Contains(field);

        // When the instrument changes, the song gets back what it had on that instrument. The
        // dialog still shows the old key, transpose and speed, so those only count when edited.
        var switched = shown is not null && Change(SongField.Instrument) && file.Instrument != (int) options.Instrument;
        bool Edited<T>(string field, T value, T old) => Change(field) && (!switched || !Equals(value, old));

        if (Change(SongField.Instrument)) file.Instrument = (int) options.Instrument;
        if (options.AutoKey)
            file.Key = SettingsPageViewModel.FindBestKey(file, (Keyboard.Instrument) (file.Instrument ?? (int) options.Instrument));
        else if (Edited(SongField.Key, options.Key, shown?.Key ?? 0))
            file.Key = options.Key;
        if (Edited(SongField.Transpose, options.Transpose, shown?.Transpose ?? default)) file.Transpose = options.Transpose;
        if (Edited(SongField.Speed, options.Speed, shown?.Speed ?? 0)) file.Speed = options.Speed;
        if (Change(SongField.Hold))
        {
            file.HoldMode         = options.HoldMode;
            file.HoldMilliseconds = options.HoldMilliseconds;
        }
        if (Change(SongField.MergeNotes)) file.MergeNotes = options.MergeNotes;
    }

    private static void SaveSongSettings(MidiFile file)
    {
        // Keep what the song had on its other instruments, and note this instrument's settings.
        var perInstrument = SongSettings.Get(file.Path).PerInstrument ?? new Dictionary<int, InstrumentSettings>();
        if (file.Instrument is { } instrument)
            perInstrument[instrument] = CurrentInstrumentSettings(file);

        SongSettings.Set(file.Path, new()
        {
            Speed            = file.Speed,
            Instrument       = file.Instrument,
            HoldMode         = file.HoldMode,
            HoldMilliseconds = file.HoldMilliseconds,
            MergeNotes       = file.MergeNotes,
            PerInstrument    = perInstrument
        });
    }

    private static InstrumentSettings CurrentInstrumentSettings(MidiFile file) => new()
    {
        Key       = file.Key,
        Transpose = file.Transpose is { } t ? (int) t : null,
        Speed     = file.Speed
    };

    /// <summary>
    ///     When a song moves to another instrument, its key, transpose and speed for the old
    ///     instrument are kept, and the ones it had on the new instrument come back. On an
    ///     instrument it hasn't been played on yet, it gets the best key for that instrument
    ///     and keeps its transpose and speed.
    /// </summary>
    private static void SwitchInstrumentSettings(MidiFile file)
    {
        var saved = SongSettings.Get(file.Path);
        if (saved.Instrument is not { } oldInstrument || file.Instrument is not { } newInstrument
            || oldInstrument == newInstrument)
            return;

        var perInstrument = saved.PerInstrument ?? new Dictionary<int, InstrumentSettings>();
        perInstrument[oldInstrument] = CurrentInstrumentSettings(file);
        saved.PerInstrument = perInstrument;

        if (perInstrument.TryGetValue(newInstrument, out var settings))
        {
            file.Key       = settings.Key;
            file.Transpose = settings.Transpose is { } t ? (Transpose) t : null;
            file.Speed     = settings.Speed;
        }
        else
            file.Key = SettingsPageViewModel.FindBestKey(file, (Keyboard.Instrument) newInstrument);
    }

    /// <summary>Saves a song's own settings when they're changed on its row.</summary>
    [PropertyChanged.SuppressPropertyChangedWarnings]
    private async Task OnSongChanged(MidiFile file, string? property)
    {
        switch (property)
        {
            case nameof(MidiFile.Speed) or nameof(MidiFile.Instrument):
                if (property == nameof(MidiFile.Instrument)) SwitchInstrumentSettings(file);
                SaveSongSettings(file);
                if (file != OpenedFile) break;

                if (property == nameof(MidiFile.Speed))
                    _main.PlayerView.ApplySpeed();
                else
                    ApplyInstrument(file);
                break;

            case nameof(MidiFile.HoldMode) or nameof(MidiFile.HoldMilliseconds):
                SaveSongSettings(file);
                break;

            case nameof(MidiFile.MergeNotes):
                SaveSongSettings(file);
                // Merging changes the notes, so the open song is loaded again.
                if (file == OpenedFile) _events.Publish(new MergeNotesNotification(file.MergeNotes == true));
                break;

            case nameof(MidiFile.Transpose):
                SaveSongSettings(file);
                if (!Tracks.Contains(file) || file.History.Id == Guid.Empty) break;

                await using (var db = _ioc.Get<LyreContext>())
                {
                    db.Update(file.History);
                    await db.SaveChangesAsync();
                }

                if (file == OpenedFile && file.Transpose is { } transpose)
                    _main.SettingsView.Transpose = SettingsPageViewModel.TransposeNames.First(t => t.Key == transpose);
                break;

            case nameof(MidiFile.Key):
                SaveSongSettings(file);
                // Songs that are still being added are saved by AddFile.
                if (!Tracks.Contains(file) || file.History.Id == Guid.Empty) break;

                await using (var db = _ioc.Get<LyreContext>())
                {
                    db.Update(file.History);
                    await db.SaveChangesAsync();
                }

                if (file == OpenedFile) _main.SettingsView.KeyOffset = file.Key;
                break;
        }
    }

    /// <summary>Switches the instrument in Settings to the one this song uses.</summary>
    private void ApplyInstrument(MidiFile file)
    {
        if (file.Instrument is not { } instrument) return;

        var match = Keyboard.InstrumentNames.FirstOrDefault(i => (int) i.Key == instrument);
        if (match.Value is not null) _main.SettingsView.SelectedInstrument = match;
    }

    /// <summary>
    ///     Shows the song settings dialog. "Use defaults" returns the defaults from Settings.
    ///     Returns null if the user cancels.
    /// </summary>
    /// <summary>
    ///     Shows the song settings dialog. "Use defaults" returns the defaults from Settings.
    ///     Unchanged lists the "Mixed" settings the user left alone. Returns null if the user cancels.
    /// </summary>
    private async Task<(NewSongOptions Options, IReadOnlySet<string> Unchanged)?> AskSongSettings(
        string message, NewSongOptions start, string title, string confirm, ISet<string>? mixed = null)
    {
        var model = new SongSettingsDialogViewModel(start, message, mixed);
        var view  = _ioc.Get<IViewManager>().CreateAndBindViewForModelIfNecessary(model);

        var dialog = new ContentDialog
        {
            Title               = title,
            Content             = view,
            PrimaryButtonText   = confirm,
            SecondaryButtonText = "Use defaults",
            CloseButtonText     = "Cancel",
            DefaultButton       = ContentDialogButton.Primary
        };

        return await dialog.ShowAsync() switch
        {
            ContentDialogResult.Primary   => (model.Result, model.UnchangedFields),
            ContentDialogResult.Secondary => (_main.SettingsView.DefaultSongOptions, new HashSet<string>()),
            _                             => null
        };
    }

    private void RefreshPlaylist()
    {
        var playlist = GetPlaylist();
        foreach (var file in playlist)
        {
            file.Position = playlist.IndexOf(file);
        }

        // A song can be in several playlists; show them all on its row.
        foreach (var file in Tracks)
        {
            file.PlaylistNames = string.Join(", ", UserPlaylists
                .Where(p => p.Paths.Contains(file.Path))
                .Select(p => p.Name));
        }

        NotifyOfPropertyChange(() => FilteredTracks);
        NotifyOfPropertyChange(() => PageSubtitle);
    }
}