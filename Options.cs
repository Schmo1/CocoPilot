namespace CocoPilot;

/// <summary>Command-line options, e.g. <c>--scale 4 --demo --taskbar 48 --debug</c>.</summary>
public sealed record Options(int Scale, int? TaskbarHeight, bool Demo, bool Debug)
{
    public static Options Parse(IReadOnlyList<string> args)
    {
        var scale = 3;
        int? taskbar = null;
        var demo = false;
        var debug = false;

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
            }
        }

        return new Options(scale, taskbar, demo, debug);
    }
}
