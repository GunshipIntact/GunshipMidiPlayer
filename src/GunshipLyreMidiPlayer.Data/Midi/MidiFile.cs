using System;
using System.Collections.Generic;
using GunshipLyreMidiPlayer.Data.Entities;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using Melanchall.DryWetMidi.Tools;
using Stylet;
using static System.IO.Path;

namespace GunshipLyreMidiPlayer.Data.Midi;

public class MidiFile : Screen
{
    private readonly ReadingSettings? _settings;
    private int _position;
    private double? _speed;
    private int? _instrument;
    private string _playlistNames = string.Empty;
    private int? _holdMode;
    private uint? _holdMilliseconds;
    private bool? _mergeNotes;

    public MidiFile(History history, ReadingSettings? settings = null)
    {
        _settings = settings;

        History = history;
        InitializeMidi();
    }

    public History History { get; }

    /// <summary>This song's own playback speed. Null means it uses the default speed from Settings.</summary>
    public double? Speed
    {
        get => _speed;
        set => SetAndNotify(ref _speed, value is > 0 ? Math.Round(Math.Clamp(value.Value, 0.05, 4), 2) : null);
    }

    /// <summary>The instrument this song is played on. Null means the one picked in Settings.</summary>
    public int? Instrument
    {
        get => _instrument;
        set => SetAndNotify(ref _instrument, value);
    }

    /// <summary>The song's key (offset in semitones from C3), saved in the history database.</summary>
    public int Key
    {
        get => History.Key;
        set
        {
            if (History.Key == value) return;
            History.Key = value;
            NotifyOfPropertyChange();
        }
    }

    /// <summary>What to do with notes the instrument can't play: skip them, or shift them up or down.</summary>
    public Transpose? Transpose
    {
        get => History.Transpose;
        set
        {
            if (History.Transpose == value) return;
            History.Transpose = value;
            NotifyOfPropertyChange();
        }
    }

    /// <summary>How this song holds keys: 0 = tap, 1 = like the MIDI, 2 = fixed time. Null means the default.</summary>
    public int? HoldMode
    {
        get => _holdMode;
        set => SetAndNotify(ref _holdMode, value is >= 0 and <= 2 ? value : null);
    }

    /// <summary>How long keys are held when <see cref="HoldMode" /> is 2.</summary>
    public uint? HoldMilliseconds
    {
        get => _holdMilliseconds;
        set => SetAndNotify(ref _holdMilliseconds, value is > 0 ? value : null);
    }

    /// <summary>Whether notes close together are merged into one. Null means the default.</summary>
    public bool? MergeNotes
    {
        get => _mergeNotes;
        set => SetAndNotify(ref _mergeNotes, value);
    }

    /// <summary>Names of the user's playlists this song is in, e.g. "Calm, Anime".</summary>
    public string PlaylistNames
    {
        get => _playlistNames;
        set => SetAndNotify(ref _playlistNames, value);
    }

    public int Position
    {
        get => _position + 1;
        set => SetAndNotify(ref _position, value);
    }

    public Melanchall.DryWetMidi.Core.MidiFile Midi { get; private set; } = null!;

    public string Path => History.Path;

    public string Title => GetFileNameWithoutExtension(Path);

    /// <summary>The song's length, worked out once when the file is read.</summary>
    public TimeSpan Duration { get; private set; }

    public IEnumerable<Melanchall.DryWetMidi.Core.MidiFile> Split(uint bars, uint beats, uint ticks) =>
        Midi.SplitByGrid(new SteppedGrid(new BarBeatTicksTimeSpan(bars, beats, ticks)));

    public void InitializeMidi()
    {
        Midi     = Melanchall.DryWetMidi.Core.MidiFile.Read(Path, _settings);
        Duration = Midi.GetDuration<MetricTimeSpan>();
    }
}