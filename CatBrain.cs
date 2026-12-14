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
/// What she likes to do depends on the time of day (<see cref="DayPhase"/>).
/// Every scene is an async method; cancelling its token ends it and Coco disappears.
/// </summary>
public sealed class CatBrain : IDisposable
{
    private static readonly TimeSpan StartleCooldown = TimeSpan.FromSeconds(6);
    private const double StartleSpeed = 2.5;        // window units per millisecond
    private const double WalkSpritePixelsPerFrame = 3;
    private const double WalkFrameMs = 130;
    private const double RunSpeedFactor = 2.2;       // chasing is faster than strolling
    private const double YarnSpeedFactor = 3.0;      // ...and a rolling ball even more
    private static readonly TimeSpan ChaseGiveUp = TimeSpan.FromSeconds(3);   // mouse still → bored
    private static readonly TimeSpan PounceCooldown = TimeSpan.FromSeconds(2.5);

    private readonly CatWindow _window;
    private readonly AnimationPlayer _player;
    private readonly Options _options;
    private readonly Random _random = new();
    private readonly PointerTracker _pointer;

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
    private DateTime _lastPlay = DateTime.MinValue;   // mouse hunt or yarn ball
    private YarnBall? _yarn;
    private PixelPoint _requestedPosition;          // for --debug logging only

    public CatBrain(CatWindow window, AnimationPlayer player, Options options)
    {
        _window = window;
        _player = player;
        _options = options;
        _pointer = new PointerTracker(() => Scaling);

        _window.Sprite.PointerEntered += OnPointerEntered;
        _window.Sprite.PointerExited += OnPointerExited;
        _window.Sprite.PointerPressed += OnPointerPressed;
        _window.Sprite.PointerMoved += OnPointerMoved;
    }

    public bool IsPaused { get; private set; }

    // ------------------------------------------------------------------ main loop

    public DayPhase Phase => DayTime.Current(_options);

    public void Dispose()
    {
        _pointer.Dispose();
    }

