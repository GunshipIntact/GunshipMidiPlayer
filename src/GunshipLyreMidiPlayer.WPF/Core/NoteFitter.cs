using System;
using System.Collections.Generic;
using System.Linq;
using Melanchall.DryWetMidi.Common;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     Moves the notes of a song onto the keys an instrument actually has.
///     The instruments only have 14 to 21 fixed pitches over two or three octaves,
///     while songs often span five or more. Without this step, notes outside the
///     instrument are skipped or folded one by one, which breaks up bass lines.
/// </summary>
/// <remarks>
///     All pitches here are the song's own MIDI note numbers. A note is played as
///     <c>pitch - keyOffset</c>, the same as the player does at playback time.
/// </remarks>
public static class NoteFitter
{
    /// <summary>How chord keys (the purple row) are added on chord instruments. Set from Settings.</summary>
    public enum ChordStyle
    {
        /// <summary>Strum whenever the harmony changes, and at the start of each bar (the original way).</summary>
        Changes = 0,

        /// <summary>One strum per bar, with the chord that fits the whole bar best.</summary>
        Bars = 1,

        /// <summary>One strum per bar, and only the top (melody) note is played on the note keys.</summary>
        MelodyAndBars = 2
    }

    public static ChordStyle Chords { get; set; } = ChordStyle.MelodyAndBars;

    /// <summary>MIDI channel 10 (index 9) is drums, which have no real pitch.</summary>
    public const int DrumChannel = 9;

    private static readonly int[] OctaveShifts = { 0, 12, -12, 24, -24, 36, -36 };

    /// <summary>
    ///     Picks the octave shift for one track that puts the most of its notes
    ///     straight onto the instrument's keys. Ties go to the smallest shift.
    /// </summary>
    public static int BestTrackShift(IReadOnlyCollection<int> pitches, ISet<int> playable, int keyOffset)
    {
        if (pitches.Count == 0) return 0;

        return OctaveShifts
            .Select(shift => (Shift: shift, Count: pitches.Count(p => playable.Contains(p - keyOffset + shift))))
            .OrderByDescending(r => r.Count)
            .ThenBy(r => Math.Abs(r.Shift))
            .First().Shift;
    }

    /// <summary>
    ///     Returns the octave of <paramref name="pitch" /> nearest to it that lands on a key,
    ///     or <c>null</c> if no octave of it does (the note is not in the instrument's scale).
    /// </summary>
    public static int? NearestPlayableOctave(int pitch, ISet<int> playable, int keyOffset)
    {
        foreach (var shift in OctaveShifts.OrderBy(Math.Abs))
        {
            var candidate = pitch + shift;
            if (candidate is < 0 or > 127) continue;
            if (playable.Contains(candidate - keyOffset)) return candidate;
        }

        return null;
    }

    /// <summary>
    ///     Finds the key offset that suits the song best. First it maximises how many
    ///     notes are in the instrument's scale in some octave (so the key is right),
    ///     then how many land on a key after each track is moved to its best octave
    ///     (so the octave is right), then prefers the offset closest to the current one.
    /// </summary>
    /// <param name="tracks">The pitches of each track, drums left out.</param>
    /// <returns>The best offset and the share (0 to 1) of notes that fit without snapping.</returns>
    public static (int Offset, double Fit) FindBestOffset(
        IReadOnlyList<IReadOnlyCollection<int>> tracks, IEnumerable<int> playableNotes,
        int minOffset, int maxOffset, int currentOffset)
    {
        var playable = playableNotes.ToHashSet();
        var total = tracks.Sum(t => t.Count);
        if (total == 0) return (currentOffset, 0);

        var best = Enumerable.Range(minOffset, maxOffset - minOffset + 1)
            .Select(offset =>
            {
                var inScale = tracks.Sum(t => t.Count(p => NearestPlayableOctave(p, playable, offset) is not null));
                var exact = tracks.Sum(t =>
                {
                    var shift = BestTrackShift(t, playable, offset);
                    return t.Count(p => playable.Contains(p - offset + shift));
                });
                return (Offset: offset, InScale: inScale, Exact: exact);
            })
            .OrderByDescending(r => r.InScale)
            .ThenByDescending(r => r.Exact)
            .ThenBy(r => Math.Abs(r.Offset - currentOffset))
            .First();

        return (best.Offset, (double) best.InScale / total);
    }

