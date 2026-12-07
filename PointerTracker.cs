using System.Runtime.InteropServices;
using Avalonia;

namespace CocoPilot;

/// <summary>
/// Reads the global mouse position in physical screen pixels.
/// Windows: GetCursorPos. macOS: CoreGraphics (points × screen scaling). KDE Plasma (Wayland): a small KWin script, see
/// <see cref="KWinPointerSource"/>. Otherwise XQueryPointer (X11 / XWayland).
/// Under other Wayland desktops XWayland only learns the position while the mouse is
/// over an X11 window, so the value can stay stale – callers should treat
/// "no movement" as "lost track of the mouse".
/// </summary>
public sealed class PointerTracker : IDisposable
{
    private IntPtr _display;
    private ulong _root;
    private bool _failed;
    private KWinPointerSource? _kwin;
    private readonly Func<double> _scaling;

    /// <param name="scaling">Screen scaling; macOS reports the mouse in points, not pixels.</param>
    public PointerTracker(Func<double>? scaling = null) => _scaling = scaling ?? (() => 1.0);

    /// <summary>Starts the KWin helper when running on KDE Wayland.</summary>
    public void Start()
    {
        if (_kwin is not null || !KWinPointerSource.IsKdeWayland) return;
        _kwin = new KWinPointerSource();
        _ = _kwin.StartAsync();
    }

    public PixelPoint? TryGetPosition()
    {
        if (_kwin?.Position is { } kwinPosition) return kwinPosition;
        if (_failed) return null;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                return GetCursorPos(out var p) ? new PixelPoint(p.X, p.Y) : null;
            }

            if (OperatingSystem.IsMacOS())
            {
                var ev = CGEventCreate(IntPtr.Zero);
                if (ev == IntPtr.Zero) return null;
                try
                {
                    var p = CGEventGetLocation(ev);
                    var scale = _scaling();
                    return new PixelPoint((int)Math.Round(p.X * scale), (int)Math.Round(p.Y * scale));
                }
                finally
                {
                    CFRelease(ev);
                }
            }

            if (OperatingSystem.IsLinux())
            {
                if (_display == IntPtr.Zero)
                {
                    _display = XOpenDisplay(IntPtr.Zero);
                    if (_display == IntPtr.Zero)
                    {
                        _failed = true;
                        return null;
                    }
                    _root = XDefaultRootWindow(_display);
                }

                return XQueryPointer(_display, _root, out _, out _, out var x, out var y, out _, out _, out _)
                    ? new PixelPoint(x, y)
                    : null;
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            _failed = true;
        }

        return null;
    }

    public void Dispose()
    {
        _kwin?.Dispose();
        _kwin = null;
        if (_display != IntPtr.Zero)
        {
            XCloseDisplay(_display);
            _display = IntPtr.Zero;
        }
    }

    // ------------------------------------------------------------------ Windows

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Win32Point point);

    // ------------------------------------------------------------------ macOS

    private const string CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [StructLayout(LayoutKind.Sequential)]
    private struct CGPoint
    {
        public double X;
        public double Y;
    }

    [DllImport(CoreGraphics)]
    private static extern IntPtr CGEventCreate(IntPtr source);

    // Global display coordinates, origin top-left of the main screen (same as Avalonia).
    [DllImport(CoreGraphics)]
    private static extern CGPoint CGEventGetLocation(IntPtr cgEvent);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr cf);

    // ------------------------------------------------------------------ X11

    private const string LibX11 = "libX11.so.6";

    [DllImport(LibX11)]
    private static extern IntPtr XOpenDisplay(IntPtr name);

    [DllImport(LibX11)]
    private static extern int XCloseDisplay(IntPtr display);

    [DllImport(LibX11)]
    private static extern ulong XDefaultRootWindow(IntPtr display);

    [DllImport(LibX11)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool XQueryPointer(
        IntPtr display, ulong window,
        out ulong root, out ulong child,
        out int rootX, out int rootY,
        out int winX, out int winY,
        out uint mask);
}
