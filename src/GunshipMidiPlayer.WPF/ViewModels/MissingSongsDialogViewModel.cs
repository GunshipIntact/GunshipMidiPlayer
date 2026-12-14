using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using GunshipMidiPlayer.WPF.Core;
using JetBrains.Annotations;
using Microsoft.Win32;
using Stylet;

namespace GunshipMidiPlayer.WPF.ViewModels;

/// <summary>One song in the "can't find" window.</summary>
public class MissingSongRow : PropertyChangedBase
{
    public MissingSongRow(string oldPath, bool isNew)
    {
        OldPath = oldPath;
        IsNew   = isNew;
    }

    /// <summary>Where the song used to be.</summary>
    public string OldPath { get; }

    /// <summary>Missing for the first time (not one the user said "Don't show again" for).</summary>
    public bool IsNew { get; }

    public string Name => Path.GetFileNameWithoutExtension(OldPath);

    /// <summary>Where the song is now, once found. Null while it's still missing.</summary>
    public string? NewPath { get; set; }

    /// <summary>The new folder, shown under the song once it's found.</summary>
    public string NewFolderShown { get; set; } = string.Empty;

    public bool IsFound => NewPath is not null;

    public bool IsMissing => NewPath is null;

    public string MissingText => IsNew ? "Can't be found" : "Still missing (you picked Don't show again)";
}

/// <summary>Missing songs that were all in the same folder.</summary>
public class MissingSongFolder
{
    public MissingSongFolder(string folderShown, List<MissingSongRow> songs)
    {
        FolderShown = folderShown;
        Songs       = songs;
    }

    public string FolderShown { get; }

    public string Header => $"Missing from {FolderShown}";

    public List<MissingSongRow> Songs { get; }
}

/// <summary>
///     The window shown when songs aren't in their folder anymore. Songs are grouped by the folder
///     they were in. Browse... finds a song; the other missing songs are then looked for in the
///     same new place, so moving a whole folder only needs one song to be picked.
/// </summary>
public class MissingSongsDialogViewModel : Screen
{
    private readonly bool _hideLocations;

    public MissingSongsDialogViewModel(IEnumerable<string> missing, ISet<string> quiet, bool hideLocations)
    {
        _hideLocations = hideLocations;

        Rows = missing
            .Select(path => new MissingSongRow(path, !quiet.Contains(path)))
            .ToList();

        // Folders with newly missing songs first; new songs first inside each folder.
        Folders = Rows
            .GroupBy(r => MissingSongs.FolderOf(r.OldPath), StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Any(r => r.IsNew))
            .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(g => new MissingSongFolder(Show(g.Key), g
                .OrderByDescending(r => r.IsNew)
                .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList()))
            .ToList();
    }

    public List<MissingSongRow> Rows { get; }

    public List<MissingSongFolder> Folders { get; }

    public int FoundCount => Rows.Count(r => r.IsFound);

    public bool AllFound => Rows.All(r => r.IsFound);

    public bool AnyFound => Rows.Any(r => r.IsFound);

    public string Message => Rows.Count == 1
        ? "This song isn't in its folder anymore. It may have been moved, renamed or deleted."
        : $"These {Rows.Count} songs aren't in their folders anymore. They may have been moved, renamed or deleted.";

    public string Help => Rows.Count == 1
        ? "Browse to the song's new place, or Ignore to start without it. Don't show again stops this "
          + "reminder until another song goes missing."
        : "Browse to one moved song and the others from the same folder are found with it. Ignore "
          + "starts without them. Don't show again stops this reminder until another song goes missing.";

    /// <summary>A short line about the last Browse, e.g. "Found 4 more songs in the same new folder."</summary>
    public string Note { get; private set; } = string.Empty;

    public bool HasNote => Note.Length > 0;

    public string Progress => AllFound
        ? Rows.Count == 1 ? "Found it. Press Done." : "All songs found. Press Done."
        : AnyFound
            ? $"{FoundCount} of {Rows.Count} found"
            : string.Empty;

    public bool HasProgress => Progress.Length > 0;

    public bool IsSearching { get; private set; }

    public bool CanSearchFolder => !IsSearching;

    /// <summary>Every song that was found: old path → new path.</summary>
    public IReadOnlyDictionary<string, string> Found => Rows
        .Where(r => r.NewPath is not null)
        .ToDictionary(r => r.OldPath, r => r.NewPath!, StringComparer.OrdinalIgnoreCase);

    /// <summary>Songs still missing when the window closes.</summary>
    public IEnumerable<string> StillMissing => Rows.Where(r => r.IsMissing).Select(r => r.OldPath);

    /// <summary>The Browse... button: pick one or more of the moved songs.</summary>
    public void Browse()
    {
        var missing = Rows.Where(r => r.IsMissing).ToList();
        if (missing.Count == 0) return;

        var dialog = new OpenFileDialog
        {
            Title            = missing.Count == 1 ? $"Find \"{missing[0].Name}\"" : "Find the moved songs",
            Filter           = "MIDI files (*.mid, *.midi)|*.mid;*.midi",
            Multiselect      = true,
            InitialDirectory = NearestFolder(missing[0].OldPath)
        };
        if (missing.Count == 1) dialog.FileName = Path.GetFileName(missing[0].OldPath);

        if (dialog.ShowDialog() != true) return;

        var before  = FoundCount;
        var picked  = dialog.FileNames.ToList();
        var unknown = new List<string>();
        foreach (var file in picked)
        {
            // Picked songs are matched by file name.
            var row = Rows.FirstOrDefault(r => r.IsMissing
                && Path.GetFileName(r.OldPath).Equals(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase));

            // One song missing and one file picked: it was renamed.
            if (row is null && picked.Count == 1 && missing.Count == 1) row = missing[0];

            if (row is null) unknown.Add(file);
            else SetFound(row, file);
        }

        Report(before, picked.Count - unknown.Count, unknown);
    }

