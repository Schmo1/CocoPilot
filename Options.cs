namespace CocoPilot;

/// <summary>Command-line options, e.g. <c>--scale 4 --demo --taskbar 48 --debug --no-chase --tageszeit nacht --szene wolle --pause 10-25</c>.</summary>
public sealed record Options(int Scale, int? TaskbarHeight, bool Demo, bool Debug, bool NoChase, DayPhase? ForcedPhase,
    string? StartScene, int PauseMinMinutes = 10, int PauseMaxMinutes = 25)
{
    public static Options Parse(IReadOnlyList<string> args)
    {
        var scale = 3;
        int? taskbar = null;
        var demo = false;
        var debug = false;
        var noChase = false;
        DayPhase? phase = null;
        string? startScene = null;
        int pauseMin = 10, pauseMax = 25;

        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--scale" when i + 1 < args.Count && int.TryParse(args[i + 1], out var s):
                    scale = Math.Clamp(s, 1, 10);
                    i++;
                    break;
                case "--taskbar" when i + 1 < args.Count && int.TryParse(args[i + 1], out var t):
                    taskbar = Math.Max(0, t);
                    i++;
                    break;
                case "--demo":
                    demo = true;
                    break;
                case "--debug":
                    debug = true;
                    break;
                case "--no-chase":
                    noChase = true;
                    break;
                case "--pause" when i + 1 < args.Count && TryParseRange(args[i + 1], out var lo, out var hi):
                    (pauseMin, pauseMax) = (lo, hi);
                    i++;
                    break;
                case "--szene" or "--scene" when i + 1 < args.Count:
                    startScene = args[i + 1].ToLowerInvariant();
                    i++;
                    break;
                case "--tageszeit" or "--time-of-day" when i + 1 < args.Count && DayTime.TryParse(args[i + 1], out var p):
                    phase = p;
                    i++;
                    break;
            }
        }

        return new Options(scale, taskbar, demo, debug, noChase, phase, startScene, pauseMin, pauseMax);
    }

    /// <summary>"10-25" → 10, 25 (minutes); a single number "15" means exactly that.</summary>
    private static bool TryParseRange(string text, out int min, out int max)
    {
        var parts = text.Split('-', 2);
        min = max = 0;
        if (!int.TryParse(parts[0], out min)) return false;
        max = min;
        if (parts.Length == 2 && !int.TryParse(parts[1], out max)) return false;
        min = Math.Clamp(min, 1, 240);
        max = Math.Clamp(Math.Max(min, max), 1, 240);
        return true;
    }
}
