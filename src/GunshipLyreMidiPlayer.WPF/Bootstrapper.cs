using System;
using System.Configuration;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Navigation;
using GunshipLyreMidiPlayer.Data;
using GunshipLyreMidiPlayer.Data.Properties;
using GunshipLyreMidiPlayer.WPF.ViewModels;
using Microsoft.EntityFrameworkCore;
using Stylet;
using StyletIoC;
using Wpf.Ui.Mvvm.Contracts;
using Wpf.Ui.Mvvm.Services;

namespace GunshipLyreMidiPlayer.WPF;

public class Bootstrapper : Bootstrapper<MainWindowViewModel>
{
    public Bootstrapper()
    {
        // Before anything reads the settings: keep the library when the program is updated or moved.
        Core.AppData.BringOverOldData();

        // Make Hyperlinks handle themselves
        EventManager.RegisterClassHandler(
            typeof(Hyperlink), Hyperlink.RequestNavigateEvent,
            new RequestNavigateEventHandler((_, e) =>
            {
                var url = e.Uri.ToString();
                Process.Start(new ProcessStartInfo(url)
                {
                    UseShellExecute = true
                });
            })
        );
    }

    protected override void ConfigureIoC(IStyletIoCBuilder builder)
    {
        var path = Core.AppData.Folder;

        builder.Bind<LyreContext>().ToFactory(_ =>
        {
            var source = Path.Combine(path!, Settings.Default.SqliteConnection);

            var options = new DbContextOptionsBuilder<LyreContext>()
                .UseSqlite($"Data Source={source}")
                .Options;

            var db = new LyreContext(options);
            db.Database.EnsureCreated();

            return db;
        });

        builder.Bind<IThemeService>().To<ThemeService>().InSingletonScope();
    }
}