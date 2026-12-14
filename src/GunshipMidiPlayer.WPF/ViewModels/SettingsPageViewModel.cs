using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using GunshipMidiPlayer.Data;
using GunshipMidiPlayer.Data.Entities;
using GunshipMidiPlayer.Data.Git;
using GunshipMidiPlayer.Data.Notification;
using GunshipMidiPlayer.Data.Properties;
using GunshipMidiPlayer.WPF.Core;
using JetBrains.Annotations;
using Melanchall.DryWetMidi.Interaction;
using Microsoft.Win32;
using ModernWpf;
using ModernWpf.Controls;
using Stylet;
using StyletIoC;
using Wpf.Ui.Appearance;
using Wpf.Ui.Mvvm.Contracts;
using static GunshipMidiPlayer.Data.Entities.Transpose;
using WinKey = System.Windows.Input.Key;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using ModifierKeys = System.Windows.Input.ModifierKeys;

namespace GunshipMidiPlayer.WPF.ViewModels;

public class SettingsPageViewModel : Screen, IHasPagePicture
{
    public static readonly Dictionary<Transpose, string> TransposeNames = new()
    {
        [Ignore] = "Ignore notes",
        [Up]     = "Shift one semitone up",
        [Down]   = "Shift one semitone down"
    };

    /// <summary>Short names for the Transpose column in the song list.</summary>
    public static readonly Dictionary<Transpose, string> TransposeShortNames = new()
    {
        [Ignore] = "No",
        [Up]     = "Up",
        [Down]   = "Down"
    };

    public static readonly Dictionary<int, string> HoldModeNames = new()
    {
        [0] = "Off (tap every note)",
        [1] = "Like the MIDI",
        [2] = "Fixed time"
    };

    public static List<double> SpeedPresets { get; } = new() { 0.25, 0.5, 0.75, 1, 1.25, 1.5, 1.75, 2 };

    public static List<Palette> Palettes => Palette.All;

    public static readonly Dictionary<int, string> FocusModeNames = new()
    {
        [1] = "Jump back to Genshin",
        [0] = "Pause, resume when back in Genshin",
        [2] = "Keep playing (experimental)"
    };

    private static readonly Settings Settings = Settings.Default;
    private readonly IContainer _ioc;
    private readonly IEventAggregator _events;
    private readonly IThemeService _theme;
    private readonly MainWindowViewModel _main;
    private int _keyOffset;

    public SettingsPageViewModel(IContainer ioc, MainWindowViewModel main)
    {
        _ioc    = ioc;
        _events = ioc.Get<IEventAggregator>();
        _theme  = ioc.Get<IThemeService>();
        _main   = main;

        _keyOffset = Playlist.OpenedFile?.History.Key ?? 0;

        // Instruments are grouped by which in-game layout they share.
        Instruments        = CreateInstrumentList();
        DefaultInstruments = CreateInstrumentList();
        SelectedInstrument = FindInstrument(Settings.SelectedInstrument);
        DefaultInstrument  = FindInstrument(Settings.DefaultInstrument);

        NoteFitter.Chords = SelectedChordStyle.Key;
        SelectedPalette = Palettes.ElementAtOrDefault(Settings.Palette) ?? Palettes[0];
        UpdateCustomPalette();
        LoadPictures();

        ThemeManager.Current.ApplicationTheme = Settings.AppTheme switch
        {
            0 => ApplicationTheme.Light,
            1 => ApplicationTheme.Dark,
            _ => null
        };
    }

    public bool AutoCheckUpdates { get; set; } = Settings.AutoCheckUpdates;

    /// <summary>Keeps the player window above every other window.</summary>
    public bool AlwaysOnTop { get; set; } = Settings.AlwaysOnTop;

    /// <summary>Song rows show only the song's name, not where the file is. On by default.</summary>
    public bool HideFileLocations { get; set; } = Settings.HideFileLocations;

    /// <summary>Use the purple chord row and the flat (b) keys. On by default.</summary>
    public bool UseSpecialKeys { get; set; } = Keyboard.UseSpecialKeys = Settings.UseSpecialKeys;

    /// <summary>Move notes that are too high or too low into range. Off = skip them. On by default.</summary>
    public bool PlayOutOfRange { get; set; } = Keyboard.PlayOutOfRange = Settings.PlayOutOfRange;

    /// <summary>
    ///     Ukulele, Lingering Euphonia and Vintage Lyre get a full arrangement that always puts every
    ///     note on a key, so "Too high or too low notes" changes nothing there and is greyed out.
    /// </summary>
    public bool CanChangeOutOfRange => !Arranger.Arranges(SelectedInstrument.Key);

    /// <summary>How often the purple chord keys are strummed (Ukulele, Lingering Euphonia).</summary>
    public static Dictionary<NoteFitter.ChordStyle, string> ChordStyleNames { get; } = new()
    {
        [NoteFitter.ChordStyle.Changes]       = "On every chord change",
        [NoteFitter.ChordStyle.Bars]          = "Once per bar",
        [NoteFitter.ChordStyle.MelodyAndBars] = "Once per bar, melody only on the note keys"
    };

    public KeyValuePair<NoteFitter.ChordStyle, string> SelectedChordStyle { get; set; } =
        ChordStyleNames.FirstOrDefault(c => (int) c.Key == Settings.PurpleChordStyle, ChordStyleNames.Last());

    public Hotkey StopHotkey { get; set; } = Hotkey.Parse(Settings.StopHotkey) ?? new(WinKey.Escape, ModifierKeys.None);

