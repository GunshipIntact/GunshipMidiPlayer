using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GunshipMidiPlayer.WPF.Core;

/// <summary>
///     Songs whose MIDI file isn't where it used to be (moved, renamed or deleted).
///     Remembers the ones the user said "Don't show again" for, in quiet-missing-songs.json,
///     and works out where moved songs went.
/// </summary>
public static class MissingSongs
{
    private static string QuietPath => Path.Combine(PlaylistStore.DataFolder, "quiet-missing-songs.json");

    /// <summary>Missing songs the user asked not to be reminded about.</summary>
    public static HashSet<string> LoadQuiet()
    {
        try
        {
            if (File.Exists(QuietPath))
            {
                var paths = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(QuietPath));
                if (paths is not null) return new(paths, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception)
        {
            // Broken file: remind about everything again.
        }

        return new(StringComparer.OrdinalIgnoreCase);
    }

    public static void SaveQuiet(IEnumerable<string> paths)
    {
        try
        {
            var list = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (list.Count == 0)
            {
                if (File.Exists(QuietPath)) File.Delete(QuietPath);
                return;
            }

            File.WriteAllText(QuietPath, JsonSerializer.Serialize(list));
        }
        catch (Exception)
        {
            // Not being able to save only means the notice comes back next time.
        }
    }

    /// <summary>
    ///     Whether the notice should be shown: only when a song is missing that the user hasn't
    ///     already said "Don't show again" for.
    /// </summary>
    public static bool ShouldAsk(IEnumerable<string> missing, ISet<string> quiet)
        => missing.Any(path => !quiet.Contains(path));

    /// <summary>The folder a song was in, e.g. C:\Users\name\Music\MIDI.</summary>
    public static string FolderOf(string path) => Path.GetDirectoryName(path) ?? string.Empty;

    /// <summary>
    ///     After one song was found at <paramref name="newPath" />, guesses where another missing
    ///     song went. Handles a moved or renamed folder, including songs in its subfolders:
    ///     C:\Music\MIDI\Anime\a.mid → D:\MIDI\Anime\a.mid also finds
    ///     C:\Music\MIDI\Calm\b.mid at D:\MIDI\Calm\b.mid. Returns null if it isn't there.
    /// </summary>
    public static string? Guess(string missingPath, string oldPath, string newPath)
    {
        var oldFolder = FolderOf(oldPath);
        var newFolder = FolderOf(newPath);

        // Walk up both folders together while their names match, e.g. "Anime" then "MIDI".
        // Each step gives a pair (old folder, new folder) that the song may have moved with.
        var pairs = new List<(string Old, string New)> { (oldFolder, newFolder) };
        var (o, n) = (oldFolder, newFolder);
        while (Path.GetDirectoryName(o) is { } oldParent && Path.GetDirectoryName(n) is { } newParent
               && Path.GetFileName(o).Equals(Path.GetFileName(n), StringComparison.OrdinalIgnoreCase))
        {
            (o, n) = (oldParent, newParent);
            pairs.Add((o, n));
        }

        foreach (var (from, to) in pairs)
        {
            if (!IsInside(missingPath, from)) continue;

            var candidate = Path.Combine(to, Path.GetRelativePath(from, missingPath));
            if (File.Exists(candidate)) return candidate;
        }

        // Otherwise: a song with the same name in the folder the found song is in now.
        var sameName = Path.Combine(newFolder, Path.GetFileName(missingPath));
        return File.Exists(sameName) ? sameName : null;
    }

    private static bool IsInside(string path, string folder)
    {
        if (folder.Length == 0) return false;
        var prefix = folder.EndsWith(Path.DirectorySeparatorChar) ? folder : folder + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }
}
