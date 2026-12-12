using System;
using System.Collections.Generic;
using System.Linq;
using Melanchall.DryWetMidi.Common;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     Rewrites a song as a simple, clean arrangement for small instruments
///     (Lingering Euphonia, Ukulele, Vintage Lyre), the way a musician would reduce a piano piece:
///     <list type="number">
///         <item>the harmony is read every half bar and named as one of the instrument's 7 chords;</item>
///         <item>the melody (the top line) is kept, moved by whole octaves per phrase so its shape stays intact;</item>
///         <item>a bass note (the chord's root) is played low whenever the chord changes;</item>
///         <item>one chord note fills the middle, or the purple chord key is used if the instrument has one;</item>
///         <item>nothing is played a step (1 or 2 semitones) next to the melody, so no notes rub against each other.</item>
///     </list>
///     All pitches are the song's own MIDI note numbers; a note is played as <c>pitch - keyOffset</c>.
/// </summary>
public static class Arranger
{
    private const int DrumChannel = NoteFitter.DrumChannel;

    /// <summary>The instruments that get the arrangement instead of plain note fitting.</summary>
    public static bool Arranges(Keyboard.Instrument instrument) =>
        instrument is Keyboard.Instrument.LingeringEuphonia or Keyboard.Instrument.Ukulele or Keyboard.Instrument.VintageLyre;

    private record Chord(int Root, int[] Tones);

    private record Segment(long Start, long End, Chord? Chord, bool BarStart);

    public static void Arrange(MidiFile midi, Keyboard.Instrument instrument, int keyOffset, bool useChordKeys)
    {
        if (midi.TimeDivision is not TicksPerQuarterNoteTimeDivision division) return;
        var tpq = division.TicksPerQuarterNote;

        var source = midi.GetNotes().Where(n => n.Channel != DrumChannel).ToList();
        if (source.Count == 0) return;

        // Everything below works in the instrument's own pitches (song pitch - keyOffset).
        var playable = Keyboard.GetSingleNotes(instrument).ToHashSet();
        // The instrument's scale: notes it has in at least two octaves. This leaves out the Vintage
        // Lyre's two extra top keys (Db, Ab), which are colour notes rather than part of its scale.
        var scale = playable.GroupBy(p => Mod(p, 12)).Where(g => g.Count() >= 2).Select(g => g.Key).OrderBy(p => p).ToList();
        if (scale.Count != 7) scale = playable.Select(p => Mod(p, 12)).Distinct().OrderBy(p => p).ToList();
        var chords = BuildChords(scale);
        var low = playable.Min();
        var high = playable.Max();

        var tempoMap = midi.GetTempoMap();
        var end = source.Max(n => n.EndTime);
        var segments = FindHarmony(source, chords, keyOffset, tempoMap, end);

        // ---- Melody ----------------------------------------------------------------
        var melody = TopLine(source, tpq)
            .Select(n => (Time: n.Time, Length: n.Length, Pitch: n.NoteNumber - keyOffset))
            .ToList();

        // The melody sits in the upper part of the instrument; the lower part is for bass and harmony.
        var melodyLow = low + (high - low >= 30 ? 12 : 7);
        var placed = PlaceMelody(melody, playable, scale, melodyLow, high, tpq, segments);

        // ---- Bass, harmony and chord keys -------------------------------------------
        var output = new List<(long Time, long Length, int Pitch, bool ChordKey)>();
        output.AddRange(placed.Select(m => (m.Time, m.Length, m.Pitch, false)));

        var chordKeys = useChordKeys && Keyboard.UsesChords(instrument)
            ? Keyboard.GetNotes(instrument).Skip(Keyboard.ChordRowStart).ToList()
            : null;

        Chord? previous = null, lastStruck = null;
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            if (segment.Chord is not { } chord)
            {
                previous = lastStruck = null;
                continue;
            }

            // Play the bass on a chord change, and again at the start of each bar so it doesn't fade out.
            if (chord == previous && !segment.BarStart) continue;
            previous = chord;

            // Let it ring until the chord changes or the music stops.
            var stop = segment.End;
            for (var j = i + 1; j < segments.Count && segments[j].Chord == chord && !segments[j].BarStart; j++)
                stop = segments[j].End;
            var length = stop - segment.Start;

            var melodyNow = placed.Where(m => m.Time <= segment.Start + tpq / 4 && m.Time + m.Length > segment.Start)
                .Select(m => m.Pitch).DefaultIfEmpty(high + 12).Max();
            var lowestMelody = placed.Where(m => m.Time < stop && m.Time + m.Length > segment.Start)
                .Select(m => m.Pitch).DefaultIfEmpty(high + 12).Min();

            // The purple key is only struck when the chord really changes; it rings on by itself.
            var changed = chord != lastStruck;
            lastStruck = chord;
            if (chordKeys is not null && changed && Array.IndexOf(chords, chord) is var index and >= 0)
            {
                // The purple key plays the whole chord, so only a bass note is added below it.
                output.Add((segment.Start, length, chordKeys[Math.Min(index, chordKeys.Count - 1)], true));
            }

            var bass = Lowest(playable, chord.Root, low);
            if (bass is { } b && lowestMelody - b >= 5)
                output.Add((segment.Start, length, b, false));

            if (chordKeys is null && bass is { } b2)
            {
                // One more chord note between the bass and the melody: the third if it fits, else the fifth.
                foreach (var tone in new[] { chord.Tones[1], chord.Tones[2] })
                {
                    var middle = playable.Where(p => Mod(p, 12) == tone && p > b2 + 2 && p <= melodyNow - 3)
                        .DefaultIfEmpty(-1).Max();
                    if (middle < 0 || Mod(melodyNow, 12) == tone) continue;
                    // Short (one beat), so it doesn't rub against the melody's passing notes later on.
                    var beatLength = Math.Min(length, tpq);
                    if (placed.Any(m => m.Time < segment.Start + beatLength && m.Time + m.Length > segment.Start
                                        && Mod(m.Pitch - middle, 12) is 1 or 2 or 10 or 11))
                        continue;
                    output.Add((segment.Start, beatLength, middle, false));
                    break;
                }
            }
        }

