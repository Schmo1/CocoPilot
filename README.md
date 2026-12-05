# CocoPilot 🐱

Coco wohnt auf deinem Desktop: Sie schaut ab und zu über die Taskleiste, läuft vorbei,
putzt sich, schläft ein und reagiert auf die Maus.

## Starten

### Fedora Linux

```bash
sudo dnf install dotnet-sdk-10.0
cd CocoPilot
dotnet run
```

### Windows

```powershell
winget install Microsoft.DotNet.SDK.10
cd CocoPilot
dotnet run
```

Nach etwa **3 Sekunden** taucht Coco zum ersten Mal auf. Danach kommt sie alle 2–7 Minuten.

### Optionen

```bash
dotnet run -- --demo          # Coco kommt alle 5–15 Sekunden (zum Testen)
dotnet run -- --scale 4       # größer (Standard: 3)
dotnet run -- --taskbar 48    # Höhe der Taskleiste in Pixeln, falls sie nicht erkannt wird
dotnet run -- --debug         # protokolliert Szenen, Bildschirmdaten und Maus-Ereignisse auf der Konsole
```

### In VS Code entwickeln

Den Ordner öffnen (`code .`). Die Erweiterung **C# Dev Kit** wird vorgeschlagen und lädt `CocoPilot.slnx`.
**F5** startet „CocoPilot (Demo + Debug-Log)“. Die Build- und Publish-Tasks liegen unter
*Terminal → Run Task*.

## Bedienung

| Aktion | Coco macht … |
|---|---|
| Maus drüber | schnurrt, Herzchen ❤ (bleibt so lange, wie du sie streichelst) |
| Linksklick | miaut |
| Maus schnell über sie ziehen | erschrickt – beim Vorbeischauen duckt sie sich weg |
| Rechtsklick | Menü: Nickerchen, Ab nach Hause, Beenden |
| Tray-Icon | Vorbeischauen, Besuch, Nickerchen, Pause, Beenden |

## Als fertiges Programm veröffentlichen

```bash
dotnet publish CocoPilot.csproj -c Release -r linux-x64 -o publish/linux
dotnet publish CocoPilot.csproj -c Release -r win-x64   -o publish/windows
```

Sobald eine Runtime (`-r`) angegeben ist, setzt die `.csproj` automatisch `SelfContained`,
`PublishSingleFile` und `IncludeNativeLibrariesForSelfExtract` (Skia/HarfBuzz landen mit in der Datei).
Ergebnis: **eine** ausführbare Datei, ca. 95 MB, ohne installiertes .NET lauffähig.
Die `.csproj` explizit angeben, sonst nimmt `dotnet publish` die `.slnx`, und `-o` erzeugt die Warnung NETSDK1194.

## Hinweise für Linux

- Avalonia läuft unter Wayland über **XWayland**. Positionieren und „immer im Vordergrund“
  funktionieren damit. Getestet unter KDE Plasma 6 (Wayland): Die Taskleiste wird über
  `WorkingArea` erkannt (`--debug` zeigt `work=…` und `groundY=…`).
- Das Fenster wird **nie versteckt**, sondern außerhalb des Bildschirms geparkt. Hide/Show
  (Unmap/Map) ließ das X11-Fenster „immer oben“ und „nicht in der Taskleiste“ verlieren.
  Außerdem markierte KWin es bei jedem Auftritt als „will Aufmerksamkeit“.
- Unter X11 ist Coco ein Fenster vom Typ **Dock**. Damit bekommt sie nie den Fokus und
  löst kein Aufmerksamkeits-Blinken in der Taskleiste aus.
- **GNOME** hat standardmäßig keine Taskleiste unten. Coco sitzt dann am unteren Bildschirmrand.
  Mit Dash-to-Panel o. Ä. die Höhe notfalls per `--taskbar <Pixel>` angeben.
- **GNOME** zeigt Tray-Icons nur mit der Erweiterung „AppIndicator and KStatusNotifierItem Support“.
  Ohne sie funktioniert das Rechtsklick-Menü direkt auf Coco trotzdem.
- Wird die Taskleiste nicht erkannt (Coco sitzt am Bildschirmrand statt darauf),
  gib die Höhe mit `--taskbar <Pixel>` an.

## Aufbau

| Datei | Aufgabe |
|---|---|
| `SpriteAtlas.cs` | lädt `Assets/coco_atlas.png` + `.json` (Frames und Zeiten) |
| `AnimationPlayer.cs` | spielt Animationen; Basis-Spur + Overlay (Schnurren, Miau) |
| `CatBrain.cs` | Szenen (Vorbeischauen, Besuch, Nickerchen) und Maus-Reaktionen |
| `CatWindow.cs` | transparentes, randloses Fenster, immer im Vordergrund |
| `App.cs` | Start, Tray-Icon, Kontextmenü |
| `Program.cs` | Einstiegspunkt, X11-Optionen, `--debug`-Ausgabe |

Neue Verhalten kommen als weitere `…Scene`-Methode in `CatBrain` dazu.
Neue Animationen entstehen mit dem Python-Generator aus dem Asset-Paket.
