<p align="center"><img src="docs/images/icon.png" alt="Gunship MIDI Player icon" width="128"></p>

# Gunship MIDI Player

Plays MIDI songs on Genshin Impact's in-game instruments by pressing the right keys for you. It supports every instrument in the game, arranges songs so they sound good on each one, and has a music-player style library with playlists, themes and per-song settings.

Gunship MIDI Player is a rebuild of [Genshin Lyre MIDI Player](https://github.com/sabihoshi/GenshinLyreMidiPlayer) by [sabihoshi](https://github.com/sabihoshi). See [What's new compared to the original](#whats-new-compared-to-the-original).

## **[Download the latest version][latest]**

![Gunship MIDI Player](docs/images/player.png)

<a id="screenshots"></a>
<details>
<summary><h2>Screenshots</h2></summary>

| Customize | Song settings | Settings |
| --- | --- | --- |
| ![Customize panel](docs/images/customize.png) | ![Song settings dialog](docs/images/song-settings.png) | ![Settings page](docs/images/settings.png) |

</details>

<a id="install-and-play"></a>
<details>
<summary><h2>Install and play</h2></summary>

1. Install the **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)**, once. If it's missing, the program shows a link to it when you open it.
2. Download `GunshipMidiPlayer_..._win-x64.zip` from the [latest release][latest] and unzip it anywhere.
3. Open `GunshipLyreMidiPlayer.exe`. No installation is needed.
4. Add your `.mid` files (button, drag and drop, or a whole folder).

   ![Adding songs](docs/images/step-4-add-songs.png)

5. Set the song settings. A window opens for the songs you added: pick the **instrument**, then the key (or **Auto key**), transpose, speed, hold notes and merge notes. Click **Add**, or **Use defaults** to skip this. You can change them later with Song settings or on the song's row.

   ![The song settings window](docs/images/step-5-song-settings.png)

6. Open Genshin, take out the instrument, and press play in the player.

   ![Playing in Genshin](docs/images/step-6-play.png)

> **Windows SmartScreen:** the program isn't code-signed, so Windows may show "Windows protected your PC". Click **More info**, then **Run anyway**.

Press **Esc** to stop and **Shift+Enter** to resume, even while Genshin is in front. Both keys can be changed in Settings.

</details>

<a id="features"></a>
<details>
<summary><h2>Features</h2></summary>

- **Every instrument:** Windsong Lyre, Floral Zither, Vintage Lyre, Leaping Spirit Piano, Harmonic Keys, Ukulele, Lingering Euphonia, Nightwind Horn and Vodyanitsa.
- **Settings for each song:** instrument, key, transpose, speed, hold mode and merge notes. Key, transpose and speed are remembered separately for each instrument, so switching a song's instrument brings back what it had on that one. New songs open a settings dialog, and **Auto key** picks the key that fits the instrument best. To change a key by hand, use the arrows or click the key (e.g. D3) and type a new one (e.g. C#3 or Eb4).
- **Speed:** 0.25x steps or any typed value, saved per song.
- **Hold notes:** tap every note, hold like the MIDI, or hold for a fixed time.
- **Library and playlists:** a Spotify-style layout with a playlists column and a now-playing bar. A song can be in several playlists. Reorder songs and playlists by dragging, select several with a drag, and sort by any column. Click a playlist's name on its banner to rename it, All songs included.
- **Looks:** 7 colour palettes, including a Custom one with an Office-style colour picker and a pipette that copies any colour in the window. Each playlist can have its own look with three pictures (top banner, song list, playlists column), each with its own opacity slider.
- **Focus:** if you click away from Genshin, the player can jump back to Genshin (default), pause until you return, or keep playing (experimental).
- **Always on top:** on by default; the pin icon turns it off.
- **Global hotkeys:** Esc stops and Shift+Enter resumes, both changeable.
- **Windows media pop-up:** play, pause, next and previous from the media keys and the Windows volume pop-up.
- **Piano sheet:** turns a song into key letters you can share.
- **Keyboard layouts:** QWERTY, QWERTZ, AZERTY, DVORAK and Colemak.
- **Privacy:** "Hide file locations" (on by default) shows only song names, and error messages write your user folder as `%USERPROFILE%`, so screenshots don't show your Windows user name.
- **Update check:** Settings says whether a newer version is out.

</details>

<a id="whats-new-compared-to-the-original"></a>
<details>
<summary><h2>What's new compared to the original</h2></summary>

The original player was made for the Windsong Lyre in 2021–2022. Here's how it compares with this version.

| Area | Original (4.0.5) | Gunship MIDI Player 1.0 |
| --- | --- | --- |
| Instruments | Windsong Lyre, Floral Zither, Vintage Lyre | 9: adds Ukulele, Lingering Euphonia, Nightwind Horn, Vodyanitsa, Leaping Spirit Piano and Harmonic Keys |
| Purple chord keys | Not supported | Used on the Euphonia and Ukulele |
| Vintage Lyre W and E keys | Played D5 and E5 (wrong) | Play Db5 and Eb5 |
| Notes out of range | Skipped, or shifted a semitone | Moved by whole octaves onto a key |
| Arranging | Every note played as written | Melody, bass and chords for the Euphonia, Ukulele and Vintage Lyre |
| Key | One key for every song | Per song, Auto key, typed keys like C#3, remembered per instrument |
| Speed | Preset speeds | 0.25x steps or any typed value, saved per song |
| Hold notes | On or off | Tap, like the MIDI, or a fixed time |
| Library and playlists | History list and one playlist | Library, your own playlists, drag to reorder, sort by column |
| Looks | Light or dark | 7 palettes plus custom colours, a look per playlist with 3 pictures |
| Focus (leaving Genshin) | Playback stops | Jump back to Genshin, pause, or keep playing |
| Hotkeys | None | Esc stops, Shift+Enter resumes, both changeable |
| Always on top | None | On by default; turn it off with the pin icon or in Settings |
| Windows media pop-up | Windows SDK package (25 MB) | Small built-in bridge |
| Download size | About 200 MB | About 22 MB, with the .NET 10 Desktop Runtime installed once |
| Saved library and settings | Lost after an update or a moved exe | Kept in `%LocalAppData%\GunshipMidiPlayer` |
| Test mode, start timer, MIDI input device, transition style | Included | Removed |

