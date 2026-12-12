using System;
using System.IO;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     Keeps the Windows user name out of what the program shows. Paths inside the user's folder
///     are written as %USERPROFILE%\... (for example in error messages), and with
///     "Hide file locations" on, song rows only show the song's name.
/// </summary>
public static class Privacy
{
    private static readonly string UserFolder =
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd(Path.DirectorySeparatorChar);

    /// <summary>Replaces the user's folder (C:\Users\name) with %USERPROFILE% anywhere in the text.</summary>
    public static string Mask(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (UserFolder.Length == 0) return text;

        text = text.Replace(UserFolder, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase);

        // Also hide the bare user name, e.g. in "C:/Users/name" or a different spelling of the path.
        var name = Path.GetFileName(UserFolder);
        return name.Length < 3 ? text : text.Replace(name, "%USERNAME%", StringComparison.OrdinalIgnoreCase);
    }
}
