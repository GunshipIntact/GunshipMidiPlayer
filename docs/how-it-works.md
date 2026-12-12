# How it works

This page explains how Gunship MIDI Player turns a MIDI song into key presses for each instrument.

## Instrument keys

Pictures of every layout are in [images/instruments](images/instruments).

| Instrument | Q W E R T Y U | A S D F G H J | Z X C V B N M |
| --- | --- | --- | --- |
| Lingering Euphonia | Chords: C Dm Em F G Am G7 | C4 to B4 | C3 to B3 |
| Ukulele | Chords: C Dm Em F G Am G7 | C5 to B5 | C4 to B4 |
| Vintage Lyre | C5 Db5 Eb5 F5 G5 Ab5 Bb5 | C4 D4 Eb4 F4 G4 A4 Bb4 | C3 D3 Eb3 F3 G3 A3 Bb3 |
| Floral Zither, Harmonic Keys, Leaping Spirit Piano, Windsong Lyre | C5 to B5 | C4 to B4 | C3 to B3 |
| Nightwind Horn, Vodyanitsa | treble clef: C4 to B4 | bass clef: C3 to B3 | not used |

**Arranged instruments.** The Lingering Euphonia, Ukulele and Vintage Lyre can't play every note of a song, so the player arranges the song for them, the way a musician would:
- The melody goes on top, moved by whole octaves so it stays in the instrument's range.
- The harmony is read every half bar and matched to the chords of the instrument's own scale.
- A bass note plays when the chord changes.
- The purple chord key (Euphonia and Ukulele) is pressed only when the chord really changes, so it never rings over the wrong harmony.

**Other instruments.** Each track is moved by whole octaves to where most of its notes land on keys. Notes still out of range move to the nearest octave that has a key, and notes that land on the same key at the same moment are merged.

**Use special keys** (Settings, on by default) allows the purple chord row and the flat (b) keys of the Vintage Lyre. Turn it off to play only the plain keys.

## Keys and Auto key

A song's key is how far it is shifted, shown as the note that becomes C (for example F3). **Auto key** tries every key and picks the one where the most notes land in the instrument's scale. You can also change the key with the ▾▴ arrows on a song row, or click it and type one, like C#3 or Eb4.

Key, transpose and speed are saved for each song and each instrument. If you move a song to another instrument, the settings it had there come back. The first time a song goes on a new instrument, it gets the best Auto key for it.

## Transpose

Notes that still don't fit the instrument's scale can be skipped (**No**), or moved one semitone **Up** or **Down**.

## Where settings are saved

Your songs, playlists and looks are saved in `%LocalAppData%\GunshipMidiPlayer`, so they stay when you update or move the program. Other settings are kept by Windows and are brought over too.
