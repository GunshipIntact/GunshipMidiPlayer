using System;
using System.Collections.Generic;
using System.Windows.Media;
using Stylet;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     A colour palette for the app. Each palette has a dark and a light version.
///     The last one, "Custom", uses the accent and background colours the user picked.
/// </summary>
public class Palette : PropertyChangedBase
{
    public Palette(string name,
        string darkBackground, string darkCard, string darkAccent,
        string lightBackground, string lightCard, string lightAccent)
    {
        Name            = name;
        DarkBackground  = Parse(darkBackground);
        DarkCard        = Parse(darkCard);
        DarkAccent      = Parse(darkAccent);
        LightBackground = Parse(lightBackground);
        LightCard       = Parse(lightCard);
        LightAccent     = Parse(lightAccent);
    }

    /// <summary>The user's own colours, picked with the colour picker. Starts as a copy of Pyro.
    ///     Declared before <see cref="All" /> so it exists when that list is built.</summary>
    public static Palette Custom { get; } =
        new("Custom", "#231519", "#3A2329", "#FF7F7A", "#F6E6E8", "#FFFFFF", "#C0342F") { IsCustom = true };

    public static List<Palette> All { get; } = new()
    {
        new("Classic", "#1D2024", "#2F343A", "#8AB4F8", "#E9ECEF", "#FFFFFF", "#2F62C4"),
        new("Anemo", "#132120", "#213634", "#5FD3B6", "#E3F1EE", "#FFFFFF", "#11806A"),
        new("Electro", "#1B1626", "#2D253E", "#B48CFF", "#ECE7F6", "#FFFFFF", "#6B3FC9"),
        new("Geo", "#211B12", "#362D20", "#F0B64A", "#F3ECDF", "#FFFFFF", "#9A6A0C"),
        new("Hydro", "#101B29", "#1D2E45", "#5AA9F5", "#E2ECF7", "#FFFFFF", "#1B63B3"),
        new("Pyro", "#231519", "#3A2329", "#FF7F7A", "#F6E6E8", "#FFFFFF", "#C0342F"),
        Custom
    };

    public bool IsCustom { get; private init; }

    /// <summary>Sets the Custom palette's colours. The card colour is worked out from the background.</summary>
    public void SetCustom(Color accent, Color background)
    {
        DarkAccent      = LightAccent = accent;
        DarkBackground  = LightBackground = background;
        DarkCard        = LightCard = Card(background);
        Refresh();
    }

    /// <summary>A slightly lighter (on dark) or darker (on light) shade of the background, for cards.</summary>
    private static Color Card(Color background)
    {
        var light = 0.299 * background.R + 0.587 * background.G + 0.114 * background.B > 140;
        var target = light ? Colors.Black : Colors.White;
        const double amount = 0.1;
        byte Mix(byte from, byte to) => (byte) Math.Round(from + (to - from) * amount);
        return Color.FromRgb(Mix(background.R, target.R), Mix(background.G, target.G), Mix(background.B, target.B));
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public Color DarkAccent { get; private set; }

    public Color DarkBackground { get; private set; }

    public Color DarkCard { get; private set; }

    public Color LightAccent { get; private set; }

    public Color LightBackground { get; private set; }

    public Color LightCard { get; private set; }

    // Brushes used by the swatches in Settings
    public SolidColorBrush DarkBackgroundBrush => new(DarkBackground);

    public SolidColorBrush DarkCardBrush => new(DarkCard);

    public SolidColorBrush DarkAccentBrush => new(DarkAccent);

    public string Name { get; }

    public static Color? TryParse(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
            return null;

        try
        {
            return (Color) ColorConverter.ConvertFromString(hex.Trim());
        }
        catch
        {
            return null;
        }
    }

    private static Color Parse(string hex) => (Color) ColorConverter.ConvertFromString(hex);
}