    public Hotkey ResumeHotkey { get; set; } = Hotkey.Parse(Settings.ResumeHotkey) ?? new(WinKey.Enter, ModifierKeys.Shift);

    public string StopHotkeyText => RecordingHotkey == "stop" ? "Press the new keys..." : StopHotkey.ToString();

    public string ResumeHotkeyText => RecordingHotkey == "resume" ? "Press the new keys..." : ResumeHotkey.ToString();

    /// <summary>Which hotkey box is waiting for keys: "stop", "resume" or null.</summary>
    public string? RecordingHotkey { get; set; }

    public KeyValuePair<int, string> SelectedFocusMode { get; set; } =
        FocusModeNames.FirstOrDefault(m => m.Key == Settings.FocusMode, FocusModeNames.ElementAt(0));

    public string FocusModeHelp => SelectedFocusMode.Key switch
    {
        0 => "The song pauses so keys never type into your other window, and carries on when you click back into Genshin.",
        1 => "Default. Click links and scroll through other apps (e.g. social media) while the song keeps playing: Genshin comes back to the front a moment after each click. Scrolling with the mouse wheel works without clicking. Typing in other windows won't work while a song plays.",
        _ => "Tries to send keys to Genshin without bringing it to the front. Genshin may ignore keys sent this way, so test it first."
    };

    public ImageSource? BannerImage { get; set; } = PageImages.Get("settings");

    public SettingsPageViewModel AppSettings => this;

    /// <summary>True while the Customize panel (paintbrush) is open.</summary>
    public bool IsCustomizing { get; set; }

    /// <summary>Fonts installed on this PC, for the Customize panel.</summary>
    public static List<string> FontNames { get; } = Fonts.SystemFontFamilies
        .Select(f => f.Source)
        .OrderBy(name => name)
        .ToList();

    /// <summary>The font used across the whole app.</summary>
    public string AppFont { get; set; } = Settings.AppFont;

    public FontFamily AppFontFamily => new(string.IsNullOrWhiteSpace(AppFont) ? "Segoe UI" : AppFont);

    public bool HasBannerImage => BannerImage is not null;

    public bool IncludeBetaUpdates { get; set; } = Settings.IncludeBetaUpdates;

    public bool IsCheckingUpdate { get; set; }

    public bool MergeNotes { get; set; } = Settings.MergeNotes;

    public bool NeedsUpdate => ProgramVersion < LatestVersion.Version;

    public bool IsUpToDate => HasCheckedUpdate && !NeedsUpdate && !UpdateFailed;

    public bool HasCheckedUpdate { get; set; }

    public bool UpdateFailed { get; set; }

    [UsedImplicitly]
    public static Dictionary<int, string> KeyOffsets { get; } = new()
    {
        [-27] = "A0",
        [-26] = "A♯0",
        [-25] = "B0",
        [-24] = "C1",
        [-23] = "C♯1",
        [-22] = "D1",
        [-21] = "D♯1",
        [-20] = "E1",
        [-19] = "F1",
        [-18] = "F♯1",
        [-17] = "G1",
        [-16] = "G♯1",
        [-15] = "A1",
        [-14] = "A♯1",
        [-13] = "B1",
        [-12] = "C2",
        [-11] = "C♯2",
        [-10] = "D2",
        [-9]  = "D♯2",
        [-8]  = "E2",
        [-7]  = "F2",
        [-6]  = "F♯2",
        [-5]  = "G2",
        [-4]  = "G♯2",
        [-3]  = "A2",
        [-2]  = "A♯2",
        [-1]  = "B2",
        [0]   = "C3",
        [1]   = "C♯3",
        [2]   = "D3",
        [3]   = "D♯3",
        [4]   = "E3",
        [5]   = "F3",
        [6]   = "F♯3",
        [7]   = "G3",
        [8]   = "G♯3",
        [9]   = "A3",
        [10]  = "A♯3",
        [11]  = "B3",
        [12]  = "C4 Middle C",
        [13]  = "C♯4",
        [14]  = "D4",
        [15]  = "D♯4",
        [16]  = "E4",
        [17]  = "F4",
        [18]  = "F♯4",
        [19]  = "G4",
        [20]  = "G♯4",
        [21]  = "A4 Concert Pitch",
        [22]  = "A♯4",
        [23]  = "B4",
        [24]  = "C5"
    };

    public GitVersion LatestVersion { get; set; } = new();

    public int KeyOffset
    {
        get => _keyOffset;
        set => SetAndNotify(ref _keyOffset, Math.Clamp(value, MinOffset, MaxOffset));
    }

    public int MaxOffset => KeyOffsets.Keys.Max();

    public int MinOffset => KeyOffsets.Keys.Min();

    public KeyValuePair<Keyboard.Instrument, string> SelectedInstrument { get; set; }

    public ListCollectionView Instruments { get; }

    // Defaults for new songs. Speed, hold notes and merge notes below are defaults too.
    public ListCollectionView DefaultInstruments { get; }

    public KeyValuePair<Keyboard.Instrument, string> DefaultInstrument { get; set; }

    /// <summary>Find the best key for every new song instead of using <see cref="DefaultKey" />.</summary>
    public bool DefaultAutoKey { get; set; } = Settings.DefaultAutoKey;

    public bool IsDefaultKeyFixed => !DefaultAutoKey;

    public int DefaultKey { get; set; } = KeyOffsets.ContainsKey(Settings.DefaultKey) ? Settings.DefaultKey : 0;

