using Avalonia.Controls;
using Avalonia.Threading;

namespace CocoPilot;

/// <summary>
/// Plays sprite animations on an <see cref="Image"/>.
/// A "base" track holds what Coco is currently doing (walking, peeking ...).
/// An "overlay" track (purring, meowing, startle) temporarily replaces it;
/// the base track is paused meanwhile and continues afterwards.
/// </summary>
public sealed class AnimationPlayer
{
    private sealed class Track(SpriteAnimation animation, int cycles)
    {
        public SpriteAnimation Animation { get; } = animation;
        public int Index { get; set; }
        public int CyclesLeft { get; set; } = Math.Max(1, cycles);
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly SpriteAtlas _atlas;
    private readonly Image _target;
    private readonly DispatcherTimer _timer = new();
    private Track? _base;
    private Track? _overlay;

    public AnimationPlayer(SpriteAtlas atlas, Image target)
    {
        _atlas = atlas;
        _target = target;
        _timer.Tick += OnTick;
    }

    public bool IsOverlayActive => _overlay is not null;

    /// <summary>Plays an animation <paramref name="cycles"/> times; the task completes afterwards.</summary>
    public Task PlayAsync(string name, int cycles = 1, CancellationToken ct = default)
    {
        Supersede(_base);
        _base = CreateTrack(name, cycles, ct);
        if (_overlay is null) ShowCurrent();
        return _base.Done.Task;
    }

    /// <summary>Loops an animation until something else is played.</summary>
    public void Loop(string name) => _ = PlayAsync(name, int.MaxValue);

    public Task OverlayAsync(string name, int cycles = 1, CancellationToken ct = default)
    {
        Supersede(_overlay);
        _overlay = CreateTrack(name, cycles, ct);
        ShowCurrent();
        return _overlay.Done.Task;
    }

    public void OverlayLoop(string name) => _ = OverlayAsync(name, int.MaxValue);

    public void StopOverlay()
    {
        if (_overlay is null) return;
        Supersede(_overlay);
        _overlay = null;
        ShowCurrent();
    }

    public void Clear()
    {
        Supersede(_overlay);
        Supersede(_base);
        _overlay = null;
        _base = null;
        _timer.Stop();
        _target.Source = null;
    }

    private Track CreateTrack(string name, int cycles, CancellationToken ct)
    {
        var track = new Track(_atlas[name], cycles);
        if (ct.CanBeCanceled)
        {
            ct.Register(() => track.Done.TrySetCanceled(ct));
        }
        return track;
    }

    // A replaced track counts as finished, so nobody awaits it forever.
    private static void Supersede(Track? track) => track?.Done.TrySetResult();

    private void OnTick(object? sender, EventArgs e)
    {
        var track = _overlay ?? _base;
        if (track is null)
        {
            _timer.Stop();
            return;
        }

        if (track.Index < track.Animation.Frames.Count - 1)
        {
            track.Index++;
            ShowCurrent();
            return;
        }

        // End of one pass through the animation.
        if (track.CyclesLeft != int.MaxValue) track.CyclesLeft--;

        if (track.CyclesLeft > 0)
        {
            track.Index = 0;
            ShowCurrent();
            return;
        }

        track.Done.TrySetResult();

        if (ReferenceEquals(track, _overlay))
        {
            _overlay = null;          // back to the base track
            ShowCurrent();
            return;
        }

        if (track.Animation.Loop)
        {
            track.CyclesLeft = int.MaxValue;   // keep looping until replaced
            track.Index = 0;
            ShowCurrent();
        }
        else
        {
            _timer.Stop();                     // hold the last frame
        }
    }

    private void ShowCurrent()
    {
        var track = _overlay ?? _base;
        _timer.Stop();
        if (track is null) return;

        var frame = track.Animation.Frames[track.Index];
        _target.Source = frame.Image;
        _timer.Interval = frame.Duration;
        _timer.Start();
    }
}
