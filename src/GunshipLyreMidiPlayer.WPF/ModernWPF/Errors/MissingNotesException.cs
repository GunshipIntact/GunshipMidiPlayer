using System;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF.Errors;

public class MissingNotesException : Exception
{
    public MissingNotesException(string message) : base(message) { }
}