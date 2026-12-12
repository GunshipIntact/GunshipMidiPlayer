using System.Windows.Controls;
using GunshipLyreMidiPlayer.WPF.ModernWPF.Animation;
using GunshipLyreMidiPlayer.WPF.ModernWPF.Animation.Transitions;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF;

public class AnimatedContentControl : ContentControl
{
    private static readonly Transition Transition = new EntranceTransition();

    protected override void OnContentChanged(object? oldContent, object? newContent)
    {
        if (oldContent != null)
        {
            var exit = Transition.GetExitAnimation(oldContent, false);
            exit?.Begin();
        }

        if (newContent != null)
        {
            var enter = Transition.GetEnterAnimation(newContent, false);
            enter?.Begin();
        }

        base.OnContentChanged(oldContent, newContent);
    }
}
