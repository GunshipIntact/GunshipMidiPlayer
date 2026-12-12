using System.Collections.Generic;
using System.Linq;
using System.Diagnostics.CodeAnalysis;
using WindowsInput.Native;

namespace GunshipLyreMidiPlayer.WPF.Core;

[SuppressMessage("ReSharper", "InconsistentNaming")]
[SuppressMessage("ReSharper", "StringLiteralTypo")]
[SuppressMessage("ReSharper", "IdentifierTypo")]
[SuppressMessage("ReSharper", "CollectionNeverQueried.Global")]
public static class Keyboard
{
    public enum Instrument
    {
        WindsongLyre,
        FloralZither,
        VintageLyre,
        Ukulele,
        LeapingSpiritPiano,
        HarmonicKeys,
        LingeringEuphonia,
        NightwindHorn,
        Vodyanitsa
    }

    public enum Layout
    {
        QWERTY,
        QWERTZ,
        AZERTY,
        DVORAK,
        DVORAKLeft,
        DVORAKRight,
        Colemak
    }

    public static readonly Dictionary<Instrument, string> InstrumentNames = new()
    {
        [Instrument.WindsongLyre] = "Windsong Lyre",
        [Instrument.FloralZither] = "Floral Zither",
        [Instrument.VintageLyre]        = "Vintage Lyre",
        [Instrument.Ukulele]            = "Ukulele",
        [Instrument.LeapingSpiritPiano] = "Leaping Spirit Piano",
        [Instrument.HarmonicKeys]       = "Harmonic Keys",
        [Instrument.LingeringEuphonia]  = "Lingering Euphonia",
        [Instrument.NightwindHorn]      = "Nightwind Horn",
        [Instrument.Vodyanitsa]         = "Vodyanitsa"
    };

    /// <summary>Marks a key slot that the instrument does not use.</summary>
    public const int Unused = -1;

    /// <summary>Instruments whose top row (Q-U) plays chords instead of single notes.</summary>
    public static bool HasChords(Instrument instrument)
        => instrument is Instrument.Ukulele or Instrument.LingeringEuphonia;

    /// <summary>
    ///     Settings "Use special keys": when off, the purple chord row and the flat (b) keys
    ///     are never pressed, and songs are fitted to the other keys only.
    /// </summary>
    public static bool UseSpecialKeys { get; set; } = true;

    /// <summary>
    ///     Settings "Play notes outside the range": when off, notes higher or lower than the
    ///     instrument's keys are skipped instead of being moved into range by octaves.
    /// </summary>
    public static bool PlayOutOfRange { get; set; } = true;

    /// <summary>True for the flat (b) notes: Db, Eb, Gb, Ab and Bb in any octave.</summary>
    public static bool IsFlat(int note) => (note % 12 + 12) % 12 is 1 or 3 or 6 or 8 or 10;

    /// <summary>Whether chords are added and the chord row is used (chord instrument, special keys on).</summary>
    public static bool UsesChords(Instrument instrument) => UseSpecialKeys && HasChords(instrument);

    /// <summary>Whether the key in this slot may be pressed, given the special keys setting.</summary>
    public static bool IsKeyAllowed(Instrument instrument, int slot, int note)
        => note != Unused && (UseSpecialKeys || (!IsFlat(note) && !(HasChords(instrument) && slot >= ChordRowStart)));

    public static readonly Dictionary<Layout, string> LayoutNames = new()
    {
        [Layout.QWERTY]      = "QWERTY",
        [Layout.QWERTZ]      = "QWERTZ",
        [Layout.AZERTY]      = "AZERTY",
        [Layout.DVORAK]      = "DVORAK",
        [Layout.DVORAKLeft]  = "DVORAK Left Handed",
        [Layout.DVORAKRight] = "DVORAK Right Handed",
        [Layout.Colemak]     = "Colemak"
    };

    private static readonly IReadOnlyList<VirtualKeyCode> AZERTY = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_W,
        VirtualKeyCode.VK_X,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_V,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.OEM_COMMA,

        VirtualKeyCode.VK_Q,
        VirtualKeyCode.VK_S,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_J,

