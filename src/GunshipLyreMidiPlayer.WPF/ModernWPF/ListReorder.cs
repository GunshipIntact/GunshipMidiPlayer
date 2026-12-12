using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

/// <summary>
///     Lets the user drag any row of a ListBox up or down to move it. A plain click still selects
///     the row; moving starts only once the mouse has travelled a few pixels with the button held.
///     The move itself is done by <c>Command</c>, which gets a <see cref="ReorderRequest" />.
///     Use: <c>modernWpf:ListReorder.Command="{Binding ...}"</c>
/// </summary>
public static class ListReorder
{
    public static readonly DependencyProperty CommandProperty = DependencyProperty.RegisterAttached(
        "Command", typeof(ICommand), typeof(ListReorder), new(null, OnCommandChanged));

    private static readonly DependencyProperty StartProperty = DependencyProperty.RegisterAttached(
        "Start", typeof(Point?), typeof(ListReorder), new(null));

    private static readonly DependencyProperty IndexProperty = DependencyProperty.RegisterAttached(
        "Index", typeof(int), typeof(ListReorder), new(-1));

    private static readonly DependencyProperty IsMovingProperty = DependencyProperty.RegisterAttached(
        "IsMoving", typeof(bool), typeof(ListReorder), new(false));

    public static ICommand? GetCommand(DependencyObject o) => (ICommand?) o.GetValue(CommandProperty);

    public static void SetCommand(DependencyObject o, ICommand? value) => o.SetValue(CommandProperty, value);

    private static void OnCommandChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list) return;

        list.PreviewMouseLeftButtonDown -= OnDown;
        list.PreviewMouseMove           -= OnMove;
        list.PreviewMouseLeftButtonUp   -= OnUp;
        list.LostMouseCapture           -= OnLostCapture;

        if (e.NewValue is null) return;

        list.PreviewMouseLeftButtonDown += OnDown;
        list.PreviewMouseMove           += OnMove;
        list.PreviewMouseLeftButtonUp   += OnUp;
        list.LostMouseCapture           += OnLostCapture;
    }

    private static int IndexUnderMouse(ListBox list, MouseEventArgs e)
    {
        var hit = list.InputHitTest(e.GetPosition(list)) as DependencyObject;
        while (hit is not null and not ListBoxItem)
            hit = VisualTreeHelper.GetParent(hit);

        return hit is ListBoxItem item ? list.ItemContainerGenerator.IndexFromContainer(item) : -1;
    }

    private static void OnDown(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox) sender;
        list.SetValue(StartProperty, e.GetPosition(list));
        list.SetValue(IndexProperty, IndexUnderMouse(list, e));
    }

    private static void OnMove(object sender, MouseEventArgs e)
    {
        var list = (ListBox) sender;
        var index = (int) list.GetValue(IndexProperty);
        if (index < 0 || e.LeftButton != MouseButtonState.Pressed) return;

        if (!(bool) list.GetValue(IsMovingProperty))
        {
            if (list.GetValue(StartProperty) is not Point start) return;
            var moved = e.GetPosition(list) - start;
            if (System.Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            list.SetValue(IsMovingProperty, true);
            list.CaptureMouse();
            list.Cursor = Cursors.SizeNS;
        }

        var current = IndexUnderMouse(list, e);
        if (current < 0 || current == index) return;

        var command = GetCommand(list);
        var request = new ReorderRequest(list.Items[index], current);
        if (command?.CanExecute(request) != true) return;

        command.Execute(request);
        list.SetValue(IndexProperty, current);
    }

    private static void OnUp(object sender, MouseButtonEventArgs e) => Stop((ListBox) sender);

    private static void OnLostCapture(object sender, MouseEventArgs e) => Stop((ListBox) sender);

    private static void Stop(ListBox list)
    {
        list.SetValue(StartProperty, null);
        list.SetValue(IndexProperty, -1);
        if (!(bool) list.GetValue(IsMovingProperty)) return;

        list.SetValue(IsMovingProperty, false);
        list.ClearValue(FrameworkElement.CursorProperty);
        if (list.IsMouseCaptured) list.ReleaseMouseCapture();
    }
}
