using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Input;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>A key plus modifiers, stored in Settings as text like "Shift+Enter".</summary>
public readonly record struct Hotkey(Key Key, ModifierKeys Modifiers)
{
    public static Hotkey? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var modifiers = ModifierKeys.None;
        Key? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": modifiers |= ModifierKeys.Control; break;
                case "shift":             modifiers |= ModifierKeys.Shift; break;
                case "alt":               modifiers |= ModifierKeys.Alt; break;
                case "win":               modifiers |= ModifierKeys.Windows; break;
                case "esc":               key = Key.Escape; break;
                default:
                    if (Enum.TryParse<Key>(part, true, out var parsed)) key = parsed;
                    break;
            }
        }

        return key is null ? null : new Hotkey(key.Value, modifiers);
    }

    public static bool IsModifierKey(Key key) => key is Key.LeftShift or Key.RightShift
        or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    /// <summary>Text saved in Settings, e.g. "Shift+Enter".</summary>
    public string ToSettingString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key == Key.Return ? "Enter" : Key.ToString());
        return string.Join("+", parts);
    }

    /// <summary>Text shown to the user, e.g. "Shift + Enter".</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(Key switch
        {
            Key.Return              => "Enter",
            Key.Escape              => "Esc",
            Key.OemPlus             => "+",
            Key.OemMinus            => "-",
            Key.OemComma            => ",",
            Key.OemPeriod           => ".",
            >= Key.D0 and <= Key.D9 => ((int) (Key - Key.D0)).ToString(),
            _                       => Key.ToString()
        });
        return string.Join(" + ", parts);
    }
}

/// <summary>
///     Listens for hotkeys in every window using a low-level keyboard hook, so Stop and Resume
///     work while Genshin (or anything else) is focused. Key presses sent by the player itself are
///     ignored. A hotkey is only swallowed when <see cref="Pressed" /> says it was used.
/// </summary>
public sealed class GlobalHotkeys : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int LLKHF_INJECTED = 0x10;

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hook;

    public GlobalHotkeys()
    {
        // Keep the delegate in a field so the GC doesn't collect it while Windows still calls it.
        _proc = HookCallback;
        using var module = Process.GetCurrentProcess().MainModule!;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(module.ModuleName), 0);
    }

    /// <summary>Called for every real key press. Return true to stop the key reaching other apps.</summary>
    public Func<Hotkey, bool>? Pressed { get; set; }

    public void Dispose()
    {
        if (_hook == IntPtr.Zero) return;
        UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }

    private static ModifierKeys CurrentModifiers()
    {
        static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        var modifiers = ModifierKeys.None;
        if (Down(0x10)) modifiers |= ModifierKeys.Shift;
        if (Down(0x11)) modifiers |= ModifierKeys.Control;
        if (Down(0x12)) modifiers |= ModifierKeys.Alt;
        if (Down(0x5B) || Down(0x5C)) modifiers |= ModifierKeys.Windows;
        return modifiers;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr) WM_KEYDOWN || wParam == (IntPtr) WM_SYSKEYDOWN))
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            var injected = (info.flags & LLKHF_INJECTED) != 0;
            var key = KeyInterop.KeyFromVirtualKey((int) info.vkCode);

            if (!injected && !Hotkey.IsModifierKey(key) && Pressed is not null)
            {
                try
                {
                    if (Pressed(new Hotkey(key, CurrentModifiers())))
                        return (IntPtr) 1;
                }
                catch
                {
                    // Never let an exception escape into Windows' hook chain.
                }
            }
        }

        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
