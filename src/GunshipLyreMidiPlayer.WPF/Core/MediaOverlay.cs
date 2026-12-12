using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GunshipLyreMidiPlayer.WPF.Core;

/// <summary>
///     Windows' media pop-up (System Media Transport Controls): the box with the song title and
///     play/pause/next that appears with the media keys, plus the media keys themselves.
///     This talks to Windows directly through the few COM functions we need, instead of loading
///     Microsoft.Windows.SDK.NET.dll (25.6 MB), which covers every Windows 10 API.
///     Slot numbers and IDs were read from Windows' own metadata (Windows.Foundation.UniversalApiContract.winmd).
///     Every call is guarded: if anything fails, the pop-up is simply not shown and the app keeps working.
/// </summary>
public sealed unsafe class MediaOverlay
{
    public enum Status
    {
        Closed   = 0,
        Changing = 1,
        Stopped  = 2,
        Playing  = 3,
        Paused   = 4
    }

    public enum Button
    {
        Play     = 0,
        Pause    = 1,
        Stop     = 2,
        Next     = 6,
        Previous = 7
    }

    // ISystemMediaTransportControlsInterop (Win32 desktop apps get the pop-up for their own window)
    private static readonly Guid IidInterop = new("ddb0472d-c911-4a1f-86d9-dc3d71a95f5a");
    private static readonly Guid IidControls = new("99fa3ff4-1742-42a6-902e-087d41f965ec");
    private static readonly Guid IidStreamRefStatics = new("857309dc-3fbf-4e7d-986f-ef3b1a07a964");
    private static readonly Guid IidRandomAccessStream = new("905a0fe1-bc53-11df-8c49-001e4fc686da");

    // TypedEventHandler<SystemMediaTransportControls, SystemMediaTransportControlsButtonPressedEventArgs>
    private static readonly Guid IidButtonHandler = new("0557e996-7b23-5bae-aa81-ea0d671143a4");
    private static readonly Guid IidUnknown = new("00000000-0000-0000-c000-000000000046");
    private static readonly Guid IidAgile = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

    private static MediaOverlay? _current;
    private static void* _handler;

    private readonly void* _controls;
    private readonly void* _music;
    private readonly void* _updater;

    private MediaOverlay(void* controls, void* updater, void* music)
    {
        _controls = controls;
        _updater  = updater;
        _music    = music;
    }

    public event Action<Button>? ButtonPressed;