    public async Task RunAsync()
    {
        // Shown once, parked off-screen while Coco is away (see CatWindow).
        _window.Show();

        _pointer.Start();
        _forcedScene = SceneByName(_options.StartScene);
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
            Log($"scene {scene.Method.Name} start; phase {Phase}; {DescribeScreen()}");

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
                _yarn?.Hide();
                HideCat();
                _sceneCts.Dispose();
                _sceneCts = null;
            }
        }
    }

    private TimeSpan NextPause()
    {
        var seconds = _options.Demo
            ? _random.Next(5, 15)
            : _random.Next(_options.PauseMinMinutes * 60, _options.PauseMaxMinutes * 60 + 1);
        var factor = Phase switch
        {
            DayPhase.Morning => 0.8,      // awake and curious
            DayPhase.Night => 1.8,        // mostly asleep somewhere else
            _ => 1.0,
        };
        return TimeSpan.FromSeconds(seconds * factor);
    }

    private Func<CancellationToken, Task> PickScene()
    {
        // (weight, scene) – weights depend on the time of day
        var (peek, visit, nap, chase, yarn) = Phase switch
        {
            DayPhase.Morning => (0.30, 0.35, 0.00, 0.20, 0.15),
            DayPhase.Day => (0.45, 0.35, 0.00, 0.10, 0.10),
            DayPhase.Evening => (0.40, 0.30, 0.20, 0.05, 0.05),
            _ => (0.40, 0.00, 0.60, 0.00, 0.00),     // night
        };
        if (!CanChase) chase = 0;
        if (!CanPlay) yarn = 0;

        var roll = _random.NextDouble() * (peek + visit + nap + chase + yarn);
        if ((roll -= peek) < 0) return PeekScene;
        if ((roll -= visit) < 0) return VisitScene;
        if ((roll -= nap) < 0) return NapScene;
        if ((roll -= chase) < 0) return ChaseScene;
        return YarnScene;
    }

    private Func<CancellationToken, Task>? SceneByName(string? name) => name switch
    {
        "vorbeischauen" or "peek" => PeekScene,
        "besuch" or "visit" => VisitScene,
        "nickerchen" or "nap" => NapScene,
        "maus" or "chase" => ChaseScene,
        "wolle" or "yarn" => YarnScene,
        _ => null,
    };

    /// <summary>Playing is fun once in a while – but not all the time.</summary>
    private bool CanPlay => DateTime.UtcNow - _lastPlay > PlayCooldown;

    /// <summary>Whether Coco hunts the mouse on her own (menu switch; the menu item "Maus jagen" always works).</summary>
    public bool ChaseEnabled { get; set; } = true;

    private bool CanChase => ChaseEnabled && CanPlay;

    private TimeSpan PlayCooldown => _options.Demo
        ? TimeSpan.FromSeconds(20)
        : TimeSpan.FromMinutes(8);

    // ------------------------------------------------------------------ menu actions

    public void ForcePeek() => Force(PeekScene);
    public void ForceVisit() => Force(VisitScene);
    public void ForceNap() => Force(NapScene);
    public void ForceChase() => Force(ChaseScene);
    public void ForceYarn() => Force(YarnScene);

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

        var phase = Phase;
        var activities = _random.Next(2, 5);
        for (var i = 0; i < activities; i++)
        {
            var roll = _random.NextDouble();
            if (phase == DayPhase.Morning && roll < 0.3)
            {
                await _player.PlayAsync("groom", _random.Next(1, 3), ct);   // morning wash
            }
            else if (phase is DayPhase.Evening or DayPhase.Night && roll < 0.35)
            {
                await SleepAsync(_random.Next(10, 25), ct);                // sleepy
            }
            else if (roll < 0.35)
            {
                await _player.PlayAsync("idle", _random.Next(1, 3), ct);
            }
            else if (roll < 0.6)
            {
                await _player.PlayAsync("look_around", 1, ct);
            }
            else if (roll < 0.72)
            {
                await _player.PlayAsync("groom", 1, ct);
            }
            else if (roll < 0.8)
            {
                await _player.PlayAsync("lick_butt", 1, ct);   // leg up, the full wash
            }
            else if (roll < 0.9 && CanChase && MouseIsNearby())
            {
                // The mouse wanders by – she can't resist, but only for a moment.
                await ChaseMouseAsync(TimeSpan.FromSeconds(_random.Next(4, 7)), ct);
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

    /// <summary>Walks in, spots the mouse pointer and hunts it for a few seconds.</summary>
    private async Task ChaseScene(CancellationToken ct)
    {
        await WalkInAsync(ct);
        await _player.PlayAsync("look_around", 1, ct);
        await ChaseMouseAsync(TimeSpan.FromSeconds(_random.Next(6, 11)), ct);
        await _player.PlayAsync(_random.Next(4) == 0 ? "lick_butt" : "groom", 1, ct);   // pretend nothing happened
        await WalkOutAsync(ct);
    }

    /// <summary>
    /// Follows the mouse along the taskbar. Ends after <paramref name="duration"/>,
    /// or earlier when the mouse stops moving (or can't be tracked).
    /// </summary>
    private async Task ChaseMouseAsync(TimeSpan duration, CancellationToken ct)
    {
        _lastPlay = DateTime.UtcNow;
        if (_pointer.TryGetPosition() is not { } last) return;

        var total = Stopwatch.StartNew();
        var clock = Stopwatch.StartNew();
        var sinceMove = Stopwatch.StartNew();
        var sincePounce = Stopwatch.StartNew();
        var running = false;

        try
        {
            while (total.Elapsed < duration && sinceMove.Elapsed < ChaseGiveUp)
            {
                await Task.Delay(30, ct);
                var elapsed = clock.Elapsed.TotalMilliseconds;
                clock.Restart();

                if (_pointer.TryGetPosition() is not { } pointer) break;
                if (pointer != last)
                {
                    last = pointer;
                    sinceMove.Restart();
                }

                if (_player.IsOverlayActive) continue;   // being petted or pouncing
                if (!StepToward(pointer.X, elapsed, RunSpeedFactor, ref running)) continue;

                // Mouse right above her → pounce (meow) now and then.
                var pointerIsLow = pointer.Y > GroundY - 3 * WindowPixels;
                if (pointerIsLow && sincePounce.Elapsed > PounceCooldown)
                {
                    sincePounce.Restart();
                    await _player.OverlayAsync(_random.Next(2) == 0 ? "startle" : MeowAnimation, 1, ct);
                    if (_hovered) _player.OverlayLoop(PurrAnimation);
                }
            }
        }
        finally
        {
            _lastPlay = DateTime.UtcNow;   // cooldown starts when the hunt ends
            if (_mode == CatMode.Walk) _mode = CatMode.Sit;
        }

        await _player.PlayAsync("idle", 1, ct);
    }

    /// <summary>A ball of yarn drops onto the taskbar; Coco bats it around for a while.</summary>
    private async Task YarnScene(CancellationToken ct)
    {
        _lastPlay = DateTime.UtcNow;
        var ball = _yarn ??= new YarnBall(_options.Scale, _window.Icon, () => CurrentScreen, () => GroundY);
        var area = CurrentScreen.WorkingArea;
        ball.Drop(area.X + area.Width * (0.3 + _random.NextDouble() * 0.4),
            (_random.NextDouble() - 0.5) * 0.3 * SpritePixel);

        await Task.Delay(700, ct);
        EnterFromEdge(ball.X < area.X + area.Width / 2.0);

        var duration = TimeSpan.FromSeconds(_random.Next(15, 26));
        var maxKicks = _random.Next(4, 8);
        var kicks = 0;
        var total = TimeSpan.Zero;
        var clock = Stopwatch.StartNew();
        var running = true;

        try
        {
            while (total < duration && kicks < maxKicks)
            {
                await Task.Delay(30, ct);
                var elapsed = clock.Elapsed.TotalMilliseconds;
                clock.Restart();

                if (_player.IsOverlayActive) continue;

                // You are holding the ball (or it flies high): she sits and stares at it.
                var ballIsLow = ball.Y > GroundY - 2 * WindowPixels;
                if (ball.IsHeld || !ballIsLow)
                {
                    if (running)
                    {
                        running = false;
                        _mode = CatMode.Sit;
                        _player.Loop("idle");
                    }
                    _window.FacingLeft = ball.X < CatCenterX;
                    continue;                      // time doesn't count while you play with her
                }

                total += TimeSpan.FromMilliseconds(elapsed);
                if (!StepToward(ball.X, elapsed, YarnSpeedFactor, ref running)) continue;
                if (!ball.IsOnGround || ball.Speed > 0.1 * SpritePixel) continue;

                kicks++;
                var direction = ball.X >= CatCenterX ? 1 : -1;
                _window.FacingLeft = direction < 0;
                ball.Kick(direction, _random);
                await _player.OverlayAsync("startle", 1, ct);    // pounce!
            }
        }
        finally
        {
            _lastPlay = DateTime.UtcNow;
            if (_mode == CatMode.Walk) _mode = CatMode.Sit;
        }

        await _player.PlayAsync("idle", 1, ct);
        await _player.PlayAsync("groom", 1, ct);
        await WalkOutAsync(ct);
    }

    private double CatCenterX => _x + WindowPixels / 2.0;

    /// <summary>
    /// One movement step toward a point on the taskbar.
    /// Returns true when Coco is right next to it (she sits then).
    /// </summary>
    private bool StepToward(double targetCenterX, double elapsedMs, double speedFactor, ref bool running)
    {
        var area = CurrentScreen.WorkingArea;
        var target = Math.Clamp(targetCenterX - WindowPixels / 2.0, area.X, Math.Max(area.X, area.Right - WindowPixels));
        var distance = target - _x;
        var closeEnough = 4 * SpritePixel;

        if (Math.Abs(distance) > (running ? closeEnough / 2 : 2 * closeEnough))
        {
            if (!running)
            {
                running = true;
                _mode = CatMode.Walk;
                _player.Loop("walk");
            }

            _window.FacingLeft = distance < 0;
            var speed = speedFactor * WalkSpritePixelsPerFrame * SpritePixel / WalkFrameMs;   // px per ms
            _x += Math.Sign(distance) * Math.Min(speed * elapsedMs, Math.Abs(distance));
            Place();
            if (Math.Abs(target - _x) > closeEnough / 2) return false;
        }

        if (running)
        {
            running = false;
            _mode = CatMode.Sit;
            _player.Loop("idle");
        }

        return true;
    }

    private bool MouseIsNearby()
    {
        if (_pointer.TryGetPosition() is not { } p) return false;
        var center = _x + WindowPixels / 2.0;
        return Math.Abs(p.X - center) < 6 * WindowPixels && p.Y > GroundY - 4 * WindowPixels;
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
        var area = CurrentScreen.WorkingArea;
        EnterFromEdge(_random.Next(2) == 0);

        var margin = area.Width * 0.1;
        var target = area.X + margin + _random.NextDouble() * Math.Max(1, area.Width - 2 * margin - WindowPixels);
        await WalkToAsync(target, ct);
        _mode = CatMode.Sit;
        Log($"sits at {_requestedPosition}");
    }

    /// <summary>Puts Coco just outside the screen edge, walking inwards.</summary>
    private void EnterFromEdge(bool fromLeft)
    {
        var bounds = CurrentScreen.Bounds;
        _x = fromLeft ? bounds.X - WindowPixels : bounds.Right;
        _mode = CatMode.Walk;
        _window.FacingLeft = !fromLeft;
        Place();
        _player.Loop("walk");
        ShowCat();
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
