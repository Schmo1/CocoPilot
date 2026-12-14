using System.Diagnostics;

namespace CocoPilot;

/// <summary>
/// Settings changed in the menu that survive a restart, stored as simple
/// <c>key=value</c> lines in the user's config folder (e.g. ~/.config/CocoPilot/settings.txt).
/// </summary>
public sealed class Settings
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CocoPilot", "settings.txt");

    /// <summary>Coco hunts the mouse pointer on her own once in a while.</summary>
    public bool ChaseEnabled { get; set; } = true;

    public static Settings Load()
    {
        var settings = new Settings();
        try
        {
            if (!File.Exists(FilePath)) return settings;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length != 2) continue;
                if (parts[0] == "chase" && bool.TryParse(parts[1], out var chase)) settings.ChaseEnabled = chase;
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"CocoPilot: could not read settings: {ex.Message}");
        }

        return settings;
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, $"chase={ChaseEnabled}\n");
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"CocoPilot: could not save settings: {ex.Message}");
        }
    }
}
