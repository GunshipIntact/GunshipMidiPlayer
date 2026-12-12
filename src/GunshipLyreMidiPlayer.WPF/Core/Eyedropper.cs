using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     The colour picker's pipette: takes a picture of the program's window, then the next click
///     anywhere in the window returns the colour of that pixel. A small swatch follows the mouse.
///     Esc, a right click or switching to another app cancels.
/// </summary>
public static class Eyedropper
{
    public static async Task<Color?> PickAsync()
    {
        var window = Application.Current.MainWindow;
        if (window is null) return null;

        // Let the colour picker finish closing so it isn't in the picture.
        await Task.Delay(300);

        var dpi    = VisualTreeHelper.GetDpi(window);
        var width  = Math.Max(1, (int) Math.Ceiling(window.ActualWidth * dpi.DpiScaleX));
        var height = Math.Max(1, (int) Math.Ceiling(window.ActualHeight * dpi.DpiScaleY));

        var shot = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        shot.Render(window);

        Color? ColourAt(Point p)
        {
            var x = (int) (p.X * dpi.DpiScaleX);
            var y = (int) (p.Y * dpi.DpiScaleY);
            if (x < 0 || y < 0 || x >= width || y >= height) return null;

            var pixel = new byte[4];
            shot.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);

            // The picture stores colours pre-multiplied by their transparency; undo that.
            var a = pixel[3];
            if (a == 0) return null;
            byte Un(byte c) => (byte) Math.Min(255, c * 255 / a);
            return Color.FromRgb(Un(pixel[2]), Un(pixel[1]), Un(pixel[0]));
        }

        var swatch = new Border
        {
            Width           = 28,
            Height          = 28,
            CornerRadius    = new CornerRadius(14),
            BorderBrush     = Brushes.White,
            BorderThickness = new Thickness(2),
            Background      = Brushes.Transparent
        };
        var hex = new TextBlock { Foreground = Brushes.White, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var tip = new Border
        {
            Background   = new SolidColorBrush(Color.FromArgb(0xE0, 0x20, 0x20, 0x20)),
            CornerRadius = new CornerRadius(6),
            Padding      = new Thickness(6),
            Child        = new StackPanel { Orientation = Orientation.Horizontal, Children = { swatch, hex } }
        };
        var popup = new Popup
        {
            Child              = tip,
            PlacementTarget    = window,
            Placement          = PlacementMode.Relative,
            AllowsTransparency = true,
            IsHitTestVisible   = false
        };
        hex.Text = "Click a colour (Esc cancels)";

        var done = new TaskCompletionSource<Color?>();

        void Move(object s, MouseEventArgs e)
        {
            var p = e.GetPosition(window);
            popup.HorizontalOffset = p.X + 18;
            popup.VerticalOffset   = p.Y + 18;
            if (ColourAt(p) is { } c)
            {
                swatch.Background = new SolidColorBrush(c);
                hex.Text          = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
            }

            e.Handled = true;
        }

        void Down(object s, MouseButtonEventArgs e)
        {
            e.Handled = true;
            done.TrySetResult(e.ChangedButton == MouseButton.Left ? ColourAt(e.GetPosition(window)) : null);
        }

        void Swallow(object s, MouseButtonEventArgs e) => e.Handled = true;

        void Key(object s, KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Escape) return;
            e.Handled = true;
            done.TrySetResult(null);
        }

        void Deactivated(object? s, EventArgs e) => done.TrySetResult(null);

        window.PreviewMouseMove  += Move;
        window.PreviewMouseDown  += Down;
        window.PreviewMouseUp    += Swallow;
        window.PreviewKeyDown    += Key;
        window.Deactivated       += Deactivated;
        Mouse.OverrideCursor     =  Cursors.Cross;
        popup.IsOpen             =  true;

        try
        {
            return await done.Task;
        }
        finally
        {
            popup.IsOpen          =  false;
            Mouse.OverrideCursor  =  null;
            window.PreviewMouseMove -= Move;
            window.PreviewMouseDown -= Down;
            window.Deactivated      -= Deactivated;
            window.PreviewKeyDown   -= Key;

            // Swallow the release of the picking click too, then stop.
            await Task.Delay(200);
            window.PreviewMouseUp -= Swallow;
        }
    }
}
