using System.Collections.Generic;

namespace GunshipLyreMidiPlayer.WPF.ModernWPF.Theme;

public class AppThemes : List<AppTheme>
{
    public AppThemes()
    {
        Add(AppTheme.Light);
        Add(AppTheme.Dark);
        Add(AppTheme.Default);
    }
}