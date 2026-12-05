using System.Diagnostics;
using Avalonia;
using Avalonia.Input;
using Avalonia.Platform;

namespace CocoPilot;

public enum CatMode
{
    Hidden,
    Peek,
    Walk,
    Sit,
    Sleep,
}

/// <summary>
/// Decides what Coco does: random appearances (scenes) and reactions to the mouse.
/// Every scene is an async method; cancelling its token ends it and Coco disappears.
/// </summary>
public sealed class CatBrain
{
    private static readonly TimeSpan StartleCooldown = TimeSpan.FromSeconds(6);
    private const double StartleSpeed = 2.5;        // window units per millisecond
    private const double WalkSpritePixelsPerFrame = 3;
    private const double WalkFrameMs = 130;

    private readonly CatWindow _window;
    private readonly AnimationPlayer _player;
    private readonly Options _options;
    private readonly Random _random = new();

    private CancellationTokenSource? _sceneCts;
    private CancellationTokenSource _wakeCts = new();
    private Func<CancellationToken, Task>? _forcedScene;
    private CatMode _mode = CatMode.Hidden;
    private double _x;                               // window x in physical pixels
    private bool _hovered;
    private bool _duckRequested;
    private DateTime _lastStartle = DateTime.MinValue;
    private Point _lastPointer;
    private long _lastPointerTimestamp;
    private PixelPoint _requestedPosition;          // for --debug logging only

    public CatBrain(CatWindow window, AnimationPlayer player, Options options)
    {
        _window = window;
        _player = player;
        _options = options;

        _window.Sprite.PointerEntered += OnPointerEntered;
        _window.Sprite.PointerExited += OnPointerExited;
        _window.Sprite.PointerPressed += OnPointerPressed;
        _window.Sprite.PointerMoved += OnPointerMoved;
    }

    public bool IsPaused { get; private set; }

    // ------------------------------------------------------------------ main loop

