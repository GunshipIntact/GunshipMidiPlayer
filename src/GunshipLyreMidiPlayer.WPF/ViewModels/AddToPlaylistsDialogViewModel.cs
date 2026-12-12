using System.Collections.Generic;
using System.Linq;
using GunshipLyreMidiPlayer.WPF.Core;
using Stylet;

namespace GunshipLyreMidiPlayer.WPF.ViewModels;

/// <summary>One playlist in the "Add to playlists" window. Picked ones are highlighted.</summary>
public class PlaylistChoice : PropertyChangedBase
{
    public PlaylistChoice(UserPlaylist playlist, bool alreadyIn)
    {
        Playlist  = playlist;
        AlreadyIn = alreadyIn;
    }

    public UserPlaylist Playlist { get; }

    public string Name => Playlist.Name;

    public bool IsPicked { get; set; }

    /// <summary>Every selected song is already in this playlist.</summary>
    public bool AlreadyIn { get; }

    public string Detail => AlreadyIn ? "Already in this playlist" : $"{Playlist.Count} songs";
}

/// <summary>
///     The window shown by "Add to playlist": every playlist, highlighted when picked, plus a
///     + button to make a new one. OK adds the selected songs to every picked playlist.
/// </summary>
public class AddToPlaylistsDialogViewModel : Screen
{
    public AddToPlaylistsDialogViewModel(IEnumerable<UserPlaylist> playlists, ICollection<string> songs)
    {
        SongCount = songs.Count;
        Choices = new(playlists.Select(p => new PlaylistChoice(p, songs.All(p.Paths.Contains))));
    }

    public int SongCount { get; }

    public string Message => SongCount == 1
        ? "Pick the playlists to add this song to."
        : $"Pick the playlists to add these {SongCount} songs to.";

    public BindableCollection<PlaylistChoice> Choices { get; }

    public bool HasNoPlaylists => Choices.Count == 0;

    public string NewName { get; set; } = string.Empty;

    public bool CanAddNew => !string.IsNullOrWhiteSpace(NewName);

    /// <summary>Playlists made with the + button. They're only saved if OK is pressed.</summary>
    public List<UserPlaylist> Created { get; } = new();

    public IEnumerable<UserPlaylist> Picked => Choices.Where(c => c.IsPicked).Select(c => c.Playlist);

    /// <summary>The + button: makes a new playlist, already picked.</summary>
    public void AddNew()
    {
        var name = NewName.Trim();
        if (name.Length == 0) return;

        var existing = Choices.FirstOrDefault(c => c.Name.Equals(name, System.StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.IsPicked = true;
        }
        else
        {
            var playlist = new UserPlaylist { Name = name };
            Created.Add(playlist);
            Choices.Add(new(playlist, false) { IsPicked = true });
            NotifyOfPropertyChange(() => HasNoPlaylists);
        }

        NewName = string.Empty;
    }
}