    /// <summary>
    ///     Rewrites the notes of <paramref name="midi" /> in place so they fit the instrument:
    ///     <list type="number">
    ///         <item>each track is moved by whole octaves to where most of its notes land on keys;</item>
    ///         <item>any note still off the keys is moved to its nearest octave that is on a key;</item>
    ///         <item>on chord instruments, chord keys are added where the song's harmony matches a chord;</item>
    ///         <item>notes that now hit the same key at the same moment are merged into one.</item>
    ///     </list>
    ///     Notes that are not in the instrument's scale in any octave are left alone, so the
    ///     Transpose setting still decides whether they are snapped up, down, or skipped.
    ///     Drum notes are not changed.
    /// </summary>
    public static void Fit(MidiFile midi, Keyboard.Instrument instrument, int keyOffset)
    {
        // Lingering Euphonia, Ukulele and Vintage Lyre get a full arrangement (melody, bass, chords) instead.
        if (Arranger.Arranges(instrument))
        {
            Arranger.Arrange(midi, instrument, keyOffset, Keyboard.UsesChords(instrument));
            return;
        }

        var playable = Keyboard.GetSingleNotes(instrument).ToHashSet();
        if (playable.Count == 0) return;

        // With "Play notes outside the range" off, only notes already inside the keys' range
        // are moved onto a key; higher and lower notes are left to be skipped.
        var lowest  = playable.Min() + keyOffset;
        var highest = playable.Max() + keyOffset;

        foreach (var track in midi.GetTrackChunks().ToList())
        {
            var pitches = track.GetNotes()
                .Where(n => n.Channel != DrumChannel)
                .Select(n => (int) n.NoteNumber)
                .ToList();
            if (pitches.Count == 0) continue;

            var shift = BestTrackShift(pitches, playable, keyOffset);

            track.ProcessNotes(note =>
            {
                var pitch = Math.Clamp(note.NoteNumber + shift, 0, 127);
                if (Keyboard.PlayOutOfRange || pitch >= lowest && pitch <= highest)
                    pitch = NearestPlayableOctave(pitch, playable, keyOffset) ?? pitch;
                note.NoteNumber = (SevenBitNumber) (byte) pitch;
            }, note => note.Channel != DrumChannel);
        }

        if (Keyboard.UsesChords(instrument))
        {
            var triggers = Keyboard.GetNotes(instrument).Skip(Keyboard.ChordRowStart).ToList();
            // Chords are worked out from the full song, before any notes are thinned out.
            var chords = Chords == ChordStyle.Changes
                ? FindChordsOnChanges(midi, triggers, keyOffset)
                : FindChordsPerBar(midi, triggers, keyOffset);

            if (Chords == ChordStyle.MelodyAndBars) KeepMelodyOnly(midi);

            if (chords.Count > 0)
            {
                var chunk = new TrackChunk();
                chunk.AddObjects(chords);
                midi.Chunks.Add(chunk);
            }
        }

        RemoveDuplicates(midi);
    }

    /// <summary>The notes (as steps above C) of the chord keys C, Dm, Em, F, G, Am, G7.</summary>
    private static readonly int[][] ChordTones =
    {
        new[] { 0, 4, 7 },
        new[] { 2, 5, 9 },
        new[] { 4, 7, 11 },
        new[] { 5, 9, 0 },
        new[] { 7, 11, 2 },
        new[] { 9, 0, 4 },
        new[] { 7, 11, 2, 5 }
    };

