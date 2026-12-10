using System.Runtime.InteropServices;

namespace GameMetadataManager.Services;

/// <summary>
/// Minimal Windows Media Foundation MFPlay wrapper for a native WinForms video host.
/// MFPlay is used here as a lightweight proof of concept; Microsoft classifies it as
/// a legacy API, so this implementation is isolated from the stable VLC branch.
/// </summary>
internal sealed class MediaFoundationPlayer : IDisposable
{
    private const int PlaySlot = 3;
    private const int PauseSlot = 4;
    private const int StopSlot = 5;
    private const int UpdateVideoSlot = 32;
    private const int ShutdownSlot = 38;
    private const int ReleaseSlot = 2;

    private static readonly Guid PositionType100Ns =
        new("7B785570-8C82-4A2C-8E5D-0D5E5E6A2A4B");

    private IntPtr _player;
    private bool _disposed;

    public bool IsPaused { get; private set; }

    public MediaFoundationPlayer(string filePath, IntPtr videoWindow)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows Media Foundation is only available on Windows.");
        if (videoWindow == IntPtr.Zero)
            throw new ArgumentException("The video host window has not been created.", nameof(videoWindow));
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Video file was not found.", filePath);

        var hr = MFPCreateMediaPlayer(
            Path.GetFullPath(filePath),
            true,
            0,
            IntPtr.Zero,
            videoWindow,
            out _player);
        Marshal.ThrowExceptionForHR(hr);
        if (_player == IntPtr.Zero)
            throw new InvalidOperationException("Media Foundation did not create a media player.");
    }

    public void Pause()
    {
        ThrowIfDisposed();
        InvokeHResult(PauseSlot);
        IsPaused = true;
    }

    public void Play()
    {
        ThrowIfDisposed();
        InvokeHResult(PlaySlot);
        IsPaused = false;
    }

    public void UpdateVideo()
    {
        if (_disposed || _player == IntPtr.Zero) return;
        InvokeHResult(UpdateVideoSlot);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var player = _player;
        _player = IntPtr.Zero;
        if (player == IntPtr.Zero) return;

        try { InvokeHResult(player, StopSlot); } catch { }
        try { InvokeHResult(player, ShutdownSlot); } catch { }
        try { InvokeRelease(player); } catch { }
    }

    private void InvokeHResult(int slot) => InvokeHResult(_player, slot);

    private static void InvokeHResult(IntPtr player, int slot)
    {
        var method = GetMethod<HResultMethod>(player, slot);
        Marshal.ThrowExceptionForHR(method(player));
    }

    private static void InvokeRelease(IntPtr player)
    {
        var method = GetMethod<ReleaseMethod>(player, ReleaseSlot);
        _ = method(player);
    }

    private static T GetMethod<T>(IntPtr instance, int slot) where T : Delegate
    {
        var vtable = Marshal.ReadIntPtr(instance);
        var address = Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
        return Marshal.GetDelegateForFunctionPointer<T>(address);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed || _player == IntPtr.Zero, this);
    }

    [DllImport("mfplay.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MFPCreateMediaPlayer(
        [MarshalAs(UnmanagedType.LPWStr)] string fileUrl,
        [MarshalAs(UnmanagedType.Bool)] bool startPlayback,
        int creationOptions,
        IntPtr callback,
        IntPtr videoWindow,
        out IntPtr mediaPlayer);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int HResultMethod(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate uint ReleaseMethod(IntPtr self);
}
