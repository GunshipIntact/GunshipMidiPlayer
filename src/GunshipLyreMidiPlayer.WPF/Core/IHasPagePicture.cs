namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>A page with its own banner picture, changed from the Customize panel.</summary>
public interface IHasPagePicture
{
    void ChangePicture();

    void RemovePicture();
}