    /// <summary>
    ///     Reads the song's harmony one beat at a time and adds a chord key where it clearly
    ///     matches one of the 7 chords. A chord is strummed when the harmony clearly changes and
    ///     again at the start of each bar; unclear beats let the last chord ring on.
    /// </summary>
    private static List<Note> FindChordsOnChanges(MidiFile midi, IReadOnlyList<int> triggers, int keyOffset)
    {
        var chords = new List<Note>();
        if (midi.TimeDivision is not TicksPerQuarterNoteTimeDivision division) return chords;

        var notes = midi.GetNotes().Where(n => n.Channel != DrumChannel).ToList();
        if (notes.Count == 0) return chords;

        var tempoMap = midi.GetTempoMap();
        long beat = division.TicksPerQuarterNote;
        var end = notes.Max(n => n.EndTime);

        Note? ringing = null;
        int? previous = null;

        for (long start = 0; start < end; start += beat)
        {
            var stop = start + beat;
            var scores = new double[ChordTones.Length];
            double total = 0;
            int? bass = null;
            var lowest = int.MaxValue;

            foreach (var note in notes)
            {
                var overlap = Math.Min(note.EndTime, stop) - Math.Max(note.Time, start);
                if (overlap <= 0) continue;

                var step = Mod(note.NoteNumber - keyOffset, 12);
                total += overlap;
                if (note.NoteNumber < lowest)
                {
                    lowest = note.NoteNumber;
                    bass   = step;
                }

                for (var i = 0; i < ChordTones.Length; i++)
                    scores[i] += ChordTones[i].Contains(step) ? overlap : -0.5 * overlap;
            }

            if (total == 0)
            {
                // Silence: let the chord stop here.
                ringing  = null;
                previous = null;
                continue;
            }

            // A chord whose root is in the bass is the most likely reading.
            for (var i = 0; i < ChordTones.Length; i++)
            {
                if (ChordTones[i][0] == bass)
                    scores[i] += 0.25 * total;
            }

            var best = Array.IndexOf(scores, scores.Max());

            // Keep the current chord while it still fits reasonably well, so broken chords
            // and passing notes don't make it flip back and forth every beat.
            if (previous is { } current && scores[current] >= 0.75 * scores[best])
                best = current;

            var clear = scores[best] >= 0.5 * total;
            var barStart = TimeConverter.ConvertTo<BarBeatTicksTimeSpan>(start, tempoMap) is { Beats: 0, Ticks: 0 };

            if (!clear || (best == previous && !barStart))
            {
                if (ringing is not null) ringing.Length = stop - ringing.Time;
                continue;
            }

            var trigger = Math.Clamp(triggers[best] + keyOffset, 0, 127);
            ringing = new Note((SevenBitNumber) (byte) trigger, beat, start)
            {
                Velocity = (SevenBitNumber) (byte) 80
            };
            chords.Add(ringing);
            previous = best;
        }

        return chords;
    }

    /// <summary>Scores how well the notes sounding between start and stop match each chord.</summary>
    private static (double[] Scores, double Total) ScoreChords(List<Note> notes, long start, long stop, int keyOffset)
    {
        var scores = new double[ChordTones.Length];
        double total = 0;
        int? bass = null;
        var lowest = int.MaxValue;

        foreach (var note in notes)
        {
            var overlap = Math.Min(note.EndTime, stop) - Math.Max(note.Time, start);
            if (overlap <= 0) continue;

            var step = Mod(note.NoteNumber - keyOffset, 12);
            total += overlap;
            if (note.NoteNumber < lowest)
            {
                lowest = note.NoteNumber;
                bass   = step;
            }

            for (var i = 0; i < ChordTones.Length; i++)
                scores[i] += ChordTones[i].Contains(step) ? overlap : -0.5 * overlap;
        }

        // A chord whose root is in the bass is the most likely reading.
        for (var i = 0; i < ChordTones.Length; i++)
        {
            if (ChordTones[i][0] == bass)
                scores[i] += 0.25 * total;
        }

        return (scores, total);
    }

