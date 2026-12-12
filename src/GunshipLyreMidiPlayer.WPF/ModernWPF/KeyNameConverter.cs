using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using GunshipLyreMidiPlayer.WPF.ViewModels;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

/// <summary>
///     Shows a song's key offset as a note name, e.g. 5 becomes "F3", and reads a typed
///     note name back, e.g. "C#3", "C♯3" or "Db3".
/// </summary>
public class KeyNameConverter : IValueConverter
{
    private static readonly Regex NotePattern = new(@"^\s*([A-Ga-g])\s*([#♯b♭]?)\s*(-?\d)\s*$");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int key && SettingsPageViewModel.KeyOffsets.TryGetValue(key, out var name)
            ? name.Split(' ')[0]
            : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => TryParse(value as string, out var key) ? key : Binding.DoNothing;

    /// <summary>Reads a note name like "C#3" as a key offset (semitones from C3).</summary>
    public static bool TryParse(string? text, out int key)
    {
        key = 0;
        var match = NotePattern.Match(text ?? string.Empty);
        if (!match.Success) return false;

        var pitch = char.ToUpperInvariant(match.Groups[1].Value[0]) switch
        {
            'C' => 0, 'D' => 2, 'E' => 4, 'F' => 5, 'G' => 7, 'A' => 9, _ => 11
        };
        pitch += match.Groups[2].Value switch
        {
            "#" or "♯" => 1,
            "b" or "♭" => -1,
            _          => 0
        };

        key = (int.Parse(match.Groups[3].Value) - 3) * 12 + pitch;
        return SettingsPageViewModel.KeyOffsets.ContainsKey(key);
    }
}

/// <summary>
///     Makes a text box behave like an editable label: clicking selects the text, Enter saves,
///     Esc cancels, and text that isn't a valid key goes back to the current key.
/// </summary>
public static class EditableKey
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(EditableKey), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(DependencyObject o) => (bool) o.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject o, bool value) => o.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not TextBox box || e.NewValue is not true) return;

        box.GotKeyboardFocus += (_, _) => box.Dispatcher.BeginInvoke(box.SelectAll, DispatcherPriority.Input);
        box.PreviewMouseLeftButtonDown += (_, args) =>
        {
            if (box.IsKeyboardFocusWithin) return;
            box.Focus();
            args.Handled = true;
        };
        box.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Enter)
            {
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
                Refresh(box);
                box.SelectAll();
                args.Handled = true;
            }
            else if (args.Key == Key.Escape)
            {
                Refresh(box);
                Keyboard.ClearFocus();
                args.Handled = true;
            }
        };
        // After the binding saves (or ignores) the text, show the key that's really set.
        box.LostKeyboardFocus += (_, _) => box.Dispatcher.BeginInvoke(() => Refresh(box), DispatcherPriority.Background);
    }

    private static void Refresh(TextBox box) => box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
}
