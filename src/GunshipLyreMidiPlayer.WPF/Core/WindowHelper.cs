using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using GunshipLyreMidiPlayer.Data.Properties;
using Microsoft.Win32;

namespace GunshipLyreMidiPlayer.WPF.Core;

public static class WindowHelper
{
    public static string? InstallLocation => Registry.LocalMachine
        .OpenSubKey(@"SOFTWARE\launcher", false)
        ?.GetValue("InstPath") as string;

    [SuppressMessage("ReSharper", "AssignNullToNotNullAttribute")]
    private static string GenshinProcessName
        => Path.GetFileNameWithoutExtension(Settings.Default.GenshinLocation);

    private static IntPtr? _gameWindow;
    private static DateTime _gameWindowCheckedAt = DateTime.MinValue;

    public static bool IsGameFocused()
    {
        var genshinWindow = GetGameWindow();
        return genshinWindow != null &&
            IsWindowFocused((IntPtr) genshinWindow);
    }

    public static void EnsureGameOnTop()
    {
        var genshinWindow = GetGameWindow();
        if (genshinWindow is null) return;

        SwitchToThisWindow((IntPtr) genshinWindow, true);
    }

    /// <summary>True while the left or right mouse button is held down anywhere.</summary>
    public static bool IsMouseButtonDown()
        => (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0;

    /// <summary>
    ///     Experimental: sends a key straight to the game window without focusing it.
    ///     The game may ignore keys sent this way.
    /// </summary>
    public static void PostKeyToGame(ushort virtualKey, bool down)
    {
        var genshinWindow = GetGameWindow();
        if (genshinWindow is null) return;

        var scanCode = MapVirtualKey(virtualKey, 0);
        var lParam = 1 | (scanCode << 16);
        if (!down) lParam |= 0xC0000000u;

        PostMessage((IntPtr) genshinWindow, down ? 0x0100u : 0x0101u, (IntPtr) virtualKey, (IntPtr) unchecked((int) lParam));
    }

    /// <summary>Finding the process is slow, so the window is remembered for a few seconds.</summary>
    private static IntPtr? GetGameWindow()
    {
        if (_gameWindow is { } cached && IsWindow(cached) && DateTime.Now - _gameWindowCheckedAt < TimeSpan.FromSeconds(5))
            return cached;

        _gameWindow          = FindWindowByProcessName(GenshinProcessName);
        _gameWindowCheckedAt = DateTime.Now;
        return _gameWindow;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    private static bool IsWindowFocused(IntPtr windowPtr)
    {
        var hWnd = GetForegroundWindow();
        return hWnd.Equals(windowPtr);
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
    private static extern IntPtr GetForegroundWindow();

    private static IntPtr? FindWindowByProcessName(string? processName)
    {
        var process = Process.GetProcessesByName(processName);
        return process.FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero)?.MainWindowHandle;
    }

    [DllImport("user32.dll")]
    private static extern void SwitchToThisWindow(IntPtr hWnd, bool fUnknown);
}