    /// <summary>
    ///     One strum at the start of each bar, with the chord that fits the whole bar best.
    ///     Bars without a clear chord (or silent bars) get no strum.
    /// </summary>
    private static List<Note> FindChordsPerBar(MidiFile midi, IReadOnlyList<int> triggers, int keyOffset)
    {
        var chords = new List<Note>();
        var notes = midi.GetNotes().Where(n => n.Channel != DrumChannel).ToList();
        if (notes.Count == 0) return chords;

        var tempoMap = midi.GetTempoMap();
        var end = notes.Max(n => n.EndTime);

        for (var bar = 0L; ; bar++)
        {
            var start = TimeConverter.ConvertFrom(new BarBeatTicksTimeSpan(bar, 0, 0), tempoMap);
            if (start >= end) break;
            var stop = TimeConverter.ConvertFrom(new BarBeatTicksTimeSpan(bar + 1, 0, 0), tempoMap);

            var (scores, total) = ScoreChords(notes, start, stop, keyOffset);
            if (total == 0) continue;

            var best = Array.IndexOf(scores, scores.Max());
            if (scores[best] < 0.4 * total) continue;

            var trigger = Math.Clamp(triggers[best] + keyOffset, 0, 127);
            chords.Add(new Note((SevenBitNumber) (byte) trigger, stop - start, start)
            {
                Velocity = (SevenBitNumber) (byte) 80
            });
        }

        return chords;
    }

    /// <summary>
    ///     Keeps only the melody: a note is dropped when a higher note is already sounding
    ///     when it starts (or starts at the same moment). The chord keys then carry the harmony.
    /// </summary>
    private static void KeepMelodyOnly(MidiFile midi)
    {
        var notes = midi.GetNotes().Where(n => n.Channel != DrumChannel).OrderBy(n => n.Time).ToList();
        if (midi.TimeDivision is not TicksPerQuarterNoteTimeDivision division) return;

        // Notes within a 32nd note of each other count as starting together.
        var together = Math.Max(1, division.TicksPerQuarterNote / 8);
        var drop = new HashSet<(long Time, int Pitch)>();

        for (var i = 0; i < notes.Count; i++)
        {
            var note = notes[i];
            foreach (var other in notes)
            {
                if (other.Time > note.Time + together) break;
                if (other.NoteNumber <= note.NoteNumber) continue;
                var sounding = other.Time <= note.Time + together && other.EndTime > note.Time + together;
                var sameStart = Math.Abs(other.Time - note.Time) <= together;
                if (sounding || sameStart)
                {
                    drop.Add((note.Time, note.NoteNumber));
                    break;
                }
            }
        }

        foreach (var track in midi.GetTrackChunks())
            track.RemoveNotes(n => n.Channel != DrumChannel && drop.Contains((n.Time, (int) n.NoteNumber)));
    }

    private static int Mod(int value, int modulus) => (value % modulus + modulus) % modulus;

    /// <summary>
    ///     Removes notes that start at the same time and pitch as another note (for example
    ///     two octaves that were folded onto the same key). The longest one is kept, so a
    ///     held key is not released early by its shorter twin.
    /// </summary>
    private static void RemoveDuplicates(MidiFile midi)
    {
        var seen = new Dictionary<(long Time, int Pitch), long>();
        foreach (var note in midi.GetNotes().Where(n => n.Channel != DrumChannel))
        {
            var key = (note.Time, (int) note.NoteNumber);
            seen[key] = seen.TryGetValue(key, out var length) ? Math.Max(length, note.Length) : note.Length;
        }

        var kept = new HashSet<(long, int)>();
        foreach (var track in midi.GetTrackChunks())
        {
            track.RemoveNotes(note =>
            {
                if (note.Channel == DrumChannel) return false;
                var key = (note.Time, (int) note.NoteNumber);
                // Keep exactly one note per key: the first one found with the longest length.
                if (note.Length != seen[key] || kept.Contains(key)) return true;
                kept.Add(key);
                return false;
            });
        }
    }
}
