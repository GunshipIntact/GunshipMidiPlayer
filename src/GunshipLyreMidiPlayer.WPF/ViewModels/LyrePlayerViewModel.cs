using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using GunshipLyreMidiPlayer.Data.Entities;
using GunshipLyreMidiPlayer.Data.Midi;
using GunshipLyreMidiPlayer.Data.Notification;
using GunshipLyreMidiPlayer.Data.Properties;
using GunshipLyreMidiPlayer.WPF.Core;
using GunshipLyreMidiPlayer.WPF.ModernWPF.Errors;
using JetBrains.Annotations;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using Melanchall.DryWetMidi.Multimedia;
using Melanchall.DryWetMidi.Tools;
using ModernWpf.Controls;
using Stylet;
using StyletIoC;
using static GunshipLyreMidiPlayer.WPF.ViewModels.SettingsPageViewModel;
using MidiFile = GunshipLyreMidiPlayer.Data.Midi.MidiFile;

namespace GunshipLyreMidiPlayer.WPF.ViewModels;

public class LyrePlayerViewModel : Screen,
    IHandle<MidiFile>, IHandle<MidiTrack>,
    IHandle<SettingsPageViewModel>,
    IHandle<MergeNotesNotification>,
    IHasPagePicture
{
    private static readonly Settings Settings = Settings.Default;
    private readonly IEventAggregator _events;
    private readonly MainWindowViewModel _main;
    private MediaOverlay? _overlay;
    private bool _overlayTried;
    private readonly DispatcherTimer _focusTimer;
    private readonly PlaybackCurrentTimeWatcher _timeWatcher;
    // Counts presses per key so a fixed-time hold doesn't release a newer press of the same key.
    private readonly Dictionary<int, int> _heldPresses = new();
    private bool _ignoreSliderChange;
    private int _lostFocusTicks;
    // True when playback was paused because another window was clicked.
    private bool _pausedByFocus;
    private TimeSpan _songPosition;

    public LyrePlayerViewModel(IContainer ioc, MainWindowViewModel main)
    {
        _main        = main;
        _timeWatcher = PlaybackCurrentTimeWatcher.Instance;

        _events = ioc.Get<IEventAggregator>();
        _events.Subscribe(this);

        BannerImage = PageImages.Get(PageKey);

        // Watches whether Genshin is still the active window while a song plays.
        _focusTimer = new(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, OnFocusTick,
            Application.Current.Dispatcher);
        _focusTimer.Start();

        _timeWatcher.CurrentTimeChanged += OnSongTick;
    }

    private const string PageKey = "player";

    public SettingsPageViewModel AppSettings => _main.SettingsView;

    public System.Windows.Media.ImageSource? BannerImage { get; set; }

    public bool HasBannerImage => BannerImage is not null;

    public BindableCollection<MidiTrack> MidiTracks { get; } = new();

    public bool CanHitNext
    {
        get
        {
            if (Playlist.Loop is not PlaylistViewModel.LoopMode.Playlist)
                return true;

            var last = Playlist.GetPlaylist().LastOrDefault();
            return Playlist.OpenedFile != last;
        }
    }

    public bool CanHitPlayPause
    {
        get
        {
            var hasNotes = MidiTracks
                .Where(t => t.IsChecked)
                .Any(t => t.CanBePlayed);

            return Playback is not null
                && hasNotes
                && MaximumTime > TimeSpan.Zero;
        }
    }

    public bool CanHitPrevious => CurrentTime > TimeSpan.FromSeconds(3) || Playlist.History.Count > 1;

    public double SongPosition
    {
        get => _songPosition.TotalSeconds;
        set => SetAndNotify(ref _songPosition, TimeSpan.FromSeconds(value));
    }


    public Playback? Playback { get; private set; }

    public PlaylistViewModel Playlist => _main.PlaylistView;

    public string PlayPauseIcon => Playback?.IsRunning ?? false ? PauseIcon : PlayIcon;

    public TimeSpan CurrentTime => _songPosition;

    /// <summary>The open song's own speed, or the default speed from Settings.</summary>
    public double CurrentSpeed => Playlist.OpenedFile?.Speed ?? SettingsPage.Speed;

    /// <summary>Applies a changed song speed straight away, even mid-song.</summary>
    public void ApplySpeed()
    {
        if (Playback is not null) Playback.Speed = CurrentSpeed;
        NotifyOfPropertyChange(() => CurrentSpeed);
    }

    public TimeSpan MaximumTime => Playlist.OpenedFile?.Duration ?? TimeSpan.Zero;

    private SettingsPageViewModel SettingsPage => _main.SettingsView;

    private static string PauseIcon => "\xEDB4";

    private static string PlayIcon => "\xF5B0";

    // Windows' media pop-up, created once the main window exists (Windows 10 and later only).
    private MediaOverlay? Overlay
    {
        get
        {
            if (_overlay is not null || _overlayTried) return _overlay;
            if (Environment.OSVersion.Version.Major < 10) return null;

            var dispatcher = Application.Current?.Dispatcher;
            var window = Application.Current?.MainWindow;
            if (dispatcher is null || !dispatcher.CheckAccess() || window is null) return null;

            _overlayTried = true;
            _overlay      = MediaOverlay.TryCreate(window, LoadThumbnail());
            if (_overlay is not null)
            {
                _overlay.ButtonPressed += async button =>
                {
                    switch (button)
                    {
                        case MediaOverlay.Button.Next:     Next(); break;
                        case MediaOverlay.Button.Previous: Previous(); break;
                        case MediaOverlay.Button.Play:
                        case MediaOverlay.Button.Pause:    await PlayPause(); break;
                    }
                };
            }

            return _overlay;
        }
    }

    private static byte[]? LoadThumbnail()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/app-icon.png");
            using var resource = Application.GetResourceStream(uri)!.Stream;
            using var memory = new System.IO.MemoryStream();
            resource.CopyTo(memory);
            return memory.ToArray();
        }
        catch
        {
            return null;
        }
    }

    // Playback always starts from a fresh copy of the song, so turning merging off needs no reload.
    public async void Handle(MergeNotesNotification message) => await InitializePlayback();

    public async void Handle(MidiFile file) => await OpenSong(file);

    /// <summary>Loads a song so it's ready to play.</summary>
    public async Task OpenSong(MidiFile file)
    {
        CloseFile();

        // Opening a song switches Settings to the song's own instrument and key. Those changes
        // ask for playback to be set up again, which must wait until the song's tracks are
        // loaded: setting up with no tracks used to wipe the song, so it could never play.
        _opening = true;
        try
        {
            // Start from the file itself, not from notes fitted the last time it played.
            file.InitializeMidi();

            Playlist.OpenedFile = file;
            Playlist.History.Push(file);

            InitializeTracks();
        }
        finally
        {
            _opening = false;
        }

        await InitializePlayback();
    }

    /// <summary>True while a song is being opened; see <see cref="OpenSong" />.</summary>
    private bool _opening;

    /// <summary>Loads a song and starts playing it right away (double-click in the song list).</summary>
    public async Task PlaySong(MidiFile file)
    {
        if (_switching) return;
        _switching = true;
        try
        {
            await OpenSong(file);
            if (Playback is { IsRunning: false } && CanHitPlayPause) await StartPlayback();
        }
        finally
        {
            _switching = false;
            UpdateButtons();
        }
    }

    public async void Handle(MidiTrack track)
    {
        if (!_opening) await InitializePlayback();
    }

    public async void Handle(SettingsPageViewModel message)
    {
        if (!_opening) await InitializePlayback();
    }

    public async Task OpenFile()
    {
        await Playlist.OpenFile();
        UpdateButtons();
    }

    public async Task PlayPause()
    {
        if (Playback is null)
        {
            // Nothing loaded yet: start with the first song of the list.
            if (Playlist.OpenedFile is null && Playlist.Next() is { } first)
                await OpenSong(first);
            else
                await InitializePlayback();
        }

        if (Playback is null) return;

        if (Playback.IsRunning)
            StopPlayback();
        else if (_pausedByFocus)
        {
            // Clicking the player's pause button first takes focus away from Genshin, which
            // already paused the song. Treat the click as a real pause.
            _pausedByFocus = false;
        }
        else
            await StartPlayback();
    }

    /// <summary>Stop hotkey: pauses the song. Returns true if it did something.</summary>
    public bool StopFromHotkey()
    {
        _pausedByFocus = false;
        if (Playback is not { IsRunning: true }) return false;

        StopPlayback();
        return true;
    }

    /// <summary>Resume hotkey: continues the song. Returns true if it did something.</summary>
    public bool ResumeFromHotkey()
    {
        if (Playback is null || Playback.IsRunning || !CanHitPlayPause) return false;

        _pausedByFocus = false;
        _ = StartPlayback();
        return true;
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
        BannerImage = null;
    }

    private async Task StartPlayback()
    {
        if (Playback is null) return;

        var time = new MetricTimeSpan(CurrentTime);
        Playback.PlaybackStart = time;
        Playback.MoveToTime(time);

        WindowHelper.EnsureGameOnTop();
        await Task.Delay(100);

        if (WindowHelper.IsGameFocused() || Settings.FocusMode == 2)
        {
            Playback.PlaybackStart = Playback.GetCurrentTime(TimeSpanType.Midi);
            Playback.Start();
        }
    }

    /// <summary>Stops the song and lets go of any keys that are still held down.</summary>
    private void StopPlayback()
    {
        Playback?.Stop();

        var layout = SettingsPage.SelectedLayout.Key;
        var instrument = SettingsPage.SelectedInstrument.Key;
        lock (_heldPresses) _heldPresses.Clear();
        foreach (var note in Keyboard.GetNotes(instrument).Distinct())
            LyrePlayer.NoteUp(note, layout, instrument);
    }

    private void OnFocusTick(object? sender, EventArgs e)
    {
        if (Playback is null) return;

        var focused = WindowHelper.IsGameFocused();
        if (Playback.IsRunning && !focused)
        {
            switch (Settings.FocusMode)
            {
                // Pause, and carry on when the user clicks back into Genshin.
                case 0:
                    StopPlayback();
                    _pausedByFocus = true;
                    break;

                // Jump back to Genshin once the mouse button is let go.
                case 1 when !WindowHelper.IsMouseButtonDown():
                    if (++_lostFocusTicks >= 3)
                    {
                        _lostFocusTicks = 0;
                        WindowHelper.EnsureGameOnTop();
                    }

                    break;

                // 2: keep playing, keys are sent to the game in the background.
            }
        }
        else
            _lostFocusTicks = 0;

        if (_pausedByFocus && focused && !Playback.IsRunning)
        {
            _pausedByFocus = false;
            _ = StartPlayback();
        }
    }

    public void CloseFile()
    {
        if (Playback != null)
        {
            _timeWatcher.RemovePlayback(Playback);

            Playback.Stop();
            Playback.Dispose();
        }

        MidiTracks.Clear();
        MoveSlider(TimeSpan.Zero);

        Playback               = null;
        Playlist.OpenedFile    = null;
        SettingsPage.Transpose = null;
    }

    public async void Next() => await GoToNext();

    /// <summary>True while a song is being switched, so one click can never skip more than one song.</summary>
    private bool _switching;

    /// <summary>Opens the next song and plays it. Does nothing at the end of the playlist.</summary>
    private async Task GoToNext()
    {
        if (_switching) return;
        _switching = true;
        try
        {
            var next = Playlist.Next();
            if (next is null)
            {
                if (Playback is not null)
                {
                    Playback.PlaybackStart = null;
                    Playback.MoveToStart();
                }

                MoveSlider(TimeSpan.Zero);
                return;
            }

            await OpenSong(next);

            if (Playback is { IsRunning: false } && CanHitPlayPause)
                await StartPlayback();
        }
        finally
        {
            _switching = false;
            UpdateButtons();
        }
    }

    public void OnSongPositionChanged()
    {
        NotifyOfPropertyChange(() => CurrentTime);

        // (This used to skip to the next song whenever the slider moved without a song loaded.
        // Closing a song resets the slider, so one press of Next could skip through every song.)

        if (!_ignoreSliderChange && Playback is not null)
        {
            Playback.Stop();
            Playback.MoveToTime(new MetricTimeSpan(_songPosition));
        }

        _ignoreSliderChange = false;
    }

    public void OnSongTick(object? sender, PlaybackCurrentTimeChangedEventArgs e)
    {
        foreach (var playbackTime in e.Times)
        {
            TimeSpan time = (MetricTimeSpan) playbackTime.Time;
            MoveSlider(time);

            UpdateButtons();
        }
    }

    public void Previous()
    {
        if (CurrentTime > TimeSpan.FromSeconds(3))
        {
            Playback?.Stop();
            Playback?.MoveToStart();

            MoveSlider(TimeSpan.Zero);
            Playback?.Start();
        }
        else
            Playlist.Previous();
    }

    public void UpdateButtons()
    {
        NotifyOfPropertyChange(() => CanHitNext);
        NotifyOfPropertyChange(() => CanHitPrevious);
        NotifyOfPropertyChange(() => CanHitPlayPause);

        NotifyOfPropertyChange(() => PlayPauseIcon);
        NotifyOfPropertyChange(() => MaximumTime);
        NotifyOfPropertyChange(() => CurrentTime);
        NotifyOfPropertyChange(() => CurrentSpeed);

        var overlay = Overlay;
        if (overlay is not null)
        {
            var status =
                Playlist.OpenedFile is null ? MediaOverlay.Status.Closed :
                Playback is null ? MediaOverlay.Status.Stopped :
                Playback.IsRunning ? MediaOverlay.Status.Playing :
                MediaOverlay.Status.Paused;

            var file = Playlist.OpenedFile;
            string? title = null, artist = null;
            if (file is not null)
            {
                var position = $"{file.Position}/{Playlist.GetPlaylist().Count}";
                title  = file.Title;
                artist = $"Playing {position} {CurrentTime:mm\\:ss}";
            }

            overlay.Update(status, CanHitPlayPause, CanHitNext, CanHitPrevious, title, artist);
        }
    }

    private int ApplyNoteSettings(Keyboard.Instrument instrument, int noteId)
    {
        noteId -= Playlist.OpenedFile?.History.Key ?? SettingsPage.KeyOffset;
        return SettingsPage.Transpose is not null
            ? LyrePlayer.TransposeNote(instrument, ref noteId, SettingsPage.Transpose.Value.Key)
            : noteId;
    }

    private async Task InitializePlayback()
    {
        Playback?.Stop();
        Playback?.Dispose();

        if (Playlist.OpenedFile is null)
            return;

        // The song's tracks aren't loaded yet (it's still being opened). Setting up now
        // would replace the song's notes with nothing.
        if (MidiTracks.Count == 0)
            return;

        // Playback uses its own copy of the checked tracks. The song itself is never changed,
        // so fitting notes, merging or a half-finished setup can't leave a song with no notes.
        var midi = new Melanchall.DryWetMidi.Core.MidiFile(MidiTracks
            .Where(t => t.IsChecked)
            .Select(t => (TrackChunk) t.Track.Clone()))
        {
            TimeDivision = Playlist.OpenedFile.Midi.TimeDivision
        };

        if (Playlist.OpenedFile.MergeNotes ?? Settings.MergeNotes)
        {
            midi.MergeObjects(ObjectType.Note, new()
            {
                VelocityMergingPolicy = VelocityMergingPolicy.Average,
                Tolerance = new MetricTimeSpan(0, 0, 0, (int) Settings.MergeMilliseconds)
            });
        }

        // Move each track to the octave that suits the instrument, fold stray notes onto
        // the nearest octave that has a key instead of skipping them, and add chords on
        // chord instruments.
        NoteFitter.Fit(midi, SettingsPage.SelectedInstrument.Key, Playlist.OpenedFile.History.Key);

        // Check for notes that cannot be played even after transposing.
        var outOfRange = midi.GetNotes().Where(n => !LyrePlayer.TryGetKey(
            SettingsPage.SelectedLayout.Key,
            SettingsPage.SelectedInstrument.Key,
            ApplyNoteSettings(SettingsPage.SelectedInstrument.Key, n.NoteNumber), out _));

        if (Playlist.OpenedFile.History.Transpose is null && outOfRange.Any())
        {
            await Application.Current.Dispatcher.Invoke(async () =>
            {
                var options = new Enum[] { Transpose.Up, Transpose.Down };
                var exceptionDialog = new ErrorContentDialog(
                    new MissingNotesException(
                        "Some notes cannot be played by this instrument, and may play incorrectly. " +
                        "This can be solved by snapping to the nearest semitone. " +
                        "You can choose to shift the notes up or down, or ignore the missing notes."),
                    options, "Ignore");

                var result = await exceptionDialog.ShowAsync();

                SettingsPage.Transpose = result switch
                {
                    ContentDialogResult.Primary   => TransposeNames.ElementAt(1),
                    ContentDialogResult.Secondary => TransposeNames.ElementAt(2),
                    _                             => TransposeNames.ElementAt(0)
                };
            });
        }

        var playback = midi.GetPlayback();

        Playback                      =  playback;
        playback.Speed                =  CurrentSpeed;
        playback.InterruptNotesOnStop =  true;
        playback.Finished             += (_, _) => Application.Current.Dispatcher.InvokeAsync(Next);
        playback.EventPlayed          += OnNoteEvent;

        playback.Started += (_, _) =>
        {
            _timeWatcher.RemoveAllPlaybacks();
            _timeWatcher.AddPlayback(playback, TimeSpanType.Metric);
            _timeWatcher.Start();

            UpdateButtons();
        };

        playback.Stopped += (_, _) =>
        {
            _timeWatcher.Stop();

            UpdateButtons();
        };

        UpdateButtons();
    }

    private void InitializeTracks()
    {
        if (Playlist.OpenedFile?.Midi is null)
            return;

        MidiTracks.Clear();
        MidiTracks.AddRange(Playlist.OpenedFile
            .Midi.GetTrackChunks()
            .Select(t => new MidiTrack(_events, t)));
    }

    private void MoveSlider(TimeSpan value)
    {
        _ignoreSliderChange = true;
        SongPosition        = value.TotalSeconds;
    }

    private void OnNoteEvent(object? sender, MidiEventPlayedEventArgs e)
    {
        if (e.Event is not NoteEvent noteEvent)
            return;

        PlayNote(noteEvent);
    }

    private void PlayNote(NoteEvent noteEvent)
    {
        var layout = SettingsPage.SelectedLayout.Key;
        var instrument = SettingsPage.SelectedInstrument.Key;
        var note = ApplyNoteSettings(instrument, noteEvent.NoteNumber);

        // Hold modes: 0 = tap every note, 1 = hold as long as the MIDI note lasts,
        // 2 = hold every note for a fixed time chosen in Settings.
        var song = Playlist.OpenedFile;
        var holdMode = song?.HoldMode ?? Settings.HoldMode;
        var isNoteOff = noteEvent.EventType == MidiEventType.NoteOff
            || (noteEvent.EventType == MidiEventType.NoteOn && noteEvent.Velocity <= 0);

        if (isNoteOff)
        {
            // In fixed mode the timer releases the key, not the MIDI.
            if (holdMode != 2)
                SendKey(note, layout, instrument, KeyAction.Up);
            return;
        }

        if (noteEvent.EventType != MidiEventType.NoteOn)
            return;

        switch (holdMode)
        {
            case 1:
                SendKey(note, layout, instrument, KeyAction.Down);
                break;
            case 2:
                HoldFor(note, layout, instrument, song?.HoldMilliseconds ?? Settings.HoldMilliseconds);
                break;
            default:
                SendKey(note, layout, instrument, KeyAction.Press);
                break;
        }
    }

    private async void HoldFor(int note, Keyboard.Layout layout, Keyboard.Instrument instrument, uint milliseconds)
    {
        int press;
        lock (_heldPresses)
        {
            press              = _heldPresses.GetValueOrDefault(note) + 1;
            _heldPresses[note] = press;
        }

        SendKey(note, layout, instrument, KeyAction.Down);
        await Task.Delay(TimeSpan.FromMilliseconds(Math.Max(1, milliseconds)));

        lock (_heldPresses)
        {
            // A newer press of this key is still being held, so leave it down.
            if (_heldPresses.GetValueOrDefault(note) != press)
                return;
        }

        SendKey(note, layout, instrument, KeyAction.Up);
    }

    private enum KeyAction { Down, Up, Press }

    /// <summary>
    ///     Presses or releases the key for a note. Keys only go to Genshin: when another window is
    ///     active, presses are skipped (so nothing is typed into it) unless the experimental
    ///     background mode is on, which posts the keys to the game window instead.
    /// </summary>
    private static void SendKey(int note, Keyboard.Layout layout, Keyboard.Instrument instrument, KeyAction action)
    {
        var focused = WindowHelper.IsGameFocused();

        if (!focused && Settings.FocusMode == 2)
        {
            if (!LyrePlayer.TryGetKey(layout, instrument, note, out var key)) return;
            if (action != KeyAction.Up) WindowHelper.PostKeyToGame((ushort) key, true);
            if (action != KeyAction.Down) WindowHelper.PostKeyToGame((ushort) key, false);
            return;
        }

        // Releasing a key is always safe; pressing one would type into the other window.
        if (!focused && action != KeyAction.Up) return;

        switch (action)
        {
            case KeyAction.Down:
                LyrePlayer.NoteDown(note, layout, instrument);
                break;
            case KeyAction.Up:
                LyrePlayer.NoteUp(note, layout, instrument);
                break;
            default:
                LyrePlayer.PlayNote(note, layout, instrument);
                break;
        }
    }
}