    /// <summary>The Browse button on a song's row: that song was renamed or moved somewhere else.</summary>
    [UsedImplicitly]
    public void BrowseOne(MissingSongRow row)
    {
        var dialog = new OpenFileDialog
        {
            Title            = $"Find \"{row.Name}\"",
            Filter           = "MIDI files (*.mid, *.midi)|*.mid;*.midi",
            InitialDirectory = NearestFolder(row.OldPath),
            FileName         = Path.GetFileName(row.OldPath)
        };

        if (dialog.ShowDialog() != true) return;

        var before = FoundCount;
        SetFound(row, dialog.FileName);
        Report(before, 1, new());
    }

    /// <summary>Search a folder: every missing song is looked for in it and its subfolders by name.</summary>
    [UsedImplicitly]
    public async Task SearchFolder()
    {
        var missing = Rows.Where(r => r.IsMissing).ToList();
        if (missing.Count == 0) return;

        var dialog = new OpenFolderDialog
        {
            Title            = "Pick the folder the songs are in now",
            InitialDirectory = NearestFolder(missing[0].OldPath)
        };
        if (dialog.ShowDialog() != true) return;

        IsSearching = true;
        Note        = "Searching...";
        var before = FoundCount;
        try
        {
            var folder = dialog.FolderName;
            var files = await Task.Run(() => Directory
                .EnumerateFiles(folder, "*.mid*", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible    = true
                })
                .Where(PlaylistViewModel.IsMidiFile)
                .GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase));

            foreach (var row in missing.Where(r => r.IsMissing))
            {
                if (!files.TryGetValue(Path.GetFileName(row.OldPath), out var matches)) continue;

                // Several songs with the same name: take the one whose folder names match the old ones best.
                var best = matches.OrderByDescending(m => SameFolderNames(m, row.OldPath)).First();
                row.NewPath        = best;
                row.NewFolderShown = Show(MissingSongs.FolderOf(best));
                row.Refresh();
            }

            var found = FoundCount - before;
            Note = found switch
            {
                0 => $"None of the missing songs are in {Show(folder)}.",
                1 => "Found 1 song in that folder.",
                _ => $"Found {found} songs in that folder."
            };
        }
        catch (Exception e)
        {
            Note = "Couldn't search that folder: " + Privacy.Mask(e.Message);
        }
        finally
        {
            IsSearching = false;
            Changed();
        }
    }

    private void SetFound(MissingSongRow row, string newPath)
    {
        var oldPath = row.OldPath;
        row.NewPath        = newPath;
        row.NewFolderShown = Show(MissingSongs.FolderOf(newPath));
        row.Refresh();

        // The other missing songs probably moved the same way.
        foreach (var other in Rows.Where(r => r.IsMissing))
        {
            if (MissingSongs.Guess(other.OldPath, oldPath, newPath) is not { } guess) continue;
            if (Rows.Any(r => string.Equals(r.NewPath, guess, StringComparison.OrdinalIgnoreCase))) continue;

            other.NewPath        = guess;
            other.NewFolderShown = Show(MissingSongs.FolderOf(guess));
            other.Refresh();
        }
    }

    private void Report(int before, int picked, List<string> unknown)
    {
        var extra = FoundCount - before - picked;
        var notes = new List<string>();
        if (extra > 0)
            notes.Add(extra == 1 ? "Found 1 more song in the same new place." : $"Found {extra} more songs in the same new place.");
        if (unknown.Count > 0)
            notes.Add(unknown.Count == 1
                ? $"\"{Path.GetFileNameWithoutExtension(unknown[0])}\" doesn't match a missing song's name. If a song was renamed, use the Browse button on its row."
                : $"{unknown.Count} picked files don't match a missing song's name. If a song was renamed, use the Browse button on its row.");

        Note = string.Join(" ", notes);
        Changed();
    }

    private void Changed()
    {
        NotifyOfPropertyChange(nameof(Note));
        NotifyOfPropertyChange(nameof(HasNote));
        NotifyOfPropertyChange(nameof(Progress));
        NotifyOfPropertyChange(nameof(HasProgress));
        NotifyOfPropertyChange(nameof(FoundCount));
        NotifyOfPropertyChange(nameof(AnyFound));
        NotifyOfPropertyChange(nameof(AllFound));
    }

    /// <summary>A folder as it's shown: with "Hide file locations" on, the user's own folder is written %USERPROFILE%.</summary>
    private string Show(string folder) => _hideLocations ? Privacy.Mask(folder) : folder;

    /// <summary>How many folder names, from the song upwards, two paths have in common.</summary>
    private static int SameFolderNames(string a, string b)
    {
        var x = MissingSongs.FolderOf(a).Split(Path.DirectorySeparatorChar).Reverse();
        var y = MissingSongs.FolderOf(b).Split(Path.DirectorySeparatorChar).Reverse();
        return x.Zip(y).TakeWhile(p => p.First.Equals(p.Second, StringComparison.OrdinalIgnoreCase)).Count();
    }

    /// <summary>The song's old folder, or the closest folder above it that still exists.</summary>
    private static string NearestFolder(string path)
    {
        var folder = MissingSongs.FolderOf(path);
        while (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
            folder = Path.GetDirectoryName(folder);
        return folder ?? string.Empty;
    }
}
