using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GunshipLyreMidiPlayer.WPF.Core;
using JetBrains.Annotations;
using ModernWpf.Controls;
using Stylet;
using StyletIoC;

namespace GunshipLyreMidiPlayer.WPF.ViewModels;

/// <summary>
///     A colour picker laid out like Microsoft Office's "Colors" window:
///     a Standard tab with ready-made colours, and a Custom tab with a colour field,
///     a brightness slider, Red/Green/Blue boxes and a hex box. "New" and "Current" are shown side by side.
/// </summary>
public class ColorPickerViewModel : Screen
{
    private bool _updating;

    public ColorPickerViewModel(Color current)
    {
        Current = current;
        SetColour(current);
    }

    public Color Current { get; }

    public SolidColorBrush CurrentBrush => new(Current);

    /// <summary>The colour that OK will return.</summary>
    public Color Colour { get; private set; }

    public SolidColorBrush NewBrush => new(Colour);

    // HSL, the way Office's Custom tab works: the field picks hue (left-right) and
    // saturation (top-bottom), the slider picks brightness.
    public double Hue { get; private set; }

    public double Saturation { get; private set; }

    public double Lightness { get; set; }

    public double Red { get; set; }

    public double Green { get; set; }

    public double Blue { get; set; }

    public string Hex { get; set; } = string.Empty;

    /// <summary>Where the little ring sits on the colour field (field is 240 x 160).</summary>
    public double MarkerX => Hue / 360 * FieldWidth - 6;

    public double MarkerY => (1 - Saturation) * FieldHeight - 6;

    public const double FieldWidth = 240;

    public const double FieldHeight = 160;

    /// <summary>The slider's gradient: black, the picked hue and saturation, white.</summary>
    public LinearGradientBrush LightnessBrush => new(new GradientStopCollection
    {
        new(Colors.White, 0),
        new(FromHsl(Hue, Saturation, 0.5), 0.5),
        new(Colors.Black, 1)
    }, 90);

    /// <summary>The Standard tab's rows of colours.</summary>
    public static List<SwatchRow> Rows { get; } = BuildRows();

    private ContentDialog? _dialog;

    private bool _wantsPipette;

    /// <summary>Shows the picker. Returns the picked colour, or null if cancelled.</summary>
    public static async Task<Color?> Pick(IContainer ioc, string title, Color current)
    {
        var model = new ColorPickerViewModel(current);
        var view  = ioc.Get<IViewManager>().CreateAndBindViewForModelIfNecessary(model);

        while (true)
        {
            var dialog = new ContentDialog
            {
                Title             = title,
                Content           = view,
                PrimaryButtonText = "OK",
                CloseButtonText   = "Cancel",
                DefaultButton     = ContentDialogButton.Primary
            };

            model._dialog = dialog;
            var result = await dialog.ShowAsync();
            dialog.Content = null; // so the same view can go into the next dialog
            model._dialog  = null;

            if (result == ContentDialogResult.Primary) return model.Colour;
            if (!model._wantsPipette) return null;

            // Pipette: the picker steps aside, the user clicks anywhere in the window,
            // then the picker comes back with that colour.
            model._wantsPipette = false;
            if (await Eyedropper.PickAsync() is { } picked)
                model.SetColour(picked);
        }
    }

    /// <summary>The pipette button: pick the colour of any pixel in the program's window.</summary>
    [UsedImplicitly]
    public void StartPipette()
    {
        _wantsPipette = true;
        _dialog?.Hide();
    }

    [UsedImplicitly]
    public void PickSwatch(Color colour) => SetColour(colour);

