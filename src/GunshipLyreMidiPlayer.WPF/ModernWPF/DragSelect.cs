using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

/// <summary>What to move where, sent to <see cref="DragSelect.ReorderCommandProperty" />.</summary>
public record ReorderRequest(object Item, int NewIndex);

/// <summary>
///     Lets the user press on a row and drag over other rows to select all of them.
///     Dragging an element with Tag="DragHandle" moves that row up or down instead,
///     by calling ReorderCommand with a <see cref="ReorderRequest" />.
///     Use on a ListBox or ListView with SelectionMode="Extended":
///     <c>modernWpf:DragSelect.IsEnabled="True"</c>
/// </summary>
public static class DragSelect
{
    public static readonly DependencyProperty ReorderCommandProperty = DependencyProperty.RegisterAttached(
        "ReorderCommand", typeof(System.Windows.Input.ICommand), typeof(DragSelect), new(null));

    private static readonly DependencyProperty IsMovingProperty = DependencyProperty.RegisterAttached(
        "IsMoving", typeof(bool), typeof(DragSelect), new(false));

    public static System.Windows.Input.ICommand? GetReorderCommand(DependencyObject o)
        => (System.Windows.Input.ICommand?) o.GetValue(ReorderCommandProperty);

    public static void SetReorderCommand(DependencyObject o, System.Windows.Input.ICommand? value)
        => o.SetValue(ReorderCommandProperty, value);

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(DragSelect), new(false, OnIsEnabledChanged));

    private static readonly DependencyProperty AnchorProperty = DependencyProperty.RegisterAttached(
        "Anchor", typeof(int), typeof(DragSelect), new(-1));

    public static bool GetIsEnabled(DependencyObject o) => (bool) o.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject o, bool value) => o.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox list) return;

        if ((bool) e.NewValue)
        {
            list.PreviewMouseLeftButtonDown += OnDown;
            list.PreviewMouseMove           += OnMove;
            list.PreviewMouseLeftButtonUp   += OnUp;
        }
        else
        {
            list.PreviewMouseLeftButtonDown -= OnDown;
            list.PreviewMouseMove           -= OnMove;
            list.PreviewMouseLeftButtonUp   -= OnUp;
        }
    }

    private static int IndexUnderMouse(ListBox list, MouseEventArgs e)
    {
        var hit = list.InputHitTest(e.GetPosition(list)) as DependencyObject;
        while (hit is not null and not ListBoxItem)
            hit = VisualTreeHelper.GetParent(hit);

        return hit is ListBoxItem item ? list.ItemContainerGenerator.IndexFromContainer(item) : -1;
    }

    private static bool IsOnHandle(MouseEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element is not null and not ListBoxItem)
        {
            if (element is FrameworkElement { Tag: "DragHandle" }) return true;
            element = VisualTreeHelper.GetParent(element);
        }

        return false;
    }

    private static void OnDown(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox) sender;

        if (IsOnHandle(e) && GetReorderCommand(list) is not null)
        {
            list.SetValue(IsMovingProperty, true);
            list.SetValue(AnchorProperty, IndexUnderMouse(list, e));
            list.CaptureMouse();
            e.Handled = true;
            return;
        }

        // Ctrl / Shift clicks keep their normal meaning.
        var anchor = Keyboard.Modifiers == ModifierKeys.None ? IndexUnderMouse(list, e) : -1;
        list.SetValue(AnchorProperty, anchor);
    }

    private static void OnMove(object sender, MouseEventArgs e)
    {
        var list = (ListBox) sender;
        var anchor = (int) list.GetValue(AnchorProperty);
        if (anchor < 0 || e.LeftButton != MouseButtonState.Pressed) return;

        var current = IndexUnderMouse(list, e);
        if (current < 0) return;

        if ((bool) list.GetValue(IsMovingProperty))
        {
            if (current == anchor) return;

            var command = GetReorderCommand(list);
            var request = new ReorderRequest(list.Items[anchor], current);
            if (command?.CanExecute(request) == true)
            {
                command.Execute(request);
                list.SetValue(AnchorProperty, current);
            }

            return;
        }

        var (from, to) = anchor <= current ? (anchor, current) : (current, anchor);
        list.SelectedItems.Clear();
        for (var i = from; i <= to; i++)
            list.SelectedItems.Add(list.Items[i]);
    }

    private static void OnUp(object sender, MouseButtonEventArgs e)
    {
        var list = (ListBox) sender;
        if ((bool) list.GetValue(IsMovingProperty))
        {
            list.SetValue(IsMovingProperty, false);
            list.ReleaseMouseCapture();
        }

        list.SetValue(AnchorProperty, -1);
    }
}