    public async Task RunAsync()
    {
        // Shown once, parked off-screen while Coco is away (see CatWindow).
        _window.Show();

        var first = true;
        while (true)
        {
            var wait = first ? TimeSpan.FromSeconds(3) : NextPause();
            first = false;

            try
            {
                await Task.Delay(wait, _wakeCts.Token);
            }
            catch (OperationCanceledException)
            {
                _wakeCts.Dispose();
                _wakeCts = new CancellationTokenSource();
            }

            if (IsPaused && _forcedScene is null) continue;

            var scene = _forcedScene ?? PickScene();
            _forcedScene = null;
            _sceneCts = new CancellationTokenSource();
            Log($"scene {scene.Method.Name} start; {DescribeScreen()}");

            try
            {
                await scene(_sceneCts.Token);
            }
            catch (OperationCanceledException)
            {
                Log("scene interrupted");   // menu, pause, startle
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"CocoPilot scene failed: {ex}");
            }
            finally
            {
                if (_duckRequested && _mode == CatMode.Peek)
                {
                    _player.StopOverlay();
                    await _player.PlayAsync("peek_hide");
                }

                _duckRequested = false;
                HideCat();
                _sceneCts.Dispose();
                _sceneCts = null;
            }
        }
    }

    private TimeSpan NextPause() => _options.Demo
        ? TimeSpan.FromSeconds(_random.Next(5, 15))
        : TimeSpan.FromSeconds(_random.Next(120, 420));

    private Func<CancellationToken, Task> PickScene() =>
        _random.NextDouble() < 0.55 ? PeekScene : VisitScene;

    // ------------------------------------------------------------------ menu actions

    public void ForcePeek() => Force(PeekScene);
    public void ForceVisit() => Force(VisitScene);
    public void ForceNap() => Force(NapScene);

    public void SendHome() => _sceneCts?.Cancel();

    public void TogglePause()
    {
        IsPaused = !IsPaused;
        if (IsPaused)
        {
            _sceneCts?.Cancel();
        }
        else
        {
            _wakeCts.Cancel();      // come back right away
        }
    }

    private void Force(Func<CancellationToken, Task> scene)
    {
        _forcedScene = scene;
        _sceneCts?.Cancel();
        _wakeCts.Cancel();
    }

    // ------------------------------------------------------------------ scenes

    /// <summary>Peeks over the taskbar, looks at you, ducks away again.</summary>
    private async Task PeekScene(CancellationToken ct)
    {
        var area = CurrentScreen.WorkingArea;
        _x = area.X + _random.NextDouble() * Math.Max(1, area.Width - WindowPixels);
        _mode = CatMode.Peek;
        _window.FacingLeft = false;
        Place();

        var appear = _player.PlayAsync("peek_appear", 1, ct);
        ShowCat();
        await appear;
        await _player.PlayAsync("peek_idle", _random.Next(1, 3), ct);
        await _player.PlayAsync("peek_hide", 1, ct);
    }

    /// <summary>Walks in, sits, does cat things, walks out.</summary>
    private async Task VisitScene(CancellationToken ct)
    {
        await WalkInAsync(ct);

        var activities = _random.Next(2, 5);
        for (var i = 0; i < activities; i++)
        {
            var roll = _random.NextDouble();
            if (roll < 0.35)
            {
                await _player.PlayAsync("idle", _random.Next(1, 3), ct);
            }
            else if (roll < 0.6)
            {
                await _player.PlayAsync("look_around", 1, ct);
            }
            else if (roll < 0.8)
            {
                await _player.PlayAsync("groom", 1, ct);
            }
            else
            {
                await SleepAsync(_random.Next(8, 20), ct);
            }
        }

        await WalkOutAsync(ct);
    }

    /// <summary>Walks in and takes a long nap.</summary>
    private async Task NapScene(CancellationToken ct)
    {
        await WalkInAsync(ct);
        await _player.PlayAsync("idle", 1, ct);
        await SleepAsync(_random.Next(15, 25), ct);
        await WalkOutAsync(ct);
    }

    private async Task SleepAsync(int cycles, CancellationToken ct)
    {
        _mode = CatMode.Sleep;
        await _player.PlayAsync("sleep", cycles, ct);
        _mode = CatMode.Sit;
        await _player.PlayAsync("look_around", 1, ct);
    }

    private async Task WalkInAsync(CancellationToken ct)
    {
        var bounds = CurrentScreen.Bounds;
        var area = CurrentScreen.WorkingArea;
        var fromLeft = _random.Next(2) == 0;

        _x = fromLeft ? bounds.X - WindowPixels : bounds.Right;
        var margin = area.Width * 0.1;
        var target = area.X + margin + _random.NextDouble() * Math.Max(1, area.Width - 2 * margin - WindowPixels);

        _mode = CatMode.Walk;
        _window.FacingLeft = !fromLeft;
        Place();
        _player.Loop("walk");
        ShowCat();

        await WalkToAsync(target, ct);
        _mode = CatMode.Sit;
        Log($"sits at {_requestedPosition}");
    }

    private async Task WalkOutAsync(CancellationToken ct)
    {
        var bounds = CurrentScreen.Bounds;
        var leftIsCloser = _x - bounds.X < bounds.Right - _x;
        await WalkToAsync(leftIsCloser ? bounds.X - WindowPixels : bounds.Right, ct);
    }

    private async Task WalkToAsync(double target, CancellationToken ct)
    {
        _mode = CatMode.Walk;
        _window.FacingLeft = target < _x;
        _player.Loop("walk");

        var speed = WalkSpritePixelsPerFrame * SpritePixel / WalkFrameMs;   // px per ms
        var clock = Stopwatch.StartNew();

        while (Math.Abs(target - _x) > 0.5)
        {
            await Task.Delay(30, ct);
            var elapsed = clock.Elapsed.TotalMilliseconds;
            clock.Restart();

            if (_player.IsOverlayActive) continue;   // she stops while being petted

            var step = Math.Min(speed * elapsed, Math.Abs(target - _x));
            _x += Math.Sign(target - _x) * step;
            Place();
        }
    }

    // ------------------------------------------------------------------ mouse reactions

    private string PurrAnimation => _mode == CatMode.Peek ? "peek_purr" : "purr";
    private string MeowAnimation => _mode == CatMode.Peek ? "peek_meow" : "meow";

    private void OnPointerEntered(object? sender, PointerEventArgs e)
    {
        Log($"pointer entered at {e.GetPosition(_window)} (mode {_mode})");
        _hovered = true;
        if (_mode != CatMode.Hidden) _player.OverlayLoop(PurrAnimation);
    }

    private void OnPointerExited(object? sender, PointerEventArgs e)
    {
        Log($"pointer exited at {e.GetPosition(_window)}");
        _hovered = false;
        _player.StopOverlay();
    }

    private async void OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        try
        {
            if (_mode == CatMode.Hidden) return;
            if (!e.GetCurrentPoint(_window.Sprite).Properties.IsLeftButtonPressed) return;
            Log("click -> meow");

            await _player.OverlayAsync(MeowAnimation);
            if (_hovered && _mode != CatMode.Hidden) _player.OverlayLoop(PurrAnimation);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"CocoPilot click failed: {ex}");
        }
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var position = e.GetPosition(_window);
        var now = Stopwatch.GetTimestamp();

        if (_lastPointerTimestamp != 0)
        {
            var ms = Stopwatch.GetElapsedTime(_lastPointerTimestamp, now).TotalMilliseconds;
            if (ms is > 0 and < 100)
            {
                var dx = position.X - _lastPointer.X;
                var dy = position.Y - _lastPointer.Y;
                var speed = Math.Sqrt(dx * dx + dy * dy) / ms;
                if (speed > StartleSpeed && DateTime.UtcNow - _lastStartle > StartleCooldown)
                {
                    Startle();
                }
            }
        }

        _lastPointer = position;
        _lastPointerTimestamp = now;
    }

    private async void Startle()
    {
        _lastStartle = DateTime.UtcNow;
        Log($"startle (mode {_mode})");
        try
        {
            if (_mode == CatMode.Peek)
            {
                _duckRequested = true;      // she ducks behind the taskbar
                _sceneCts?.Cancel();
                return;
            }

            if (_mode == CatMode.Hidden) return;
            await _player.OverlayAsync("startle");
            if (_hovered && _mode != CatMode.Hidden) _player.OverlayLoop(PurrAnimation);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"CocoPilot startle failed: {ex}");
        }
    }

    // ------------------------------------------------------------------ window placement

    private Screen CurrentScreen =>
        _window.Screens.Primary ?? _window.Screens.All[0];

    private double Scaling => CurrentScreen.Scaling;

    /// <summary>Window width/height in physical pixels.</summary>
    private int WindowPixels => (int)Math.Round(_window.Width * Scaling);

    /// <summary>Size of one sprite pixel in physical pixels.</summary>
    private double SpritePixel => _options.Scale * Scaling;

    /// <summary>Y coordinate of the taskbar's top edge (or the screen bottom).</summary>
    private int GroundY
    {
        get
        {
            var screen = CurrentScreen;
            return _options.TaskbarHeight is { } taskbar
                ? screen.Bounds.Bottom - taskbar
                : screen.WorkingArea.Bottom;
        }
    }

    private void Place()
    {
        // When peeking, the paws overlap the taskbar edge by 3 sprite pixels.
        var overlap = (int)Math.Round((_mode == CatMode.Peek ? 3 : 1) * SpritePixel);
        var y = GroundY - WindowPixels + overlap;
        _requestedPosition = new PixelPoint((int)Math.Round(_x), y);
        _window.Position = _requestedPosition;
    }

    private string DescribeScreen()
    {
        var screen = CurrentScreen;
        return $"screen bounds={screen.Bounds} work={screen.WorkingArea} scaling={screen.Scaling} groundY={GroundY}";
    }

    private void Log(string message)
    {
        if (_options.Debug) Trace.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] CocoPilot: {message}");
    }

    private void ShowCat() => Log($"show at {_requestedPosition} mode={_mode}");

    private void HideCat()
    {
        _player.Clear();
        _window.Park();
        _mode = CatMode.Hidden;
        _hovered = false;
    }
}
