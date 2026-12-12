using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Data;
using GunshipLyreMidiPlayer.Data.Entities;
using GunshipLyreMidiPlayer.WPF.Core;
using JetBrains.Annotations;
using Stylet;

namespace GunshipLyreMidiPlayer.WPF.ViewModels;

/// <summary>
///     The settings asked for when songs are added, and when "Song settings" is opened for
///     songs already in the list. With several songs selected, a setting that differs between
///     them is "Mixed": it shows nothing picked and is left alone unless the user picks something.
/// </summary>
public class SongSettingsDialogViewModel : Screen
{
    private readonly HashSet<string> _mixed;

    public SongSettingsDialogViewModel(NewSongOptions start, string message, ISet<string>? mixed = null)
    {
        Message = message;
        _mixed  = new(mixed ?? new HashSet<string>());

        SelectedInstrument = _mixed.Contains(SongField.Instrument) ? null : SettingsPageViewModel.FindInstrument((int) start.Instrument);
        AutoKey            = start.AutoKey;
        KeyOffset          = _mixed.Contains(SongField.Key) ? null : KeyOffsets.ContainsKey(start.Key) ? start.Key : 0;
        SelectedTranspose  = _mixed.Contains(SongField.Transpose) ? null : TransposeNames.First(t => t.Key == start.Transpose);
        Speed              = _mixed.Contains(SongField.Speed) ? double.NaN : start.Speed;
        SelectedHoldMode   = _mixed.Contains(SongField.Hold) ? null
            : HoldModeNames.FirstOrDefault(m => m.Key == start.HoldMode, HoldModeNames.ElementAt(1));
        HoldMilliseconds   = start.HoldMilliseconds;
        MergeNotes         = _mixed.Contains(SongField.MergeNotes) ? null : start.MergeNotes;

        _loaded = true;
    }

    private readonly bool _loaded;

    public string Message { get; }

    /// <summary>The instruments in the same order as Settings (grouped by layout).</summary>
    public List<KeyValuePair<Keyboard.Instrument, string>> InstrumentList { get; } =
        SettingsPageViewModel.CreateInstrumentList().Cast<KeyValuePair<Keyboard.Instrument, string>>().ToList();

    public KeyValuePair<Keyboard.Instrument, string>? SelectedInstrument { get; set; }

    public bool AutoKey { get; set; }

    public bool IsKeyFixed => !AutoKey;

    public int? KeyOffset { get; set; }

    public static Dictionary<int, string> KeyOffsets => SettingsPageViewModel.KeyOffsets;

    public static Dictionary<Transpose, string> TransposeNames => SettingsPageViewModel.TransposeShortNames;

    public KeyValuePair<Transpose, string>? SelectedTranspose { get; set; }

    public string TransposeHelp => SelectedTranspose?.Key switch
    {
        null           => "Mixed: each song keeps its own setting.",
        Transpose.Up   => "Notes the instrument can't play are moved one semitone up.",
        Transpose.Down => "Notes the instrument can't play are moved one semitone down.",
        _              => "Notes the instrument can't play are skipped."
    };

    public static List<double> SpeedPresets => SettingsPageViewModel.SpeedPresets;

    /// <summary>NaN while the speed is "Mixed".</summary>
    public double Speed { get; set; } = 1;

    public object? SelectedSpeedPreset
    {
        get => SpeedPresets.Contains(Speed) ? Speed : null;
        set
        {
            if (value is double speed) Speed = speed;
        }
    }

    public static Dictionary<int, string> HoldModeNames => SettingsPageViewModel.HoldModeNames;

    public KeyValuePair<int, string>? SelectedHoldMode { get; set; }

    public bool IsFixedHold => SelectedHoldMode?.Key == 2;

    public uint HoldMilliseconds { get; set; } = 250;

    /// <summary>Null while "Mixed".</summary>
    public bool? MergeNotes { get; set; }

    // "Mixed" labels, shown next to a setting while it's left alone.
    public bool IsInstrumentMixed => _mixed.Contains(SongField.Instrument);
    public bool IsKeyMixed => _mixed.Contains(SongField.Key);
    public bool IsTransposeMixed => _mixed.Contains(SongField.Transpose);
    public bool IsSpeedMixed => _mixed.Contains(SongField.Speed);
    public bool IsHoldMixed => _mixed.Contains(SongField.Hold);
    public bool IsMergeMixed => _mixed.Contains(SongField.MergeNotes);

    /// <summary>The "Mixed" settings the user didn't touch. These stay as each song has them.</summary>
    public IReadOnlySet<string> UnchangedFields => _mixed;

    public NewSongOptions Result => new()
    {
        Instrument       = SelectedInstrument?.Key ?? default,
        AutoKey          = AutoKey,
        Key              = KeyOffset ?? 0,
        Transpose        = SelectedTranspose?.Key ?? Transpose.Ignore,
        Speed            = double.IsNaN(Speed) ? 1 : Speed,
        HoldMode         = SelectedHoldMode?.Key ?? 1,
        HoldMilliseconds = Math.Max(1, HoldMilliseconds),
        MergeNotes       = MergeNotes ?? false
    };

    private void Picked(string field, string flag)
    {
        if (!_loaded || !_mixed.Remove(field)) return;
        NotifyOfPropertyChange(flag);
    }

    [UsedImplicitly]
    private void OnSelectedInstrumentChanged()
    {
        if (SelectedInstrument is not null) Picked(SongField.Instrument, nameof(IsInstrumentMixed));
    }

    [UsedImplicitly]
    private void OnKeyOffsetChanged()
    {
        if (KeyOffset is not null) Picked(SongField.Key, nameof(IsKeyMixed));
    }

    [UsedImplicitly]
    private void OnSelectedTransposeChanged()
    {
        if (SelectedTranspose is not null) Picked(SongField.Transpose, nameof(IsTransposeMixed));
    }

    [UsedImplicitly]
    private void OnSelectedHoldModeChanged()
    {
        if (SelectedHoldMode is not null) Picked(SongField.Hold, nameof(IsHoldMixed));
    }

    [UsedImplicitly]
    private void OnHoldMillisecondsChanged()
    {
        if (SelectedHoldMode is not null) Picked(SongField.Hold, nameof(IsHoldMixed));
    }

    [UsedImplicitly]
    private void OnMergeNotesChanged()
    {
        if (MergeNotes is not null) Picked(SongField.MergeNotes, nameof(IsMergeMixed));
    }

    [UsedImplicitly]
    private void OnSpeedChanged()
    {
        if (double.IsNaN(Speed))
        {
            // Clearing the box while it's "Mixed" keeps it mixed; otherwise go back to 1x.
            if (!IsSpeedMixed) Speed = 1;
            return;
        }

        if (Speed <= 0)
        {
            Speed = 1;
            return;
        }

        var clamped = Math.Round(Math.Clamp(Speed, 0.05, 4), 2);
        if (Math.Abs(clamped - Speed) > double.Epsilon)
        {
            Speed = clamped;
            return;
        }

        Picked(SongField.Speed, nameof(IsSpeedMixed));
        NotifyOfPropertyChange(() => SelectedSpeedPreset);
    }
}
