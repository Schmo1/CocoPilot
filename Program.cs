using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;

namespace CocoPilot;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // --debug: write CocoPilot's and Avalonia's trace output to the console.
        if (args.Contains("--debug")) Trace.Listeners.Add(new ConsoleTraceListener());

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    // Public and parameterless so IDE previewers can use it too.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new X11PlatformOptions { WmClass = "CocoPilot" })
            .With(new MacOSPlatformOptions { ShowInDock = false })   // lives in the menu bar only
            .LogToTrace(); // Avalonia warnings and errors only
}
