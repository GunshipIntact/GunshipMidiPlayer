# Changelog

All notable changes to Gunship MIDI Player. Versions are always 1.x: only the number after "1." goes up.

## [Unreleased]

### Added
- **Missing songs**: when the program starts and songs were moved, renamed or deleted, one window lists them by the folder they were missing from. **Browse...** finds a song, and the other missing songs from the same folder (and its subfolders) are found with it. **Search a folder...** looks for all of them in one folder. **Ignore** starts without them; **Don't show again** stays quiet about them until a different song goes missing. Found songs keep their playlists, order and settings. **Settings > Missing songs** opens the window again at any time. Folder paths follow the **Hide file locations** setting.

### Changed
- The program and its code are renamed from GunshipLyreMidiPlayer to GunshipMidiPlayer. The program is now `GunshipMidiPlayer.exe`; your library, playlists, looks and settings are brought over on the first start. Links and update checks use the renamed GunshipIntact/GunshipMidiPlayer repository.
- The **High / low notes** switch is greyed out on the Ukulele, Lingering Euphonia and Vintage Lyre, where it can't change anything, and its description now explains that it only affects the few notes still out of reach after songs are fitted by octaves.

## [1.1] - 2026-12

### Fixed
- Playlists (and each playlist's own look) were never saved, so they were gone after a restart. They are now saved every time you change them.
- The update check now understands release tags written like `v.1.0` or `V1.0`.

## [1.0] - 2026-12

The first Gunship MIDI Player release: a rebuild of [Genshin Lyre MIDI Player](https://github.com/sabihoshi/GenshinLyreMidiPlayer) 4.0.5 by sabihoshi.

### Added
- New instruments: Ukulele, Lingering Euphonia, Nightwind Horn, Vodyanitsa, Leaping Spirit Piano and Harmonic Keys, including the purple chord row.
- An arranger for the Lingering Euphonia, Ukulele and Vintage Lyre. It plays the melody on top, a bass note on chord changes, and a chord key only when the harmony changes.
- Songs are fitted to each instrument by whole octaves, so out-of-range notes still play.
- Auto key, and settings for each song: instrument, key, transpose, speed, hold mode and merge notes. Key, transpose and speed are remembered separately for each instrument.
- You can type a key directly on a song row (e.g. C#3 or Eb4).
- "Use special keys" and "Play notes outside the range" switches.
- Three hold modes: tap, like the MIDI, or a fixed time.
- A new layout: a library, a playlists column, a now-playing bar, playlists that can share songs, drag to reorder, drag-select and column sorting.
- Looks: 7 colour palettes, including a Custom one with a colour picker. Each playlist can have its own look with three pictures and opacity sliders. The colour picker has a pipette that copies any colour in the window.
- Focus modes, always on top, and global hotkeys (Esc stops, Shift+Enter resumes, both can be changed).
- A song settings dialog when adding songs, and an "Add to playlists" window.
- Playlists can be dragged into any order, and any playlist (All songs too) can be renamed by clicking its name on the banner.
- Privacy: "Hide file locations" shows only song names, and error messages write your user folder as `%USERPROFILE%`.

### Changed
- Moved to .NET 10, with up-to-date, security-patched libraries.
- The download is now about 22 MB instead of about 200 MB. The .NET 10 Desktop Runtime is installed once instead.
- The Windows media pop-up uses a small built-in bridge instead of the Windows SDK package.
- Only `.mid` and `.midi` files are accepted.
- Update checks use this repository.
- The program and its code are renamed from GenshinLyreMidiPlayer to GunshipLyreMidiPlayer. The program is now `GunshipLyreMidiPlayer.exe`; settings from the old name are brought over.
- The library, playlists and looks are saved in `%LocalAppData%\GunshipMidiPlayer`, so they stay when you update or move the program. Older data is brought over on the first start.

### Fixed
- Two Vintage Lyre keys (W and E) played D5 and E5 instead of Db5 and Eb5.

### Removed
- Test mode (playing through the speakers), the start timer, the MIDI input device option and the transition style setting.

[1.1]: https://github.com/GunshipIntact/GunshipMidiPlayer/releases/tag/v1.1
[1.0]: https://github.com/GunshipIntact/GunshipMidiPlayer/releases/tag/v1.0
