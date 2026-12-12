using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GunshipLyreMidiPlayer.Data.Properties;
using Microsoft.Win32;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     The banner picture of each page (Player, Sheet, Settings, and each playlist),
///     saved in Settings as a small JSON map of page name to image path.
/// </summary>
public static class PageImages
{
    private static Dictionary<string, string>? _paths;

    private static Dictionary<string, string> Paths
    {
        get
        {
            if (_paths is not null) return _paths;
            try
            {
                _paths = JsonSerializer.Deserialize<Dictionary<string, string>>(Settings.Default.PageImages);
            }
            catch (Exception)
            {
                // Empty or broken setting
            }

            return _paths ??= new();
        }
    }

    public static ImageSource? Get(string page)
        => Paths.TryGetValue(page, out var path) ? Load(path) : null;

    /// <summary>Asks the user for a picture for the page. Returns the new picture, or null if cancelled.</summary>
    public static ImageSource? Choose(string page)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true)
            return null;

        Paths[page] = dialog.FileName;
        Save();
        return Load(dialog.FileName);
    }

    public static void Remove(string page)
    {
        if (Paths.Remove(page)) Save();
    }

    public static void Rename(string oldPage, string newPage)
    {
        if (!Paths.Remove(oldPage, out var path)) return;
        Paths[newPage] = path;
        Save();
    }

    public static ImageSource? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.UriSource   = new(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static void Save()
    {
        Settings.Default.PageImages = JsonSerializer.Serialize(Paths);
        Settings.Default.Save();
    }
}