        // ---- Write it back ---------------------------------------------------------
        foreach (var track in midi.GetTrackChunks())
            track.RemoveNotes(n => n.Channel != DrumChannel);

        var notes = output
            .GroupBy(n => (n.Time, n.Pitch))
            .Select(g => g.OrderByDescending(n => n.Length).First())
            .Select(n => new Note((SevenBitNumber) (byte) Math.Clamp(n.Pitch + keyOffset, 0, 127), Math.Max(1, n.Length), n.Time)
            {
                Velocity = (SevenBitNumber) (byte) (n.ChordKey ? 80 : 100)
            })
            .ToList();

        var chunk = new TrackChunk();
        chunk.AddObjects(notes);
        midi.Chunks.Add(chunk);
    }

    /// <summary>The 7 chords of the instrument's scale: a triad on each step (step, step+2, step+4).</summary>
    private static Chord[] BuildChords(IReadOnlyList<int> scale)
    {
        if (scale.Count != 7) scale = new[] { 0, 2, 4, 5, 7, 9, 11 };
        return Enumerable.Range(0, 7)
            .Select(i => new Chord(scale[i], new[] { scale[i], scale[(i + 2) % 7], scale[(i + 4) % 7] }))
            .ToArray();
    }

    /// <summary>Names the chord of every half bar (every bar in 3/4), keeping the last one while it still fits.</summary>
    private static List<Segment> FindHarmony(List<Note> notes, Chord[] chords, int keyOffset, TempoMap tempoMap, long end)
    {
        var segments = new List<Segment>();
        Chord? previous = null;

        for (var bar = 0L; ; bar++)
        {
            var start = TimeConverter.ConvertFrom(new BarBeatTicksTimeSpan(bar, 0, 0), tempoMap);
            if (start >= end) break;
            var barEnd = TimeConverter.ConvertFrom(new BarBeatTicksTimeSpan(bar + 1, 0, 0), tempoMap);
            var beats = tempoMap.GetTimeSignatureAtTime(new MidiTimeSpan(start)).Numerator;

            var cuts = beats % 2 == 0 && beats >= 4
                ? new[] { start, TimeConverter.ConvertFrom(new BarBeatTicksTimeSpan(bar, beats / 2, 0), tempoMap), barEnd }
                : new[] { start, barEnd };

            for (var c = 0; c + 1 < cuts.Length; c++)
            {
                var chord = BestChord(notes, chords, keyOffset, cuts[c], cuts[c + 1], previous);
                segments.Add(new(cuts[c], cuts[c + 1], chord, c == 0));
                previous = chord ?? previous;
            }
        }

        return segments;
    }

    private static Chord? BestChord(List<Note> notes, Chord[] chords, int keyOffset, long start, long stop, Chord? previous)
    {
        var scores = new double[chords.Length];
        double total = 0;
        var lowest = int.MaxValue;
        var bass = -1;

        foreach (var note in notes)
        {
            var overlap = Math.Min(note.EndTime, stop) - Math.Max(note.Time, start);
            if (overlap <= 0) continue;

            // Notes struck in this half bar count fully; notes still ringing from before count less.
            var weight = note.Time >= start ? overlap : overlap * 0.5;
            var step = Mod(note.NoteNumber - keyOffset, 12);
            total += weight;
            if (note.NoteNumber < lowest)
            {
                lowest = note.NoteNumber;
                bass   = step;
            }

            for (var i = 0; i < chords.Length; i++)
                scores[i] += chords[i].Tones.Contains(step) ? weight : -0.6 * weight;
        }

        if (total == 0) return null;

        for (var i = 0; i < chords.Length; i++)
        {
            if (chords[i].Root == bass) scores[i] += 0.35 * total;
        }

        var best = Array.IndexOf(scores, scores.Max());
        if (previous is not null && Array.IndexOf(chords, previous) is var p and >= 0 && scores[p] >= 0.85 * scores[best])
            best = p;

        return scores[best] > 0.2 * total ? chords[best] : previous;
    }

    /// <summary>
    ///     The top line of the music: a note is left out when a higher note is already sounding
    ///     as it starts, or starts with it.
    /// </summary>
    private static List<Note> TopLine(List<Note> notes, long tpq)
    {
        var sorted = notes.OrderBy(n => n.Time).ThenByDescending(n => n.NoteNumber).ToList();
        var together = Math.Max(1, tpq / 8);
        var top = new List<Note>();

        foreach (var note in sorted)
        {
            var covered = sorted.Any(o => o.NoteNumber > note.NoteNumber
                && o.Time <= note.Time + together && o.EndTime > note.Time + together);
            if (covered) continue;

            // A new melody note cuts off the one before it, so the line never overlaps itself.
            if (top.Count > 0 && top[^1].EndTime > note.Time && top[^1].Time < note.Time)
                top[^1].Length = note.Time - top[^1].Time;
            if (top.Count > 0 && Math.Abs(top[^1].Time - note.Time) <= together) continue;

            top.Add((Note) note.Clone());
        }

        // Very short grace notes make a tiny instrument sound busy; drop anything under a 32nd note.
        return top.Where(n => n.Length >= tpq / 8).ToList();
    }

    /// <summary>
    ///     Moves the melody by whole octaves, one phrase at a time, so as many notes as possible land
    ///     between <paramref name="low" /> and <paramref name="high" /> without breaking its shape.
    ///     Notes outside the instrument's scale are moved to the nearest note of the current chord.
    /// </summary>
    private static List<(long Time, long Length, int Pitch)> PlaceMelody(
        List<(long Time, long Length, int Pitch)> melody, ISet<int> playable, List<int> scale,
        int low, int high, long tpq, List<Segment> segments)
    {
        var result = new List<(long, long, int)>();
        if (melody.Count == 0) return result;

        // Phrases are split at rests of a beat or more.
        var phrases = new List<List<(long Time, long Length, int Pitch)>> { new() };
        for (var i = 0; i < melody.Count; i++)
        {
            if (i > 0 && melody[i].Time - (melody[i - 1].Time + melody[i - 1].Length) >= tpq)
                phrases.Add(new());
            phrases[^1].Add(melody[i]);
        }

        int Fits(IEnumerable<int> pitches, int shift) => pitches.Count(p => p + shift >= low && p + shift <= high);

        var all = melody.Select(m => m.Pitch).ToList();
        var shifts = Enumerable.Range(-5, 11).Select(o => o * 12).ToList();
        var global = shifts.OrderByDescending(s => Fits(all, s)).ThenBy(Math.Abs).First();

        foreach (var phrase in phrases)
        {
            var pitches = phrase.Select(n => n.Pitch).ToList();
            var shift = new[] { global, global - 12, global + 12 }
                .OrderByDescending(s => Fits(pitches, s))
                .ThenBy(s => Math.Abs(s - global))
                .First();

            foreach (var (time, length, pitch) in phrase)
            {
                var p = pitch + shift;
                while (p > high) p -= 12;
                while (p < low && p + 12 <= high) p += 12;

                if (!playable.Contains(p))
                {
                    // Not in the instrument's scale: use the nearest note of the chord playing now.
                    var chord = segments.LastOrDefault(s => s.Start <= time)?.Chord;
                    var near = playable
                        .Where(q => Math.Abs(q - p) <= 2 && (chord is null || chord.Tones.Contains(Mod(q, 12))))
                        .OrderBy(q => Math.Abs(q - p)).ThenByDescending(q => q)
                        .Cast<int?>().FirstOrDefault()
                        ?? playable.OrderBy(q => Math.Abs(q - p)).First();
                    p = near;
                }

                // The same key pressed again within a 16th note sounds like a stutter on these instruments.
                if (result.Count > 0 && result[^1].Item3 == p && time - result[^1].Item1 < tpq / 4) continue;
                result.Add((time, length, p));
            }
        }

        return result;
    }

    /// <summary>The lowest key at or above <paramref name="from" /> whose note is the chord's root.</summary>
    private static int? Lowest(ISet<int> playable, int pitchClass, int from)
        => playable.Where(p => p >= from && Mod(p, 12) == pitchClass).OrderBy(p => p).Cast<int?>().FirstOrDefault();

    private static int Mod(int value, int modulus) => (value % modulus + modulus) % modulus;
}
