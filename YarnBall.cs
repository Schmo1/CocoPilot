using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace CocoPilot;

/// <summary>
/// A ball of yarn in its own tiny window. It falls, bounces and rolls along the
/// taskbar, and you can grab it with the mouse and throw it.
/// All positions are physical pixels; the position is the ball's centre.
/// Like <see cref="CatWindow"/>, the window is never hidden but parked off-screen.
/// </summary>
public sealed class YarnBall
{
    private const int SpriteSize = 12;
    private static readonly PixelPoint ParkingSpot = new(-10_000, -10_000);
    private const double Gravity = 0.004;            // px per ms² (multiplied by sprite pixel size)
    private const double Bounce = 0.45;              // energy kept when hitting the ground
    private const double RollFriction = 0.0025;      // per ms while on the ground
    private const double AirFriction = 0.0002;       // per ms in the air

    // 12×12 pixel art: 0 = transparent, 1 = outline, 2 = yarn, 3 = highlight, 4 = strand
    private static readonly string[] Pattern =
    [
        "....1111....",
        "..11222211..",
        ".1223344221.",
        ".1234422421.",
        "122442224421",
        "124222442421",
        "124224422221",
        "122442224421",
        ".1244222441.",
        ".1222442221.",
        "..11222211..",
        "....1111....",
    ];

    private readonly Window _window;
    private readonly Image _image;
    private readonly DispatcherTimer _timer;
    private readonly Func<Screen> _screen;
    private readonly Func<int> _groundY;
    private readonly double _spritePixel;
    private readonly int _windowPixels;

    private double _vx;
    private double _vy;
    private double _rotation;
    private bool _dragging;
    private PixelPoint _dragOffset;
    private PixelPoint _lastDragPoint;
    private long _lastDragTime;
    private DateTime _lastTick = DateTime.UtcNow;
    private bool _active;

    public YarnBall(int scale, WindowIcon? icon, Func<Screen> screen, Func<int> groundY)
    {
        _screen = screen;
        _groundY = groundY;

        _image = new Image
        {
            Source = CreateBitmap(),
            Width = SpriteSize * scale,
            Height = SpriteSize * scale,
            Stretch = Stretch.Fill,
            RenderTransformOrigin = RelativePoint.Center,
        };
        RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.None);

        _window = new Window
        {
            Title = "CocoPilot – Wollknäuel",
            Icon = icon,
            SystemDecorations = SystemDecorations.None,
            Background = Brushes.Transparent,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            Topmost = true,
            ShowInTaskbar = false,
            ShowActivated = false,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Width = SpriteSize * scale,
            Height = SpriteSize * scale,
            Content = _image,
            Cursor = new Cursor(StandardCursorType.Hand),
        };

        _window.Position = ParkingSpot;
        X11Properties.SetNetWmWindowType(_window, X11NetWmWindowType.Dock);

        _image.PointerPressed += OnPointerPressed;
        _image.PointerMoved += OnPointerMoved;
        _image.PointerReleased += OnPointerReleased;

