using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace CocoPilot;

/// <summary>Small borderless, transparent, always-on-top window that only shows Coco.</summary>
/// <remarks>
/// The window is shown once and never hidden again: it is "parked" far outside the
/// visible desktop instead. Hide/Show (unmap/map on X11) makes the window manager drop
/// "always on top" and "skip taskbar", ignores position changes while hidden, and makes
/// KWin flag the window as "demands attention" every time it reappears.
/// </remarks>
public sealed class CatWindow : Window
{
    // X11 coordinates are 16-bit signed, so stay well inside that range.
    private static readonly PixelPoint ParkingSpot = new(-10_000, -10_000);

    public CatWindow(Options options, SpriteAtlas atlas)
    {
        Title = "CocoPilot";
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;          // never steal focus while you type
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = ParkingSpot;

        // X11 only (ignored elsewhere): a "dock" window never takes focus and is not
        // flagged as "demands attention" by KWin when shown without activation.
        X11Properties.SetNetWmWindowType(this, X11NetWmWindowType.Dock);

        Width = atlas.CellWidth * options.Scale;
        Height = atlas.CellHeight * options.Scale;

        Sprite = new Image
        {
            Width = Width,
            Height = Height,
            Stretch = Stretch.Fill,
        };
        // Pixel art must be scaled without smoothing.
        RenderOptions.SetBitmapInterpolationMode(Sprite, BitmapInterpolationMode.None);

        Content = Sprite;
    }

    public Image Sprite { get; }

    /// <summary>The sprites look to the right; mirror them for walking left.</summary>
    public bool FacingLeft
    {
        set => Sprite.RenderTransform = value ? new ScaleTransform(-1, 1) : null;
    }

    /// <summary>Moves the window out of sight (see remarks on the class).</summary>
    public void Park() => Position = ParkingSpot;
}
