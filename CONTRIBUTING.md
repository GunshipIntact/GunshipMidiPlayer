# Contributing

Thanks for wanting to help! Bug reports, song problems, new instrument layouts and code are all welcome.

Please follow the [Code of Conduct](CODE_OF_CONDUCT.md) in all your interactions with the project.

## Reporting a problem

Open an [issue](https://github.com/GunshipIntact/GunshipLyreMidiPlayer/issues/new/choose) and pick **Bug report** or **Feature request**. If a song sounds wrong, attach the `.mid` file (zip it first) and say which instrument, key, transpose and speed you used.

## Changing the code

Before a big change, open an issue first so we can talk about it.

### Requirements

- Windows 10 or 11
- [Git](https://git-scm.com)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Optional: Visual Studio 2026, JetBrains Rider or VS Code

### Build and run

```bat
git clone https://github.com/GunshipIntact/GunshipLyreMidiPlayer.git
cd GunshipLyreMidiPlayer
dotnet build
dotnet run --project src/GunshipLyreMidiPlayer.WPF
```

To make the same single exe that the releases have:

```bat
dotnet publish src/GunshipLyreMidiPlayer.WPF -c Release -o .\portable
```

The program is then `portable\GunshipLyreMidiPlayer.exe`, with `LICENSE.txt` and `THIRD-PARTY-NOTICES.md` next to it.

### Where things are

| Folder | What's in it |
| --- | --- |
| `src/GunshipLyreMidiPlayer.WPF/Core` | Playing: instrument key layouts (`Keyboard.cs`), key presses (`LyrePlayer.cs`), fitting songs to an instrument (`NoteFitter.cs`), arranging for the Euphonia, Ukulele and Vintage Lyre (`Arranger.cs`), playlists and song settings |
| `src/GunshipLyreMidiPlayer.WPF/ViewModels` | What each screen does (MVVM with [Stylet](https://github.com/canton7/Stylet)) |
| `src/GunshipLyreMidiPlayer.WPF/Views` | The screens (XAML) |
| `src/GunshipLyreMidiPlayer.Data` | Saved settings, the song library database and MIDI file loading |
| `docs` | Longer explanations, such as [how songs are arranged](docs/how-it-works.md) |
| `.github/workflows` | `build.yml` checks every push; `release.yml` builds a release when a version tag is pushed |

### Pull requests

1. Keep the change focused on one thing.
2. Make sure `dotnet build` works.
3. If users will notice the change, add it to [CHANGELOG.md](CHANGELOG.md) and the README.
4. The maintainer reviews and merges it.

## Making a release (maintainer)

1. Raise `<Version>` in `src/GunshipLyreMidiPlayer.WPF/GunshipLyreMidiPlayer.WPF.csproj`. Versions are always 1.x: only the number after "1." goes up (1.0, 1.1, 1.2, ...). The window title follows it.
2. Add the changes to [CHANGELOG.md](CHANGELOG.md).
3. Push a tag with the same version, for example `v1.1`. GitHub Actions builds the program and attaches `GunshipMidiPlayer_v1.1_win-x64.zip` to a new release.

By contributing, you agree that your work is released under the project's [MIT License](LICENSE).
