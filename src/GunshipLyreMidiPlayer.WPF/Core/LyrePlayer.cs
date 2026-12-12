using System;
using System.Collections.Generic;
using System.Linq;
using GunshipLyreMidiPlayer.Data.Entities;
using WindowsInput;
using WindowsInput.Native;
using static GunshipLyreMidiPlayer.WPF.Core.Keyboard;

namespace GunshipLyreMidiPlayer.WPF.Core;

public static class LyrePlayer
{
    private static readonly IInputSimulator Input = new InputSimulator();

    public static int TransposeNote(
        Instrument instrument, ref int noteId,
        Transpose direction = Transpose.Ignore)
    {
        if (direction is Transpose.Ignore) return noteId;
        // Chord keys are only pressed by the chords NoteFitter adds; never snap a stray
        // note onto one, so only single notes are used below.
        if (GetPlayableNotes(instrument).Contains(noteId)) return noteId;
        var notes = GetSingleNotes(instrument);
        // Not every instrument lists its notes in ascending order (chord instruments list
        // their chord row last), so use the real lowest and highest notes.
        var lowest = notes.Min();
        var highest = notes.Max();
        while (true)
        {
            if (notes.Contains(noteId))
                return noteId;

            // With "Play notes outside the range" off, notes beyond the keys are skipped.
            if (!PlayOutOfRange && (noteId < lowest || noteId > highest))
                return noteId;

            if (noteId < lowest)
                noteId += 12;
            else if (noteId > highest)
                noteId -= 12;
            else
            {
                return direction switch
                {
                    Transpose.Up   => ++noteId,
                    Transpose.Down => --noteId,
                    _              => noteId
                };
            }
        }
    }

    public static void NoteDown(int noteId, Layout layout, Instrument instrument)
        => InteractNote(noteId, layout, instrument, Input.Keyboard.KeyDown);

    public static void NoteUp(int noteId, Layout layout, Instrument instrument)
        => InteractNote(noteId, layout, instrument, Input.Keyboard.KeyUp);

    public static void PlayNote(int noteId, Layout layout, Instrument instrument)
        => InteractNote(noteId, layout, instrument, Input.Keyboard.KeyPress);

    public static bool TryGetKey(Layout layout, Instrument instrument, int noteId, out VirtualKeyCode key)
    {
        var keys = GetLayout(layout);
        var notes = GetNotes(instrument);
        if (!TryGetKey(keys, notes, noteId, out key)) return false;

        // The chord row and flat keys can be turned off in Settings.
        return IsKeyAllowed(instrument, notes.IndexOf(noteId), noteId);
    }

    private static bool TryGetKey(
        this IEnumerable<VirtualKeyCode> keys, IList<int> notes,
        int noteId, out VirtualKeyCode key)
    {
        var keyIndex = noteId == Unused ? -1 : notes.IndexOf(noteId);
        key = keys.ElementAtOrDefault(keyIndex);

        return keyIndex != -1;
    }

    private static void InteractNote(
        int noteId, Layout layout, Instrument instrument,
        Func<VirtualKeyCode, IKeyboardSimulator> action)
    {
        if (TryGetKey(layout, instrument, noteId, out var key))
            action.Invoke(key);
    }
}