    /// <summary>Creates the pop-up for a window. Returns null if Windows doesn't support it.</summary>
    public static MediaOverlay? TryCreate(Window window, byte[]? thumbnailPng)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).EnsureHandle();
            if (hwnd == IntPtr.Zero) return null;

            void* interop = Factory("Windows.Media.SystemMediaTransportControls", IidInterop);
            if (interop is null) return null;

            void* controls;
            var iid = IidControls;
            // ISystemMediaTransportControlsInterop::GetForWindow
            var hr = ((delegate* unmanaged[Stdcall]<void*, IntPtr, Guid*, void**, int>) Slot(interop, 6))(
                interop, hwnd, &iid, &controls);
            Release(interop);
            if (hr < 0 || controls is null) return null;

            void* updater = GetPtr(controls, 8); // get_DisplayUpdater
            if (updater is null)
            {
                Release(controls);
                return null;
            }

            PutInt(updater, 7, 1);               // put_Type = MediaPlaybackType.Music
            void* music = GetPtr(updater, 12);   // get_MusicProperties

            var overlay = new MediaOverlay(controls, updater, music);
            _current = overlay;

            PutBool(controls, 11, true);         // put_IsEnabled
            overlay.HookButtons();
            if (thumbnailPng is not null) overlay.SetThumbnail(thumbnailPng);

            return overlay;
        }
        catch
        {
            return null;
        }
    }

    public void Update(Status status, bool canPlay, bool canNext, bool canPrevious, string? title, string? artist)
    {
        try
        {
            PutBool(_controls, 13, canPlay);     // put_IsPlayEnabled
            PutBool(_controls, 17, canPlay);     // put_IsPauseEnabled
            PutBool(_controls, 25, canPrevious); // put_IsPreviousEnabled
            PutBool(_controls, 27, canNext);     // put_IsNextEnabled
            PutInt(_controls, 7, (int) status);  // put_PlaybackStatus

            if (_music is not null && title is not null)
            {
                PutString(_music, 7, title);           // put_Title
                PutString(_music, 11, artist ?? "");   // put_Artist
            }

            ((delegate* unmanaged[Stdcall]<void*, int>) Slot(_updater, 17))(_updater); // Update
        }
        catch
        {
            // The pop-up is optional; never let it break playback.
        }
    }

    private void HookButtons()
    {
        if (_handler is null)
        {
            // A tiny COM object with 4 functions: QueryInterface, AddRef, Release, Invoke.
            var vtable = (void**) NativeMemory.Alloc((nuint) (4 * sizeof(void*)));
            vtable[0] = (delegate* unmanaged[Stdcall]<void*, Guid*, void**, int>) &HandlerQueryInterface;
            vtable[1] = (delegate* unmanaged[Stdcall]<void*, uint>) &HandlerAddRef;
            vtable[2] = (delegate* unmanaged[Stdcall]<void*, uint>) &HandlerRelease;
            vtable[3] = (delegate* unmanaged[Stdcall]<void*, void*, void*, int>) &HandlerInvoke;

            var obj = (void**) NativeMemory.Alloc((nuint) sizeof(void*));
            obj[0]   = vtable;
            _handler = obj;
        }

        long token;
        // add_ButtonPressed
        ((delegate* unmanaged[Stdcall]<void*, void*, long*, int>) Slot(_controls, 32))(_controls, _handler, &token);
    }

    private void SetThumbnail(byte[] png)
    {
        void* factory = null, stream = null, randomAccess = null, reference = null;
        try
        {
            factory = Factory("Windows.Storage.Streams.RandomAccessStreamReference", IidStreamRefStatics);
            if (factory is null) return;

            stream = (void*) SHCreateMemStream(png, (uint) png.Length);
            if (stream is null) return;

            var iid = IidRandomAccessStream;
            if (CreateRandomAccessStreamOverStream(stream, 0, &iid, &randomAccess) < 0 || randomAccess is null) return;

            // IRandomAccessStreamReferenceStatics::CreateFromStream
            ((delegate* unmanaged[Stdcall]<void*, void*, void**, int>) Slot(factory, 8))(factory, randomAccess, &reference);
            if (reference is null) return;

            // put_Thumbnail
            ((delegate* unmanaged[Stdcall]<void*, void*, int>) Slot(_updater, 11))(_updater, reference);
        }
        catch
        {
            // No thumbnail, that's fine.
        }
        finally
        {
            Release(reference);
            Release(randomAccess);
            Release(stream);
            Release(factory);
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int HandlerQueryInterface(void* self, Guid* riid, void** result)
    {
        if (*riid == IidButtonHandler || *riid == IidUnknown || *riid == IidAgile)
        {
            *result = self;
            return 0;
        }

        *result = null;
        return unchecked((int) 0x80004002); // E_NOINTERFACE
    }

    // The handler lives as long as the app, so reference counting is not needed.
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint HandlerAddRef(void* self) => 1;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static uint HandlerRelease(void* self) => 1;

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static int HandlerInvoke(void* self, void* sender, void* args)
    {
        try
        {
            int button;
            // ISystemMediaTransportControlsButtonPressedEventArgs::get_Button
            if (((delegate* unmanaged[Stdcall]<void*, int*, int>) Slot(args, 6))(args, &button) < 0) return 0;

            // Windows calls this on a background thread; hand it to the UI thread.
            var overlay = _current;
            var pressed = (Button) button;
            Application.Current?.Dispatcher.BeginInvoke(() => overlay?.ButtonPressed?.Invoke(pressed));
        }
        catch
        {
            // Never let an exception cross into Windows.
        }

        return 0;
    }

    private static void* Slot(void* obj, int slot) => (*(void***) obj)[slot];

    private static void Release(void* obj)
    {
        if (obj is not null) ((delegate* unmanaged[Stdcall]<void*, uint>) Slot(obj, 2))(obj);
    }

    private static void* GetPtr(void* obj, int slot)
    {
        void* result = null;
        ((delegate* unmanaged[Stdcall]<void*, void**, int>) Slot(obj, slot))(obj, &result);
        return result;
    }

    private static void PutBool(void* obj, int slot, bool value) =>
        ((delegate* unmanaged[Stdcall]<void*, byte, int>) Slot(obj, slot))(obj, value ? (byte) 1 : (byte) 0);

    private static void PutInt(void* obj, int slot, int value) =>
        ((delegate* unmanaged[Stdcall]<void*, int, int>) Slot(obj, slot))(obj, value);

    private static void PutString(void* obj, int slot, string value)
    {
        if (WindowsCreateString(value, (uint) value.Length, out var hstring) < 0) return;
        try
        {
            ((delegate* unmanaged[Stdcall]<void*, IntPtr, int>) Slot(obj, slot))(obj, hstring);
        }
        finally
        {
            WindowsDeleteString(hstring);
        }
    }

    private static void* Factory(string className, Guid iid)
    {
        if (WindowsCreateString(className, (uint) className.Length, out var name) < 0) return null;
        try
        {
            return RoGetActivationFactory(name, ref iid, out var factory) < 0 ? null : factory;
        }
        finally
        {
            WindowsDeleteString(name);
        }
    }

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out void* factory);

    [DllImport("combase.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string sourceString, uint length, out IntPtr hstring);

    [DllImport("combase.dll", ExactSpelling = true)]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("shlwapi.dll", ExactSpelling = true)]
    private static extern IntPtr SHCreateMemStream(byte[] init, uint size);

    [DllImport("shcore.dll", ExactSpelling = true)]
    private static extern int CreateRandomAccessStreamOverStream(void* stream, int options, Guid* riid, void** result);
}