    [UsedImplicitly]
    public void FieldDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not IInputElement field) return;
        field.CaptureMouse();
        PickFromField(e.GetPosition(field));
    }

    [UsedImplicitly]
    public void FieldMove(object sender, MouseEventArgs e)
    {
        if (sender is not IInputElement field || e.LeftButton != MouseButtonState.Pressed) return;
        PickFromField(e.GetPosition(field));
    }

    [UsedImplicitly]
    public void FieldUp(object sender, MouseButtonEventArgs e) => (sender as IInputElement)?.ReleaseMouseCapture();

    private void PickFromField(Point point)
    {
        Hue        = Math.Clamp(point.X / FieldWidth, 0, 1) * 360;
        Saturation = 1 - Math.Clamp(point.Y / FieldHeight, 0, 1);
        // Picking on the field at full black or white would show nothing; start from the middle.
        if (Lightness is <= 0.02 or >= 0.98)
        {
            _updating = true;
            Lightness = 0.5;
            _updating = false;
        }

        FromHslChanged();
    }

    [UsedImplicitly]
    private void OnLightnessChanged()
    {
        if (!_updating) FromHslChanged();
    }

    [UsedImplicitly]
    private void OnRedChanged() => FromRgbChanged();

    [UsedImplicitly]
    private void OnGreenChanged() => FromRgbChanged();

    [UsedImplicitly]
    private void OnBlueChanged() => FromRgbChanged();

    [UsedImplicitly]
    private void OnHexChanged()
    {
        if (_updating) return;
        var text = Hex.Trim();
        if (!text.StartsWith('#')) text = "#" + text;
        if (text.Length == 7 && Palette.TryParse(text) is { } colour) SetColour(colour, keepHex: true);
    }

    private void FromHslChanged()
    {
        if (_updating) return;
        Show(FromHsl(Hue, Saturation, Lightness), updateHsl: false);
    }

    private void FromRgbChanged()
    {
        if (_updating) return;
        static byte Byte(double v) => (byte) Math.Clamp(double.IsNaN(v) ? 0 : Math.Round(v), 0, 255);
        SetColour(Color.FromRgb(Byte(Red), Byte(Green), Byte(Blue)));
    }

    private void SetColour(Color colour, bool keepHex = false) => Show(colour, updateHsl: true, keepHex);

    private void Show(Color colour, bool updateHsl, bool keepHex = false)
    {
        _updating = true;
        try
        {
            Colour = colour;
            Red    = colour.R;
            Green  = colour.G;
            Blue   = colour.B;
            if (!keepHex) Hex = Palette.ToHex(colour);

            if (updateHsl)
            {
                var (h, s, l) = ToHsl(colour);
                // Greys have no hue; keep the ring where it was.
                if (s > 0) Hue = h;
                Saturation = s;
                Lightness  = l;
            }
        }
        finally
        {
            _updating = false;
        }

        NotifyOfPropertyChange(() => NewBrush);
        NotifyOfPropertyChange(() => MarkerX);
        NotifyOfPropertyChange(() => MarkerY);
        NotifyOfPropertyChange(() => LightnessBrush);
    }

    public static Color FromHsl(double h, double s, double l)
    {
        double Channel(double n)
        {
            var k = (n + h / 30) % 12;
            var a = s * Math.Min(l, 1 - l);
            return l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1));
        }

        static byte B(double v) => (byte) Math.Round(Math.Clamp(v, 0, 1) * 255);
        return Color.FromRgb(B(Channel(0)), B(Channel(8)), B(Channel(4)));
    }

    public static (double H, double S, double L) ToHsl(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        var d = max - min;
        if (d == 0) return (0, 0, l);

        var s = d / (1 - Math.Abs(2 * l - 1));
        double h;
        if (max == r) h = (g - b) / d % 6;
        else if (max == g) h = (b - r) / d + 2;
        else h = (r - g) / d + 4;
        h *= 60;
        if (h < 0) h += 360;
        return (h, Math.Clamp(s, 0, 1), l);
    }

    private static List<SwatchRow> BuildRows()
    {
        // Office's theme colours, each with lighter and darker versions below it.
        var theme = new[]
        {
            "#FFFFFF", "#000000", "#E7E6E6", "#44546A", "#4472C4",
            "#ED7D31", "#A5A5A5", "#FFC000", "#5B9BD5", "#70AD47"
        }.Select(h => (Color) ColorConverter.ConvertFromString(h)).ToList();

        static Color Mix(Color from, Color to, double amount)
        {
            byte M(byte a, byte b) => (byte) Math.Round(a + (b - a) * amount);
            return Color.FromRgb(M(from.R, to.R), M(from.G, to.G), M(from.B, to.B));
        }

        var rows = new List<SwatchRow> { new("Theme colours", theme) };
        // Office's tints: 80/60/40 % lighter, then 25/50 % darker. White only gets darker
        // and black only gets lighter.
        var steps = new (double Amount, bool Lighter)[] { (0.8, true), (0.6, true), (0.4, true), (0.25, false), (0.5, false) };
        double[] whiteDarker = { 0.05, 0.15, 0.25, 0.35, 0.5 };
        double[] blackLighter = { 0.5, 0.35, 0.25, 0.15, 0.05 };
        for (var row = 0; row < steps.Length; row++)
        {
            var (amount, lighter) = steps[row];
            var r = row;
            rows.Add(new(null, theme.Select((c, i) => i switch
            {
                0 => Mix(c, Colors.Black, whiteDarker[r]),
                1 => Mix(c, Colors.White, blackLighter[r]),
                _ => lighter ? Mix(c, Colors.White, amount) : Mix(c, Colors.Black, amount)
            }).ToList()));
        }

        rows.Add(new("Standard colours", new[]
        {
            "#C00000", "#FF0000", "#FFC000", "#FFFF00", "#92D050",
            "#00B050", "#00B0F0", "#0070C0", "#002060", "#7030A0"
        }.Select(h => (Color) ColorConverter.ConvertFromString(h)).ToList()));

        rows.Add(new("Element colours", new[]
        {
            "#74C2A8", "#FAB632", "#AF8EC1", "#A5C83B", "#4CC2F1", "#EF7938", "#9FD6E3"
        }.Select(h => (Color) ColorConverter.ConvertFromString(h)).ToList()));

        return rows;
    }
}

/// <summary>One row of colour squares in the picker's Standard tab, with an optional heading above it.</summary>
public record SwatchRow(string? Title, List<Color> Colours)
{
    public bool HasTitle => Title is not null;
}