    public KeyValuePair<Transpose, string> DefaultTranspose { get; set; } =
        TransposeShortNames.FirstOrDefault(t => (int) t.Key == Settings.DefaultTranspose, TransposeShortNames.First());

    public KeyValuePair<Keyboard.Layout, string> SelectedLayout { get; set; }

    public KeyValuePair<Transpose, string>? Transpose { get; set; }

    /// <summary>Playback speed, 1 = normal. Can be any value the user types.</summary>
    public double Speed { get; set; } = Settings.SpeedValue > 0 ? Settings.SpeedValue : 1;

    /// <summary>The preset button that matches <see cref="Speed" />, if any.</summary>
    public object? SelectedSpeedPreset
    {
        get => SpeedPresets.Contains(Speed) ? Speed : null;
        set
        {
            if (value is double speed) Speed = speed;
        }
    }

    public KeyValuePair<int, string> SelectedHoldMode { get; set; } =
        HoldModeNames.FirstOrDefault(m => m.Key == Settings.HoldMode, HoldModeNames.ElementAt(1));

    public bool IsFixedHold => SelectedHoldMode.Key == 2;

    public uint HoldMilliseconds { get; set; } = Settings.HoldMilliseconds;

    public Palette SelectedPalette { get; set; }

    /// <summary>The Custom palette's accent colour as #RRGGBB (empty until the user picks one).</summary>
    public string CustomAccent { get; set; } = Settings.CustomAccent;

    /// <summary>The Custom palette's background colour as #RRGGBB (empty until the user picks one).</summary>
    public string CustomBackground { get; set; } = Settings.CustomBackground;

    /// <summary>Shows the accent / background colour buttons when the Custom palette is picked.</summary>
    public bool IsCustomPalette => SelectedPalette?.IsCustom == true;

    public SolidColorBrush CustomAccentBrush => new(Palette.Custom.DarkAccent);

    public SolidColorBrush CustomBackgroundBrush => new(Palette.Custom.DarkBackground);

    public SolidColorBrush WindowBackground { get; set; } = new(Colors.Transparent);

    // ---- The three pictures: 1 top (banner), 2 middle (behind the page), 3 side (Playlists column) ----

    /// <summary>The All songs look's pictures and dimming. Every playlist starts from these.</summary>
    private readonly PlaylistLook _library = LoadLibraryLookWithOldPicture();

    public ImageSource? MiddleImage { get; private set; }

    public ImageSource? SideImage { get; private set; }

    public bool HasMiddleImage => MiddleImage is not null;

    public bool HasSideImage => SideImage is not null;

    public int TopDim { get; set; }

    public int MiddleDim { get; set; } = 70;

    public int SideDim { get; set; } = 70;

    public double TopDimOpacity => TopDim / 100.0;

    public double MiddleDimOpacity => MiddleDim / 100.0;

    public double SideDimOpacity => SideDim / 100.0;

    // Customize shows each picture's opacity (0-100); it is saved as how much the picture is dimmed.
    [PropertyChanged.DependsOn(nameof(TopDim))]
    public int TopOpacity { get => 100 - TopDim; set => TopDim = 100 - Math.Clamp(value, 0, 100); }

    [PropertyChanged.DependsOn(nameof(MiddleDim))]
    public int MiddleOpacity { get => 100 - MiddleDim; set => MiddleDim = 100 - Math.Clamp(value, 0, 100); }

    [PropertyChanged.DependsOn(nameof(SideDim))]
    public int SideOpacity { get => 100 - SideDim; set => SideDim = 100 - Math.Clamp(value, 0, 100); }

    /// <summary>"Remove" on All songs; on a playlist it goes back to All songs' picture.</summary>
    public string RemovePictureText => IsOnPlaylist ? "Use All songs'" : "Remove";

    private static PlaylistLook LoadLibraryLookWithOldPicture()
    {
        var look = PlaylistStore.LoadLibraryLook();
        // The old window background picture becomes the middle picture.
        if (look.MiddleImage is null && !string.IsNullOrWhiteSpace(Settings.BackgroundImage))
        {
            look.MiddleImage = Settings.BackgroundImage;
            look.MiddleDim   = Settings.BackgroundDim;
            PlaylistStore.SaveLibraryLook(look);
        }

        return look;
    }

    /// <summary>The game's location as shown in Settings, without the user name.</summary>
    public static string GenshinLocationShown => Privacy.Mask(GenshinLocation);

    public static string GenshinLocation
    {
        get => Settings.GenshinLocation;
        set => Settings.GenshinLocation = value;
    }

    public string Key => $"Key: {KeyOffsets[KeyOffset]}";

    [UsedImplicitly] public string UpdateString { get; set; } = string.Empty;

    public uint MergeMilliseconds { get; set; } = Settings.MergeMilliseconds;

    public static Version ProgramVersion => Assembly.GetExecutingAssembly().GetName().Version!;

    private PlaylistViewModel Playlist => _main.PlaylistView;

    public async Task<bool> TryGetLocationAsync()
    {
        var locations = new[]
        {
            // User set location
            Settings.GenshinLocation,

            // Default install location
            @"C:\Program Files\Genshin Impact\Genshin Impact Game\GenshinImpact.exe",
            @"C:\Program Files\Genshin Impact\Genshin Impact Game\YuanShen.exe",

            // Custom install location
            Path.Combine(WindowHelper.InstallLocation ?? string.Empty, @"Genshin Impact Game\GenshinImpact.exe"),
            Path.Combine(WindowHelper.InstallLocation ?? string.Empty, @"Genshin Impact Game\YuanShen.exe"),

            // Relative location
            AppContext.BaseDirectory + "GenshinImpact.exe",
            AppContext.BaseDirectory + "YuanShen.exe"
        };

        foreach (var location in locations)
        {
            if (await TrySetLocationAsync(location))
                return true;
        }

        return false;
    }

