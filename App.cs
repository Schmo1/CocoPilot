using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace CocoPilot;

public sealed class App : Application
{
    private CatBrain? _brain;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var options = Options.Parse(desktop.Args ?? Array.Empty<string>());
            var atlas = SpriteAtlas.Load();
            var icon = new WindowIcon(AssetLoader.Open(new Uri("avares://CocoPilot/Assets/coco_icon.png")));

            var window = new CatWindow(options, atlas) { Icon = icon };
            var player = new AnimationPlayer(atlas, window.Sprite);
            _brain = new CatBrain(window, player, options);

            window.Sprite.ContextMenu = BuildContextMenu(_brain, desktop);
            SetupTrayIcon(_brain, desktop, icon);

            _ = _brain.RunAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ContextMenu BuildContextMenu(CatBrain brain, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var menu = new ContextMenu();
        AddItem("Nickerchen machen", brain.ForceNap);
        AddItem("Ab nach Hause", brain.SendHome);
        AddItem("CocoPilot beenden", () => desktop.Shutdown());
        return menu;

        void AddItem(string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
    }

    private void SetupTrayIcon(CatBrain brain, IClassicDesktopStyleApplicationLifetime desktop, WindowIcon icon)
    {
        var menu = new NativeMenu();
        AddItem("Coco vorbeischauen lassen", brain.ForcePeek);
        AddItem("Coco besuchen lassen", brain.ForceVisit);
        AddItem("Nickerchen machen", brain.ForceNap);
        menu.Items.Add(new NativeMenuItemSeparator());

        var pause = new NativeMenuItem("Pause");
        pause.Click += (_, _) =>
        {
            brain.TogglePause();
            pause.Header = brain.IsPaused ? "Fortsetzen" : "Pause";
        };
        menu.Items.Add(pause);
        AddItem("Beenden", () => desktop.Shutdown());

        var tray = new TrayIcon
        {
            Icon = icon,
            ToolTipText = "CocoPilot – Coco wohnt hier",
            Menu = menu,
            IsVisible = true,
        };
        TrayIcon.SetIcons(this, new TrayIcons { tray });

        void AddItem(string header, Action action)
        {
            var item = new NativeMenuItem(header);
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
    }
}