        var scaling = screen().Scaling;
        _spritePixel = scale * scaling;
        _windowPixels = (int)Math.Round(SpriteSize * scale * scaling);

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, OnTick);
    }

    public double X { get; private set; }
    public double Y { get; private set; }
    public bool IsVisible => _active;
    public bool IsHeld => _dragging;
    public double Radius => _windowPixels / 2.0;

    /// <summary>True while the ball lies (or rolls) on the taskbar.</summary>
    public bool IsOnGround => !_dragging && Y >= GroundCenterY - 1;

    public double Speed => Math.Abs(_vx);

    private double GroundCenterY => _groundY() - Radius;

    /// <summary>Drops the ball from above at <paramref name="x"/>.</summary>
    public void Drop(double x, double vx)
    {
        var bounds = _screen().Bounds;
        X = x;
        Y = bounds.Y + Radius + bounds.Height * 0.25;
        _vx = vx;
        _vy = 0;
        _active = true;
        Place();
        if (!_window.IsVisible) _window.Show();
        _lastTick = DateTime.UtcNow;
        _timer.Start();
    }

    /// <summary>Coco's paw: sends the ball flying in <paramref name="direction"/> (-1 or 1).</summary>
    public void Kick(int direction, Random random)
    {
        if (_dragging) return;
        _vx = direction * (0.08 + random.NextDouble() * 0.12) * _spritePixel;
        _vy = -(0.25 + random.NextDouble() * 0.2) * _spritePixel;
        _timer.Start();
    }

    public void Hide()
    {
        _timer.Stop();
        _dragging = false;
        _active = false;
        _window.Position = ParkingSpot;
    }

    // ------------------------------------------------------------------ physics

    private void OnTick(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        var dt = Math.Clamp((now - _lastTick).TotalMilliseconds, 1, 50);
        _lastTick = now;
        if (_dragging) return;

        var area = _screen().Bounds;
        var ground = GroundCenterY;

        _vy += Gravity * _spritePixel * dt;
        X += _vx * dt;
        Y += _vy * dt;

        // walls (screen edges)
        if (X < area.X + Radius)
        {
            X = area.X + Radius;
            _vx = Math.Abs(_vx) * 0.6;
        }
        else if (X > area.Right - Radius)
        {
            X = area.Right - Radius;
            _vx = -Math.Abs(_vx) * 0.6;
        }

        if (Y < area.Y + Radius)
        {
            Y = area.Y + Radius;
            _vy = Math.Abs(_vy) * 0.5;
        }

        if (Y >= ground)
        {
            Y = ground;
            _vy = Math.Abs(_vy) > 0.05 * _spritePixel ? -Math.Abs(_vy) * Bounce : 0;
            _vx *= Math.Max(0, 1 - RollFriction * dt);
        }
        else
        {
            _vx *= Math.Max(0, 1 - AirFriction * dt);
        }

        if (Math.Abs(_vx) < 0.003 * _spritePixel) _vx = 0;

        // rolling: rotate in 90° steps so the pixel art stays crisp
        _rotation += _vx * dt / Radius * (180 / Math.PI);
        var snapped = Math.Round(_rotation / 90) * 90;
        _image.RenderTransform = new RotateTransform(snapped);

        Place();

        if (_vx == 0 && _vy == 0 && Y >= ground) _timer.Stop();   // resting
    }

    private void Place() =>
        _window.Position = new PixelPoint((int)Math.Round(X - Radius), (int)Math.Round(Y - Radius));

    // ------------------------------------------------------------------ grab & throw

    private PixelPoint ScreenPoint(PointerEventArgs e)
    {
        var local = e.GetPosition(_window);
        var scaling = _screen().Scaling;
        return _window.Position + new PixelPoint((int)(local.X * scaling), (int)(local.Y * scaling));
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_image).Properties.IsLeftButtonPressed) return;
        var p = ScreenPoint(e);
        _dragging = true;
        _dragOffset = new PixelPoint((int)(X - p.X), (int)(Y - p.Y));
        _lastDragPoint = p;
        _lastDragTime = Environment.TickCount64;
        _vx = _vy = 0;
        e.Pointer.Capture(_image);
        _timer.Start();
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_dragging) return;
        var p = ScreenPoint(e);
        var now = Environment.TickCount64;
        var ms = Math.Max(1, now - _lastDragTime);

        // smoothed throw velocity
        _vx = _vx * 0.5 + (p.X - _lastDragPoint.X) / (double)ms * 0.5;
        _vy = _vy * 0.5 + (p.Y - _lastDragPoint.Y) / (double)ms * 0.5;
        _lastDragPoint = p;
        _lastDragTime = now;

        X = p.X + _dragOffset.X;
        Y = Math.Min(p.Y + _dragOffset.Y, GroundCenterY);
        Place();
    }

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        e.Pointer.Capture(null);

        // a throw that stopped before release should not fly off
        if (Environment.TickCount64 - _lastDragTime > 80) _vx = _vy = 0;

        var max = 3.0 * _spritePixel;
        _vx = Math.Clamp(_vx, -max, max);
        _vy = Math.Clamp(_vy, -max, max);
        _lastTick = DateTime.UtcNow;
        _timer.Start();
    }

    // ------------------------------------------------------------------ sprite

    private static WriteableBitmap CreateBitmap()
    {
        var bitmap = new WriteableBitmap(new PixelSize(SpriteSize, SpriteSize), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);

        uint[] colors =
        [
            0x00000000, // transparent
            0xFF5A1E3C, // outline
            0xFFD9436E, // yarn
            0xFFF58FAE, // highlight
            0xFFA82E55, // strand
        ];

        var pixels = new int[SpriteSize * SpriteSize];
        for (var y = 0; y < SpriteSize; y++)
        {
            for (var x = 0; x < SpriteSize; x++)
            {
                var c = Pattern[y][x];
                pixels[y * SpriteSize + x] = c == '.' ? 0 : unchecked((int)colors[c - '0']);
            }
        }

        using (var buffer = bitmap.Lock())
        {
            for (var y = 0; y < SpriteSize; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(pixels, y * SpriteSize,
                    buffer.Address + y * buffer.RowBytes, SpriteSize);
            }
        }

        return bitmap;
    }
}
