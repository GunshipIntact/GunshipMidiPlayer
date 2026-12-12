using GunshipLyreMidiPlayer.Data.Entities;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>Everything a song is set up with when it's added (or edited with "Song settings").</summary>
public record NewSongOptions
{
    public Keyboard.Instrument Instrument { get; init; }

    /// <summary>Find the best key for each song. When false, <see cref="Key" /> is used.</summary>
    public bool AutoKey { get; init; }

    /// <summary>Key offset in semitones from C3.</summary>
    public int Key { get; init; }

    public Transpose Transpose { get; init; } = Transpose.Ignore;

    public double Speed { get; init; } = 1;

    /// <summary>0 = tap every note, 1 = like the MIDI, 2 = fixed time.</summary>
    public int HoldMode { get; init; } = 1;

    public uint HoldMilliseconds { get; init; } = 250;

    public bool MergeNotes { get; init; }
}

/// <summary>Names of the settings in the song settings dialog, used to mark which ones are "Mixed".</summary>
public static class SongField
{
    public const string Instrument = "Instrument";
    public const string Key = "Key";
    public const string Transpose = "Transpose";
    public const string Speed = "Speed";
    public const string Hold = "Hold";
    public const string MergeNotes = "MergeNotes";
}