    public async Task CheckForUpdate()
    {
        if (IsCheckingUpdate)
            return;

        UpdateString     = "Checking for updates...";
        IsCheckingUpdate = true;
        UpdateFailed     = false;

        try
        {
            LatestVersion = await GetLatestVersion() ?? new GitVersion();
            HasCheckedUpdate = true;
            UpdateString = LatestVersion.Version > ProgramVersion
                ? "(Update available!)"
                : string.Empty;
        }
        catch (Exception)
        {
            UpdateString = "Couldn't check for updates.";
            UpdateFailed = true;
        }
        finally
        {
            IsCheckingUpdate = false;
            NotifyOfPropertyChange(() => NeedsUpdate);
            NotifyOfPropertyChange(() => IsUpToDate);
        }
    }

    /// <summary>Settings > Missing songs: shows the missing songs window again.</summary>
    [UsedImplicitly]
    public Task FindMissingSongs() => Playlist.FindMissingSongs();

    public async Task LocationMissing()
    {
        var dialog = new ContentDialog
        {
            Title   = "Error",
            Content = "Could not find Game's Location, please find GenshinImpact.exe or YuanShen.exe",

            PrimaryButtonText   = "Find Manually...",
            SecondaryButtonText = "Ignore (Notes might not play)",
            CloseButtonText     = "Exit"
        };

        var result = await dialog.ShowAsync();

        switch (result)
        {
            case ContentDialogResult.None:
                RequestClose();
                break;
            case ContentDialogResult.Primary:
                await SetLocation();
                break;
            case ContentDialogResult.Secondary:
                break;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(result), result, $"Invalid {nameof(ContentDialogResult)}");
        }
    }

    [PublicAPI]
    public async Task SetLocation()
    {
        var openFileDialog = new OpenFileDialog
        {
            Filter = "Executable|*.exe|All files (*.*)|*.*",
            InitialDirectory = WindowHelper.InstallLocation is null
                ? @"C:\Program Files\Genshin Impact\Genshin Impact Game\"
                : Path.Combine(WindowHelper.InstallLocation, "Genshin Impact Game")
        };

        var success = openFileDialog.ShowDialog() == true;
        var set = await TrySetLocationAsync(openFileDialog.FileName);

        if (!(success && set)) await LocationMissing();
    }

    [UsedImplicitly]
    [PropertyChanged.SuppressPropertyChangedWarnings]
    public void OnThemeChanged()
    {
        _theme.SetTheme(ThemeManager.Current.ApplicationTheme switch
        {
            ApplicationTheme.Light => ThemeType.Light,
            ApplicationTheme.Dark  => ThemeType.Dark,
            _                      => _theme.GetSystemTheme()
        });

        Settings.Modify(s => s.AppTheme = (int?) ThemeManager.Current.ApplicationTheme ?? -1);
        ApplyAppearance();
    }

    /// <summary>Applies the palette, accent colour and background to the whole app.</summary>
    public void ApplyAppearance()
    {
        var dark = ThemeManager.Current.ActualApplicationTheme == ApplicationTheme.Dark;
        var palette = SelectedPalette;
        if (palette.IsCustom) UpdateCustomPalette();
        var accent = dark ? palette.DarkAccent : palette.LightAccent;

        // Fade the window colour instead of jumping, e.g. when opening a playlist with its own look.
        var target = dark ? palette.DarkBackground : palette.LightBackground;
        if (WindowBackground.IsFrozen) WindowBackground = new(WindowBackground.Color);
        WindowBackground.BeginAnimation(SolidColorBrush.ColorProperty,
            new System.Windows.Media.Animation.ColorAnimation(target, TimeSpan.FromMilliseconds(350)));

        ThemeManager.Current.AccentColor = accent;
        Accent.Apply(accent, dark ? ThemeType.Dark : ThemeType.Light);

        // ModernWpf controls read their font from this resource.
        System.Windows.Application.Current.Resources["ContentControlThemeFontFamily"] = AppFontFamily;
    }

    private static string? AskForPicture()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|All files (*.*)|*.*"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    [UsedImplicitly]
    public void ChooseMiddlePicture()
    {
        if (AskForPicture() is not { } path) return;
        SavePictures(l => l.MiddleImage = path);
    }

    [UsedImplicitly]
    public void RemoveMiddlePicture() => SavePictures(l =>
    {
        // On a playlist: follow All songs again. On All songs: no picture.
        l.MiddleImage     = l == _library ? string.Empty : null;
        l.BackgroundImage = null;
    });

    [UsedImplicitly]
    public void ChooseSidePicture()
    {
        if (AskForPicture() is not { } path) return;
        SavePictures(l => l.SideImage = path);
    }

    [UsedImplicitly]
    public void RemoveSidePicture() => SavePictures(l => l.SideImage = l == _library ? string.Empty : null);

    /// <summary>Saves a picture or dimming change to the open playlist, or to All songs.</summary>
    private void SavePictures(Action<PlaylistLook> change, bool reload = true)
    {
        if (_loadingLook) return;

        if (LookPlaylist is { } playlist)
        {
            playlist.Look ??= new PlaylistLook();
            change(playlist.Look);
            Playlist.SavePlaylists();
            NotifyOfPropertyChange(() => HasOwnLook);
        }
        else
        {
            change(_library);
            PlaylistStore.SaveLibraryLook(_library);
        }

        if (reload) LoadPictures();
    }

    /// <summary>Shows the open playlist's pictures; anything it hasn't set comes from All songs.</summary>
    private void LoadPictures()
    {
        var look = LookPlaylist?.Look;
        MiddleImage = PageImages.Load(look?.MiddleImage ?? look?.BackgroundImage ?? _library.MiddleImage);
        SideImage   = PageImages.Load(look?.SideImage ?? _library.SideImage);

        _loadingLook = true;
        try
        {
            TopDim    = look?.TopDim ?? _library.TopDim ?? 0;
            MiddleDim = look?.MiddleDim ?? look?.BackgroundDim ?? _library.MiddleDim ?? 70;
            SideDim   = look?.SideDim ?? _library.SideDim ?? 70;
        }
        finally
        {
            _loadingLook = false;
        }

        NotifyOfPropertyChange(() => HasMiddleImage);
        NotifyOfPropertyChange(() => HasSideImage);
        NotifyOfPropertyChange(() => RemovePictureText);
    }

    [UsedImplicitly]
    private void OnTopDimChanged() => SavePictures(l => l.TopDim = TopDim, reload: false);

    [UsedImplicitly]
    private void OnMiddleDimChanged() => SavePictures(l => l.MiddleDim = MiddleDim, reload: false);

    [UsedImplicitly]
    private void OnSideDimChanged() => SavePictures(l => l.SideDim = SideDim, reload: false);

    /// <summary>Opens the colour picker for the Custom palette's accent colour.</summary>
    [UsedImplicitly]
    public async void PickAccentColour()
    {
        var colour = await ColorPickerViewModel.Pick(_ioc, "Accent colour", Palette.Custom.DarkAccent);
        if (colour is not null) CustomAccent = Palette.ToHex(colour.Value);
    }

    /// <summary>Opens the colour picker for the Custom palette's background colour.</summary>
    [UsedImplicitly]
    public async void PickBackgroundColour()
    {
        var colour = await ColorPickerViewModel.Pick(_ioc, "Background colour", Palette.Custom.DarkBackground);
        if (colour is not null) CustomBackground = Palette.ToHex(colour.Value);
    }

    /// <summary>Puts the picked colours into the Custom palette (unpicked ones keep its current colour).</summary>
    private void UpdateCustomPalette()
    {
        var custom = Palette.Custom;
        custom.SetCustom(
            Palette.TryParse(CustomAccent) ?? custom.DarkAccent,
            Palette.TryParse(CustomBackground) ?? custom.DarkBackground);
        NotifyOfPropertyChange(() => CustomAccentBrush);
        NotifyOfPropertyChange(() => CustomBackgroundBrush);
    }

    [UsedImplicitly]
    public void ToggleCustomize() => IsCustomizing = !IsCustomizing;

    [UsedImplicitly]
    public void CloseCustomize() => IsCustomizing = false;

    /// <summary>Changes the picture of the page that's open.</summary>
    [UsedImplicitly]
    public void ChangePagePicture() => (_main.ActiveItem as IHasPagePicture)?.ChangePicture();

    [UsedImplicitly]
    public void RemovePagePicture() => (_main.ActiveItem as IHasPagePicture)?.RemovePicture();

    [UsedImplicitly]
    private void OnAppFontChanged()
    {
        SaveLook(l => l.Font = AppFont, s => s.AppFont = AppFont);
        ApplyAppearance();
    }

    [UsedImplicitly]
    public void ToggleAlwaysOnTop() => AlwaysOnTop = !AlwaysOnTop;

    [UsedImplicitly]
    public void StartRecordingStop() => RecordingHotkey = "stop";

    [UsedImplicitly]
    public void StartRecordingResume() => RecordingHotkey = "resume";

    /// <summary>Records the keys pressed while a hotkey box is focused.</summary>
    [UsedImplicitly]
    public void RecordHotkey(object sender, KeyEventArgs e)
    {
        if (RecordingHotkey is null) return;

        var key = e.Key == WinKey.System ? e.SystemKey : e.Key;
        e.Handled = true;
        if (Hotkey.IsModifierKey(key)) return;

        var hotkey = new Hotkey(key, System.Windows.Input.Keyboard.Modifiers);
        if (RecordingHotkey == "stop")
        {
            StopHotkey = hotkey;
            Settings.Modify(s => s.StopHotkey = hotkey.ToSettingString());
        }
        else
        {
            ResumeHotkey = hotkey;
            Settings.Modify(s => s.ResumeHotkey = hotkey.ToSettingString());
        }

        RecordingHotkey = null;
    }

    [UsedImplicitly]
    public void StopRecordingHotkey() => RecordingHotkey = null;

    [UsedImplicitly]
    public void ChangePicture()
    {
        var image = PageImages.Choose("settings");
        if (image is not null) BannerImage = image;
    }

    [UsedImplicitly]
    public void RemovePicture()
    {
        PageImages.Remove("settings");
        BannerImage = null;
    }

    [UsedImplicitly]
    private void OnAlwaysOnTopChanged() => Settings.Modify(s => s.AlwaysOnTop = AlwaysOnTop);

    [UsedImplicitly]
    private void OnHideFileLocationsChanged() => Settings.Modify(s => s.HideFileLocations = HideFileLocations);

    [UsedImplicitly]
    private void OnUseSpecialKeysChanged()
    {
        Keyboard.UseSpecialKeys = UseSpecialKeys;
        Settings.Modify(s => s.UseSpecialKeys = UseSpecialKeys);
        _events.Publish(this); // Fits the open song again.
    }

    [UsedImplicitly]
    private void OnSelectedChordStyleChanged()
    {
        NoteFitter.Chords = SelectedChordStyle.Key;
        Settings.Modify(s => s.PurpleChordStyle = (int) SelectedChordStyle.Key);
        _events.Publish(this); // Fits the open song again.
    }

    [UsedImplicitly]
    private void OnPlayOutOfRangeChanged()
    {
        Keyboard.PlayOutOfRange = PlayOutOfRange;
        Settings.Modify(s => s.PlayOutOfRange = PlayOutOfRange);
        _events.Publish(this); // Fits the open song again.
    }

    [UsedImplicitly]
    private void OnSelectedFocusModeChanged()
    {
        var mode = SelectedFocusMode.Key;
        Settings.Modify(s => s.FocusMode = mode);
    }

    /// <summary>
    ///     The key (offset) that lets the most notes of a song be played on an instrument.
    ///     Used to pick a key for each song as it's added.
    /// </summary>
    public static int FindBestKey(GunshipMidiPlayer.Data.Midi.MidiFile file, Keyboard.Instrument instrument)
    {
        var playable = Keyboard.GetSingleNotes(instrument);
        // Channel 10 (index 9) is drums, which have no real pitch.
        var pitches = file.Midi.GetNotes()
            .Where(n => n.Channel != 9)
            .Select(n => (int) n.NoteNumber)
            .ToList();
        if (pitches.Count == 0) return 0;

        var min = KeyOffsets.Keys.Min();
        var max = KeyOffsets.Keys.Max();
        return Enumerable.Range(min, max - min + 1)
            .Select(offset => (Offset: offset, Count: pitches.Count(p => playable.Contains(p - offset))))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => Math.Abs(r.Offset))
            .First().Offset;
    }

    private static int InstrumentGroupRank(Keyboard.Instrument instrument)
        => InstrumentGroupConverter.Rank(instrument);

    /// <summary>
    ///     The instruments, grouped by which in-game layout they share. Each picker gets its own
    ///     list so picking in one doesn't change the others.
    /// </summary>
    /// <summary>The instruments in the same order as the grouped pickers, for the song rows.</summary>
    public static List<KeyValuePair<Keyboard.Instrument, string>> SortedInstruments { get; } = Keyboard.InstrumentNames
        .OrderBy(i => InstrumentGroupRank(i.Key))
        .ThenBy(i => i.Value, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static ListCollectionView CreateInstrumentList()
    {
        var view = new ListCollectionView(Keyboard.InstrumentNames
            .OrderBy(i => InstrumentGroupRank(i.Key))
            .ThenBy(i => i.Value, StringComparer.OrdinalIgnoreCase)
            .ToList());
        view.GroupDescriptions!.Add(new PropertyGroupDescription("Key", new InstrumentGroupConverter()));
        return view;
    }

    public static KeyValuePair<Keyboard.Instrument, string> FindInstrument(int instrument)
        => Keyboard.InstrumentNames.FirstOrDefault(i => (int) i.Key == instrument, Keyboard.InstrumentNames.First());

    /// <summary>The settings a newly added song starts with, as chosen under "Defaults for new songs".</summary>
    public NewSongOptions DefaultSongOptions => new()
    {
        Instrument       = DefaultInstrument.Key,
        AutoKey          = DefaultAutoKey,
        Key              = DefaultKey,
        Transpose        = DefaultTranspose.Key,
        Speed            = Speed,
        HoldMode         = SelectedHoldMode.Key,
        HoldMilliseconds = HoldMilliseconds,
        MergeNotes       = MergeNotes
    };

    protected override void OnActivate()
    {
        if (AutoCheckUpdates)
            _ = CheckForUpdate();
    }

    private async Task<bool> TrySetLocationAsync(string? location)
    {
        if (!File.Exists(location)) return false;
        if (Path.GetFileName(location).Equals("launcher.exe", StringComparison.OrdinalIgnoreCase))
        {
            var dialog = new ContentDialog
            {
                Title   = "Incorrect Location",
                Content = "launcher.exe is not the game, please find GenshinImpact.exe",

                CloseButtonText = "Ok"
            };

            await dialog.ShowAsync();
            return false;
        }

        Settings.GenshinLocation = location;
        NotifyOfPropertyChange(() => Settings.GenshinLocation);

        return true;
    }

    private async Task<GitVersion?> GetLatestVersion()
    {
        var client = new HttpClient();
        var request = new HttpRequestMessage(HttpMethod.Get,
            "https://api.github.com/repos/GunshipIntact/GunshipMidiPlayer/releases");

        var productInfo = new ProductInfoHeaderValue("GunshipMidiPlayer", ProgramVersion.ToString());
        request.Headers.UserAgent.Add(productInfo);

        var response = await client.SendAsync(request);
        var versions = await response.Content.ReadFromJsonAsync<List<GitVersion>>();

        return versions?
            .OrderByDescending(v => v.Version)
            .FirstOrDefault(v => (!v.Draft && !v.Prerelease) || IncludeBetaUpdates);
    }

    [UsedImplicitly]
    private void OnAutoCheckUpdatesChanged()
    {
        if (AutoCheckUpdates)
            _ = CheckForUpdate();

        Settings.Modify(s => s.AutoCheckUpdates = AutoCheckUpdates);
    }

    [UsedImplicitly]
    private void OnIncludeBetaUpdatesChanged() => _ = CheckForUpdate();

    public string? AutoKeyResult { get; set; }

    /// <summary>
    ///     Finds the key offset that suits the opened song on the selected instrument:
    ///     first the key (most notes in the instrument's scale), then the octave.
    ///     Each track is also moved to its own best octave when the song plays.
    /// </summary>
    [UsedImplicitly]
    public void AutoKey()
    {
        var file = Playlist.OpenedFile;
        if (file is null)
        {
            AutoKeyResult = "Open a song first.";
            return;
        }

        var tracks = Melanchall.DryWetMidi.Core.TrackChunkUtilities.GetTrackChunks(file.Midi)
            .Select(t => (IReadOnlyCollection<int>) t.GetNotes()
                .Where(n => n.Channel != NoteFitter.DrumChannel)
                .Select(n => (int) n.NoteNumber)
                .ToList())
            .Where(t => t.Count > 0)
            .ToList();

        if (tracks.Count == 0)
        {
            AutoKeyResult = "This song has no notes.";
            return;
        }

        var (offset, fit) = NoteFitter.FindBestOffset(
            tracks, Keyboard.GetSingleNotes(SelectedInstrument.Key),
            MinOffset, MaxOffset, KeyOffset);

        KeyOffset     = offset;
        AutoKeyResult = $"{fit:P0} of notes are in this instrument's scale";
    }

    [UsedImplicitly]
    private async void OnKeyOffsetChanged()
    {
        // Also skips the update when opening a file, which only loads its saved key.
        if (Playlist.OpenedFile is null || Playlist.OpenedFile.History.Key == KeyOffset)
            return;

        await using var db = _ioc.Get<LyreContext>();

        Playlist.OpenedFile.Key = KeyOffset;
        db.Update(Playlist.OpenedFile.History);

        await db.SaveChangesAsync();

        // Notes are fitted to the instrument for the current key when playback is set up.
        _events.Publish(this);
    }

    [UsedImplicitly]
    private void OnMergeMillisecondsChanged()
    {
        Settings.Modify(s => s.MergeMilliseconds = MergeMilliseconds);
        _events.Publish(this);
    }

    [UsedImplicitly]
    private void OnMergeNotesChanged()
    {
        Settings.Modify(s => s.MergeNotes = MergeNotes);
        _events.Publish(new MergeNotesNotification(MergeNotes));
    }

    [UsedImplicitly]
    private void OnSelectedInstrumentChanged()
    {
        var instrument = (int) SelectedInstrument.Key;
        Settings.Modify(s => s.SelectedInstrument = instrument);

        // Notes are fitted to the instrument when playback is set up.
        _events.Publish(this);
    }

    [UsedImplicitly]
    private void OnDefaultInstrumentChanged()
    {
        var instrument = (int) DefaultInstrument.Key;
        Settings.Modify(s => s.DefaultInstrument = instrument);
    }

    [UsedImplicitly]
    private void OnDefaultAutoKeyChanged() => Settings.Modify(s => s.DefaultAutoKey = DefaultAutoKey);

    [UsedImplicitly]
    private void OnDefaultKeyChanged() => Settings.Modify(s => s.DefaultKey = DefaultKey);

    [UsedImplicitly]
    private void OnDefaultTransposeChanged()
    {
        var transpose = (int) DefaultTranspose.Key;
        Settings.Modify(s => s.DefaultTranspose = transpose);
    }

    /// <summary>Puts every default for new songs back to how the app started: all off, hold notes like the MIDI.</summary>
    public void ResetSongDefaults()
    {
        DefaultInstrument = FindInstrument(0);
        DefaultAutoKey    = false;
        DefaultKey        = 0;
        DefaultTranspose  = TransposeShortNames.First();
        Speed             = 1;
        SelectedHoldMode  = HoldModeNames.First(m => m.Key == 1);
        HoldMilliseconds  = 250;
        MergeNotes        = false;
    }

    [UsedImplicitly]
    private void OnSelectedHoldModeChanged()
    {
        var mode = SelectedHoldMode.Key;
        Settings.Modify(s => s.HoldMode = mode);
    }

    [UsedImplicitly]
    private void OnHoldMillisecondsChanged()
    {
        if (HoldMilliseconds == 0) HoldMilliseconds = 1;
        Settings.Modify(s => s.HoldMilliseconds = HoldMilliseconds);
    }

    [UsedImplicitly]
    private void OnSelectedPaletteChanged()
    {
        var index = Math.Max(Palettes.IndexOf(SelectedPalette), 0);

        // Picking Custom for the first time starts from the colours that were showing.
        if (SelectedPalette.IsCustom && !_loadingLook
            && string.IsNullOrWhiteSpace(CustomAccent) && string.IsNullOrWhiteSpace(CustomBackground)
            && _shownPalette is { IsCustom: false } shown)
        {
            CustomAccent     = Palette.ToHex(shown.DarkAccent);
            CustomBackground = Palette.ToHex(shown.DarkBackground);
        }

        _shownPalette = SelectedPalette;
        SaveLook(l => l.Palette = index, s => s.Palette = index);
        NotifyOfPropertyChange(() => IsCustomPalette);
        ApplyAppearance();
    }

    private Palette? _shownPalette;

    [UsedImplicitly]
    private void OnCustomAccentChanged()
    {
        if (!string.IsNullOrWhiteSpace(CustomAccent) && Palette.TryParse(CustomAccent) is null)
            return;

        SaveLook(l => l.CustomAccent = CustomAccent, s => s.CustomAccent = CustomAccent);
        UpdateCustomPalette();
        ApplyAppearance();
    }

    [UsedImplicitly]
    private void OnCustomBackgroundChanged()
    {
        if (!string.IsNullOrWhiteSpace(CustomBackground) && Palette.TryParse(CustomBackground) is null)
            return;

        SaveLook(l => l.CustomBackground = CustomBackground, s => s.CustomBackground = CustomBackground);
        UpdateCustomPalette();
        ApplyAppearance();
    }


    // ---- Playlist looks ------------------------------------------------------------------

    private bool _loadingLook;

    /// <summary>The playlist whose look is used and edited: the one open on the playlist page, if any.</summary>
    public UserPlaylist? LookPlaylist => _main.ActiveItem == Playlist ? Playlist.SelectedPlaylist : null;

    /// <summary>The Customize panel says which playlist it's editing only on a playlist's page.</summary>
    public bool IsOnPlaylist => LookPlaylist is not null;

    public string OwnLookText => LookPlaylist is { } p
        ? $"Changes here only apply to \"{p.Name}\" and colour the whole window while it's open. Anything you leave alone follows All songs."
        : "This is the main look (All songs). Every playlist starts with it, and the other pages use it.";

    /// <summary>"Customize" plus the playlist being changed, so it's clear what the panel edits.</summary>
    public string CustomizeTitle => $"Customize {LookPlaylist?.Name ?? Playlist.LibraryName}";

    /// <summary>Whether the open playlist has changed anything, so "Use All songs' look" has something to undo.</summary>
    public bool HasOwnLook => LookPlaylist?.Look is not null;

    /// <summary>Makes the open playlist look like All songs again.</summary>
    [UsedImplicitly]
    public void ResetLook()
    {
        if (LookPlaylist is not { } playlist) return;
        playlist.Look = null;
        Playlist.SavePlaylists();
        LoadLook();
    }

    /// <summary>
    ///     Shows the open playlist's look, or the All songs look everywhere else.
    ///     Every playlist starts with the All songs look; each change made while it's open
    ///     is saved to that playlist only.
    /// </summary>
    public void LoadLook()
    {
        var look = LookPlaylist?.Look;
        _loadingLook = true;
        try
        {
            CustomAccent     = look?.CustomAccent ?? Settings.CustomAccent;
            CustomBackground = look?.CustomBackground ?? Settings.CustomBackground;
            UpdateCustomPalette();
            SelectedPalette = Palettes.ElementAtOrDefault(look?.Palette ?? Settings.Palette) ?? Palettes[0];
            AppFont         = look?.Font ?? Settings.AppFont;
        }
        finally
        {
            _loadingLook = false;
        }

        LoadPictures();
        ApplyAppearance();
        NotifyOfPropertyChange(() => HasOwnLook);
        NotifyOfPropertyChange(() => IsOnPlaylist);
        NotifyOfPropertyChange(() => OwnLookText);
        NotifyOfPropertyChange(() => CustomizeTitle);
        NotifyOfPropertyChange(() => IsCustomPalette);
    }

    /// <summary>Saves a look change to the open playlist, or to All songs when no playlist is open.</summary>
    private void SaveLook(Action<PlaylistLook> playlistChange, Action<Settings> appChange)
    {
        if (_loadingLook) return;

        if (LookPlaylist is { } playlist)
        {
            playlist.Look ??= new PlaylistLook();
            playlistChange(playlist.Look);
            Playlist.SavePlaylists();
            NotifyOfPropertyChange(() => HasOwnLook);
        }
        else
            Settings.Modify(appChange);
    }

    [UsedImplicitly]
    [PropertyChanged.SuppressPropertyChangedWarnings]
    private void OnSelectedLayoutIndexChanged()
    {
        var layout = (int) SelectedLayout.Key;
        Settings.Modify(s => s.SelectedLayout = layout);
    }

    [UsedImplicitly]
    private void OnSpeedChanged()
    {
        // NumberBox gives NaN when the box is cleared.
        if (double.IsNaN(Speed) || Speed <= 0)
        {
            Speed = 1;
            return;
        }

        Speed = Math.Clamp(Math.Round(Speed, 2), 0.05, 4);
        Settings.Modify(s => s.SpeedValue = Speed);
        _events.Publish(this);
    }

    [UsedImplicitly]
    private async void OnTransposeChanged()
    {
        if (Playlist.OpenedFile is null)
            return;

        await using var db = _ioc.Get<LyreContext>();

        Playlist.OpenedFile.Transpose = Transpose?.Key;
        db.Update(Playlist.OpenedFile.History);

        await db.SaveChangesAsync();
    }
}
/// <summary>
///     Groups instruments that share the same in-game UI. Uses the enum names so instruments
///     added later still land in the right group.
/// </summary>
public class InstrumentGroupConverter : IValueConverter
{
    // Groups by how the keys work: three octaves, two octaves, chord keyboards, then the Vintage Lyre.
    public static int Rank(Keyboard.Instrument instrument) => instrument.ToString() switch
    {
        "WindsongLyre" or "LeapingSpiritPiano" or "HarmonicKeys" or "FloralZither" => 0,
        "NightwindHorn" or "Vodyanitsa" => 1,
        "LingeringEuphonia" or "Ukulele" => 2,
        _ => 3
    };

    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => value is Keyboard.Instrument instrument
            ? Rank(instrument) switch
            {
                0 => "Three rows of 7",
                1 => "Two rows of 7",
                2 => "Chord keyboards",
                _ => "Flat-key lyre"
            }
            : "Other";

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
