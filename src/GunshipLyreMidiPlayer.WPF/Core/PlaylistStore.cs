using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Text.Json;
using Stylet;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>A playlist the user made, for example a genre. Holds the paths of its MIDI files.</summary>
public class UserPlaylist : PropertyChangedBase
{
    public string Name { get; set; } = "New playlist";

    public List<string> Paths { get; set; } = new();

    public int Count => Paths.Count;

    public new void Refresh() => NotifyOfPropertyChange(nameof(Count));

    /// <summary>This playlist's own colours, font and background. Null = it looks like All songs.</summary>
    public PlaylistLook? Look { get; set; }
}

/// <summary>
///     A playlist's own look, set in the Customize panel while the playlist is open.
///     Anything left empty (null) follows the All songs look.
/// </summary>
public class PlaylistLook
{
    public int? Palette { get; set; }

    public string? CustomAccent { get; set; }

    public string? CustomBackground { get; set; }

    public string? Font { get; set; }

    /// <summary>Old single window picture (before build 15). Read once as the middle picture.</summary>
    public string? BackgroundImage { get; set; }

    public int? BackgroundDim { get; set; }

    /// <summary>Picture 2: behind the page (the song list). Empty = none.</summary>
    public string? MiddleImage { get; set; }

    /// <summary>Picture 3: behind the Playlists column. Empty = none.</summary>
    public string? SideImage { get; set; }

    /// <summary>How much each picture is dimmed, 0-90 %. Picture 1 (the banner) is set per page.</summary>
    public int? TopDim { get; set; }

    public int? MiddleDim { get; set; }

    public int? SideDim { get; set; }
}

/// <summary>Saves playlists to playlists.json next to the app's other settings.</summary>
public static class PlaylistStore
{
    /// <summary>The folder that holds the song library, playlists and looks.</summary>
    public static string DataFolder => AppData.Folder;

    private static string FilePath => Path.Combine(DataFolder, "playlists.json");

    private static string LibraryOrderPath => Path.Combine(DataFolder, "library-order.json");

    private static string LibraryLookPath => Path.Combine(DataFolder, "library-look.json");

    private static string LibraryNamePath => Path.Combine(DataFolder, "library-name.txt");

    /// <summary>The name shown for the main playlist (All songs). The user can rename it.</summary>
    public static string LoadLibraryName()
    {
        try
        {
            if (File.Exists(LibraryNamePath))
            {
                var name = File.ReadAllText(LibraryNamePath).Trim();
                if (name.Length > 0) return name;
            }
        }
        catch (Exception)
        {
            // Unreadable: use the default name.
        }

        return "All songs";
    }

    public static void SaveLibraryName(string name)
    {
        try
        {
            File.WriteAllText(LibraryNamePath, name);
        }
        catch (Exception)
        {
            // Not being able to save shouldn't crash the app.
        }
    }

    /// <summary>The All songs look's pictures and dimming (its colours and font stay in Settings).</summary>
    public static PlaylistLook LoadLibraryLook()
    {
        try
        {
            if (File.Exists(LibraryLookPath))
                return JsonSerializer.Deserialize<PlaylistLook>(File.ReadAllText(LibraryLookPath)) ?? new();
        }
        catch (Exception)
        {
            // Broken file: start without pictures.
        }

        return new();
    }

    public static void SaveLibraryLook(PlaylistLook look)
    {
        try
        {
            File.WriteAllText(LibraryLookPath, JsonSerializer.Serialize(look));
        }
        catch (Exception)
        {
            // Not being able to save shouldn't crash the app.
        }
    }

    /// <summary>The order the user dragged the songs into on the All songs page.</summary>
    public static List<string> LoadLibraryOrder()
    {
        try
        {
            if (File.Exists(LibraryOrderPath))
                return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(LibraryOrderPath)) ?? new();
        }
        catch (Exception)
        {
            // Broken file: use the order songs were added in.
        }

        return new();
    }

    public static void SaveLibraryOrder(IEnumerable<string> paths)
    {
        try
        {
            File.WriteAllText(LibraryOrderPath, JsonSerializer.Serialize(paths));
        }
        catch (Exception)
        {
            // Not being able to save shouldn't crash playback.
        }
    }

    public static List<UserPlaylist> Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var saved = JsonSerializer.Deserialize<List<SavedPlaylist>>(File.ReadAllText(FilePath)) ?? new();
                return saved.Select(p => new UserPlaylist
                {
                    Name  = p.Name ?? "New playlist",
                    Paths = p.Paths ?? new(),
                    Look  = p.Look
                }).ToList();
            }
        }
        catch (Exception)
        {
            // A broken file shouldn't stop the app from starting.
        }

        return new();
    }

    public static void Save(IEnumerable<UserPlaylist> playlists)
    {
        try
        {
            // Saved as plain records: UserPlaylist itself can't be turned into JSON, because its
            // base class (Stylet's PropertyChangedBase) has a dispatcher property that JSON can't hold.
            var saved = playlists.Select(p => new SavedPlaylist(p.Name, p.Paths, p.Look)).ToList();
            var json  = JsonSerializer.Serialize(saved, new JsonSerializerOptions { WriteIndented = true });

            // Write to a temporary file first, so a crash mid-write can't wipe the playlists.
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, FilePath, true);
        }
        catch (Exception)
        {
            // Not being able to save shouldn't crash playback.
        }
    }

    /// <summary>How one playlist is stored in playlists.json.</summary>
    private record SavedPlaylist(string? Name, List<string>? Paths, PlaylistLook? Look);
}
