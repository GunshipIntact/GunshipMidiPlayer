using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GunshipMidiPlayer.WPF.Core;

/// <summary>Settings a single song has of its own.</summary>
public class SongInfo
{
    /// <summary>Playback speed, or null for the default speed.</summary>
    public double? Speed { get; set; }

    /// <summary>The instrument the song is played on (a <see cref="Keyboard.Instrument" /> value).</summary>
    public int? Instrument { get; set; }

    /// <summary>0 = tap, 1 = like the MIDI, 2 = fixed time.</summary>
    public int? HoldMode { get; set; }

    public uint? HoldMilliseconds { get; set; }

    public bool? MergeNotes { get; set; }

    /// <summary>
    ///     The key, transpose and speed the song had on each instrument it was played on, by
    ///     <see cref="Keyboard.Instrument" /> value. Switching instruments brings these back.
    /// </summary>
    public Dictionary<int, InstrumentSettings>? PerInstrument { get; set; }
}

/// <summary>A song's settings for one instrument.</summary>
public class InstrumentSettings
{
    public int Key { get; set; }

    /// <summary>A <see cref="GunshipMidiPlayer.Data.Entities.Transpose" /> value, or null.</summary>
    public int? Transpose { get; set; }

    public double? Speed { get; set; }
}

/// <summary>Each song's own speed, instrument and hold settings, saved to song-settings.json by file path.</summary>
public static class SongSettings
{
    private static Dictionary<string, SongInfo>? _songs;

    private static string FilePath => Path.Combine(PlaylistStore.DataFolder, "song-settings.json");

    private static Dictionary<string, SongInfo> Songs
    {
        get
        {
            if (_songs is not null) return _songs;
            try
            {
                if (File.Exists(FilePath))
                    _songs = JsonSerializer.Deserialize<Dictionary<string, SongInfo>>(File.ReadAllText(FilePath));
            }
            catch (Exception)
            {
                // Broken file: start fresh.
            }

            return _songs ??= new(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static SongInfo Get(string path) => Songs.TryGetValue(path, out var info) ? info : new();

    public static void Set(string path, SongInfo info)
    {
        Songs[path] = info;

        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Songs));
        }
        catch (Exception)
        {
            // Not being able to save shouldn't stop playback.
        }
    }

    public static void Remove(string path) => Songs.Remove(path);

    /// <summary>A song's file was moved: its settings follow it, unless the new place already has its own.</summary>
    public static void Rename(string oldPath, string newPath)
    {
        if (!Songs.TryGetValue(oldPath, out var info)) return;
        Songs.Remove(oldPath);
        Set(newPath, Songs.TryGetValue(newPath, out var existing) ? existing : info);
    }
}
