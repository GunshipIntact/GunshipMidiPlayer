using System;
using System.Configuration;
using System.IO;
using System.Linq;

namespace GunshipMidiPlayer.WPF.Core;

/// <summary>
///     Where the song library, playlists and looks are saved: %LocalAppData%\GunshipMidiPlayer.
///     Windows' own settings folder changes with every version and with where the exe is, so
///     without this, updating or moving the program would start with an empty library.
/// </summary>
public static class AppData
{
    // Windows' settings folders: the two old exe names and the current one (a moved exe gets a new folder).
    private static readonly string[] OldFolderPatterns = { "GenshinLyreMidiPlayer*", "GunshipLyreMidiPlayer*", "GunshipMidiPlayer*" };

    // The settings section is named after the code's namespace, which was renamed twice.
    private static readonly string[] OldSettingsSections =
    {
        "GenshinLyreMidiPlayer.Data.Properties.Settings",
        "GunshipLyreMidiPlayer.Data.Properties.Settings"
    };

    private const string SettingsSection = "GunshipMidiPlayer.Data.Properties.Settings";

    private static readonly string LocalAppData =
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public static string Folder { get; } = Directory.CreateDirectory(
        Path.Combine(LocalAppData, "GunshipMidiPlayer")).FullName;

    /// <summary>
    ///     On the first start of a new version or a moved exe, brings over the library and
    ///     settings from the newest older copy. Runs before the settings are read.
    /// </summary>
    public static void BringOverOldData()
    {
        try
        {
            // Windows' folders look like %LocalAppData%\GunshipMidiPlayer\<exe>_Url_<hash>\<version>.
            var oldFolders = OldFolderPatterns
                .SelectMany(p => Directory.GetDirectories(LocalAppData, p))
                .SelectMany(d => Directory.GetDirectories(d, "*", SearchOption.AllDirectories))
                .ToList();

            // Library, playlists and looks: from the folder with the newest library.
            if (!File.Exists(Path.Combine(Folder, "history.db")))
            {
                var newest = oldFolders
                    .Where(f => File.Exists(Path.Combine(f, "history.db")))
                    .OrderByDescending(f => File.GetLastWriteTimeUtc(Path.Combine(f, "history.db")))
                    .FirstOrDefault();

                if (newest is not null)
                {
                    foreach (var file in Directory.GetFiles(newest)
                        .Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                            || Path.GetFileName(f).StartsWith("history.db", StringComparison.OrdinalIgnoreCase)))
                        File.Copy(file, Path.Combine(Folder, Path.GetFileName(file)), false);
                }
            }

            // Settings: Windows keeps them per version and exe location, so copy the newest ones.
            var config = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
            if (!File.Exists(config))
            {
                var newestConfig = oldFolders
                    .Select(f => Path.Combine(f, "user.config"))
                    .Where(File.Exists)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();

                if (newestConfig is not null)
                {
                    var text = OldSettingsSections.Aggregate(File.ReadAllText(newestConfig),
                        (current, old) => current.Replace(old, SettingsSection));
                    Directory.CreateDirectory(Path.GetDirectoryName(config)!);
                    File.WriteAllText(config, text);
                }
            }
        }
        catch (Exception)
        {
            // Not finding old data must never stop the program from starting.
        }
    }
}
