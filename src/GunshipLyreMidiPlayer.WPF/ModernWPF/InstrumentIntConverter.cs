using System;
using System.Globalization;
using System.Windows.Data;
using GunshipLyreMidiPlayer.WPF.Core;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

/// <summary>Converts a song's saved instrument number to the Instrument value a ComboBox shows, and back.</summary>
public class InstrumentIntConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int i ? (Keyboard.Instrument) i : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Keyboard.Instrument instrument ? (int) instrument : null;
}