</details>

<a id="instruments"></a>
<details>
<summary><h2>Instruments</h2></summary>

The key layouts and the details are in [How it works](docs/how-it-works.md).

Nine instruments in four groups. Instruments in a group use the same keys and play the same way.

- **Three rows of 7:** Floral Zither, Harmonic Keys, Leaping Spirit Piano, Windsong Lyre. Three octaves of plain notes, C3 to B5.

  ![Three rows of 7 key layout](docs/images/instruments/three-rows-of-7.png)

- **Two rows of 7:** Nightwind Horn, Vodyanitsa. Two octaves of plain notes, C3 to B4. The bottom row isn't used.

  ![Two rows of 7 key layout](docs/images/instruments/two-rows-of-7.png)

- **Chord keyboards:** Lingering Euphonia, Ukulele. Two rows of notes plus a purple row of chord keys.

  ![Chord keyboard key layout](docs/images/instruments/chord-keyboards.png)

- **Flat-key lyre:** Vintage Lyre. Three rows of 7 with flat (b) keys.

  ![Vintage Lyre key layout](docs/images/instruments/flat-key-lyre.png)

The Lingering Euphonia, Ukulele and Vintage Lyre can't play every note of a song, so the player arranges songs for them the way a musician would: the melody on top, a bass note on chord changes, and the purple chord key only when the harmony really changes. On the other instruments, songs are moved by whole octaves so every note lands on a key.

</details>

<a id="can-this-get-me-banned"></a>
<details>
<summary><h2>Can this get me banned?</h2></summary>

Use it at your own risk. This is a third-party tool that sends key presses to the game. HoYoverse hasn't approved it, and Genshin Impact's terms of service don't allow third-party software that automates the game. As far as we know, people haven't been banned for playing music this way, but we can't promise that. To be safe:
- Use it only for the in-game instruments.
- Don't use it to spam keys or to annoy other players.

</details>

<a id="build-it-yourself"></a>
<details>
<summary><h2>Build it yourself</h2></summary>

You only need this if you want to change the code. Players should use the [release][latest]. The steps are in [CONTRIBUTING.md](CONTRIBUTING.md).

</details>

<a id="credits-and-sources"></a>
<details>
<summary><h2>Credits and sources</h2></summary>

- **[sabihoshi](https://github.com/sabihoshi)** made the original [Genshin Lyre MIDI Player](https://github.com/sabihoshi/GenshinLyreMidiPlayer), which this project is built on.
- The original credits: [ianespana](https://github.com/ianespana)'s [ShawzinBot](https://github.com/ianespana/ShawzinBot) (inspiration), [yoroshikun](https://github.com/yoroshikun)'s [Flutter Genshin Lyre Auto Player](https://github.com/yoroshikun/flutter_genshin_lyre_player) (history and design ideas), and [Lantua](https://github.com/lantua) (music theory help).
- Sources for the instrument ranges:
  - the in-game key layouts;
  - the StarryCosmosPiano soundfont notes (Ukulele and Lingering Euphonia pitch ranges);
  - the [Jed556/AutoMidiPlayer](https://github.com/Jed556/AutoMidiPlayer) wiki (Nightwind Horn range). Only information was used from it, no code.
- Libraries: [DryWetMIDI](https://github.com/melanchall/drywetmidi), [ModernWPF](https://github.com/Kinnara/ModernWpf), [WPF UI](https://github.com/lepoco/wpfui), [Stylet](https://github.com/canton7/Stylet), [InputSimulator](https://github.com/michaelnoonan/inputsimulator), [Fody/PropertyChanged](https://github.com/Fody/PropertyChanged), [Entity Framework Core and SQLite](https://github.com/dotnet/efcore), [Humanizer](https://github.com/Humanizr/Humanizer) and [.NET](https://github.com/dotnet). Their licenses are in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

See [CHANGELOG.md](CHANGELOG.md) for the full list of changes in each version.

</details>

<a id="license-and-legal"></a>
<details>
<summary><h2>License and legal</h2></summary>

- This project is under the [MIT License](LICENSE). It keeps sabihoshi's original copyright notice, as the MIT license requires.
- Genshin Impact, its instruments and all related names and art are trademarks and copyright of COGNOSPHERE PTE. LTD. (HoYoverse) and miHoYo Co., Ltd. This project is a fan-made tool. It is not affiliated with or endorsed by HoYoverse or miHoYo.
- MIDI files belong to their authors. Only play songs you have the right to use.
- The software is provided "as is", without warranty of any kind (see the license).

</details>

[latest]: https://github.com/GunshipIntact/GunshipLyreMidiPlayer/releases/latest
