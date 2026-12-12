using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

/// <summary>
///     Fades an element in whenever the bound value changes, for example
///     <c>modernWpf:Fade.On="{Binding SelectedPlaylist}"</c> fades the page in when another playlist is opened.
/// </summary>
public static class Fade
{
    public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached(
        "On", typeof(object), typeof(Fade), new(null, OnChanged));

    public static object? GetOn(DependencyObject o) => o.GetValue(OnProperty);

    public static void SetOn(DependencyObject o, object? value) => o.SetValue(OnProperty, value);

    private static void OnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element || !element.IsLoaded) return;

        var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        element.BeginAnimation(UIElement.OpacityProperty, fade);
    }
}