        VirtualKeyCode.VK_A,
        VirtualKeyCode.VK_Z,
        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_R,
        VirtualKeyCode.VK_T,
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_U
    };

    private static readonly IReadOnlyList<VirtualKeyCode> Colemak = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_Z,
        VirtualKeyCode.VK_X,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_V,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_J,
        VirtualKeyCode.VK_M,

        VirtualKeyCode.VK_A,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_T,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_Y,

        VirtualKeyCode.VK_Q,
        VirtualKeyCode.VK_W,
        VirtualKeyCode.VK_K,
        VirtualKeyCode.VK_S,
        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_O,
        VirtualKeyCode.VK_I
    };

    private static readonly IReadOnlyList<VirtualKeyCode> DVORAK = new List<VirtualKeyCode>
    {
        VirtualKeyCode.OEM_2,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_I,
        VirtualKeyCode.OEM_PERIOD,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.VK_L,
        VirtualKeyCode.VK_M,

        VirtualKeyCode.VK_A,
        VirtualKeyCode.OEM_1,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_U,
        VirtualKeyCode.VK_J,
        VirtualKeyCode.VK_C,

        VirtualKeyCode.VK_X,
        VirtualKeyCode.OEM_COMMA,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_O,
        VirtualKeyCode.VK_K,
        VirtualKeyCode.VK_T,
        VirtualKeyCode.VK_F
    };

    private static readonly IReadOnlyList<VirtualKeyCode> DVORAKLeft = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_L,
        VirtualKeyCode.VK_X,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_V,
        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.VK_6,

        VirtualKeyCode.VK_K,
        VirtualKeyCode.VK_U,
        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_5,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_8,

        VirtualKeyCode.VK_W,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_J,
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_R,
        VirtualKeyCode.VK_T
    };

    private static readonly IReadOnlyList<VirtualKeyCode> DVORAKRight = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_L,
        VirtualKeyCode.OEM_COMMA,
        VirtualKeyCode.VK_P,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.VK_7,

        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_U,
        VirtualKeyCode.VK_K,
        VirtualKeyCode.VK_8,
        VirtualKeyCode.OEM_PERIOD,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_5,

        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_M,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_J,
        VirtualKeyCode.VK_O,
        VirtualKeyCode.VK_I
    };

    private static readonly IReadOnlyList<VirtualKeyCode> QWERTY = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_Z,
        VirtualKeyCode.VK_X,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_V,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.VK_M,

        VirtualKeyCode.VK_A,
        VirtualKeyCode.VK_S,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_J,

        VirtualKeyCode.VK_Q,
        VirtualKeyCode.VK_W,
        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_R,
        VirtualKeyCode.VK_T,
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_U
    };

    private static readonly IReadOnlyList<VirtualKeyCode> QWERTZ = new List<VirtualKeyCode>
    {
        VirtualKeyCode.VK_Y,
        VirtualKeyCode.VK_X,
        VirtualKeyCode.VK_C,
        VirtualKeyCode.VK_V,
        VirtualKeyCode.VK_B,
        VirtualKeyCode.VK_N,
        VirtualKeyCode.VK_M,

        VirtualKeyCode.VK_A,
        VirtualKeyCode.VK_S,
        VirtualKeyCode.VK_D,
        VirtualKeyCode.VK_F,
        VirtualKeyCode.VK_G,
        VirtualKeyCode.VK_H,
        VirtualKeyCode.VK_J,

        VirtualKeyCode.VK_Q,
        VirtualKeyCode.VK_W,
        VirtualKeyCode.VK_E,
        VirtualKeyCode.VK_R,
        VirtualKeyCode.VK_T,
        VirtualKeyCode.VK_Z,
        VirtualKeyCode.VK_U
    };

    private static readonly List<int> DefaultNotes = new()
    {
        48, // C3
        50, // D3
        52, // E3
        53, // F3
        55, // G3
        57, // A3
        59, // B3

        60, // C4
        62, // D4
        64, // E4
        65, // F4
        67, // G4
        69, // A4
        71, // B4

        72, // C5
        74, // D5
        76, // E5
        77, // F5
        79, // G5
        81, // A5
        83  // B5
    };

    private static readonly List<int> VintageNotes = new()
    {
        48, // C3
        50, // D3
        51, // Eb3
        53, // F3
        55, // G3
        57, // A3
        58, // Bb3

        60, // C4
        62, // D4
        63, // Eb4
        65, // F4
        67, // G4
        69, // A4
        70, // Bb4

        72, // C5
        73, // Db5
        75, // Eb5
        77, // F5
        79, // G5
        80, // Ab5
        82  // Bb5
    };

    // Every note list below is in key order: bottom row (Z-M), middle row (A-J), top row (Q-U).

    /// <summary>
    ///     Ukulele (same in-game UI as Lingering Euphonia): Z-M play C4-B4, A-J play C5-B5,
    ///     and Q-U are the chords C, Dm, Em, F, G, Am, G7. The chord keys are pressed by the
    ///     trigger pitches C3-B3, which <see cref="NoteFitter" /> adds by reading the song's
    ///     harmony; the song's own notes are always fitted to the note rows.
    /// </summary>
    private static readonly List<int> UkuleleNotes = new()
    {
        60, 62, 64, 65, 67, 69, 71, // C4-B4
        72, 74, 76, 77, 79, 81, 83, // C5-B5
        48, 50, 52, 53, 55, 57, 59  // C3-B3 -> C Dm Em F G Am G7 chords
    };

    /// <summary>
    ///     Lingering Euphonia: same layout as the Ukulele, one octave lower.
    ///     Z-M play C3-B3, A-J play C4-B4, chord trigger pitches are C2-B2.
    /// </summary>
    private static readonly List<int> EuphoniaNotes = new()
    {
        48, 50, 52, 53, 55, 57, 59, // C3-B3
        60, 62, 64, 65, 67, 69, 71, // C4-B4
        36, 38, 40, 41, 43, 45, 47  // C2-B2 -> C Dm Em F G Am G7 chords
    };

    /// <summary>
    ///     Nightwind Horn: 14 keys over two octaves (C3-B4), confirmed with an in-game screenshot:
    ///     the bass-clef row is A-J (C3-B3) and the treble-clef row is Q-U (C4-B4).
    ///     The bottom row (Z-M) isn't used.
    /// </summary>
    private static readonly List<int> HornNotes = new()
    {
        Unused, Unused, Unused, Unused, Unused, Unused, Unused, // Z-M: not used
        48, 50, 52, 53, 55, 57, 59,                             // A-J: C3-B3 (bass)
        60, 62, 64, 65, 67, 69, 71                              // Q-U: C4-B4 (treble)
    };

    public static IEnumerable<VirtualKeyCode> GetLayout(Layout layout) => layout switch
    {
        Layout.QWERTY      => QWERTY,
        Layout.QWERTZ      => QWERTZ,
        Layout.AZERTY      => AZERTY,
        Layout.DVORAK      => DVORAK,
        Layout.DVORAKLeft  => DVORAKLeft,
        Layout.DVORAKRight => DVORAKRight,
        Layout.Colemak     => Colemak,
        _                  => QWERTY
    };

    /// <summary>The pitches the instrument can play (unused key slots left out).</summary>
    public static IReadOnlyList<int> GetPlayableNotes(Instrument instrument)
        => GetNotes(instrument).Where((n, slot) => IsKeyAllowed(instrument, slot, n)).ToList();

    /// <summary>
    ///     The pitches played by single-note keys. On chord instruments this leaves out the
    ///     chord row, so songs are fitted to the note rows and chords are added separately.
    /// </summary>
    public static IReadOnlyList<int> GetSingleNotes(Instrument instrument)
        => (HasChords(instrument) ? GetNotes(instrument).Take(ChordRowStart) : GetNotes(instrument))
            .Where((n, slot) => IsKeyAllowed(instrument, slot, n)).ToList();

    /// <summary>On chord instruments, the chord keys are the last 7 slots (Q-U): C Dm Em F G Am G7.</summary>
    public const int ChordRowStart = 14;

    public static IList<int> GetNotes(Instrument instrument) => instrument switch
    {
        Instrument.WindsongLyre       => DefaultNotes,
        Instrument.FloralZither       => DefaultNotes,
        Instrument.VintageLyre        => VintageNotes,
        Instrument.Ukulele            => UkuleleNotes,
        Instrument.LeapingSpiritPiano => DefaultNotes,
        Instrument.HarmonicKeys       => DefaultNotes,
        Instrument.LingeringEuphonia  => EuphoniaNotes,
        Instrument.NightwindHorn      => HornNotes,
        Instrument.Vodyanitsa         => HornNotes, // Same keys as the Nightwind Horn.
        _                             => DefaultNotes
    };
}