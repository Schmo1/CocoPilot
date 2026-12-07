# CocoPilot 🐱

Coco wohnt auf deinem Desktop: Sie schaut ab und zu über die Taskleiste, läuft vorbei,
putzt sich, schläft ein, reagiert auf die Maus, jagt sie ab und zu ein paar Sekunden lang
und spielt mit einem Wollknäuel. Was sie tut, hängt von der Tageszeit ab.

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

Nach etwa **3 Sekunden** taucht Coco zum ersten Mal auf. Danach kommt sie alle 10–25 Minuten
(morgens etwas öfter, nachts seltener).

### Optionen

```bash
dotnet run -- --demo          # Coco kommt alle 5–15 Sekunden (zum Testen)
dotnet run -- --scale 4       # größer (Standard: 3)
dotnet run -- --taskbar 48    # Höhe der Taskleiste in Pixeln, falls sie nicht erkannt wird
dotnet run -- --debug         # protokolliert Szenen, Bildschirmdaten und Maus-Ereignisse auf der Konsole
dotnet run -- --pause 20-40   # Pause zwischen zwei Auftritten in Minuten (Standard: 10-25)
dotnet run -- --no-chase      # Coco jagt die Maus nie
dotnet run -- --tageszeit nacht   # Tageszeit erzwingen: morgen, tag, abend, nacht
dotnet run -- --szene wolle   # erste Szene festlegen: vorbeischauen, besuch, nickerchen, maus, wolle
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
| Maus in ihrer Nähe bewegen | manchmal jagt sie sie kurz (4–10 s), springt bei Nähe |
| Wollknäuel greifen und werfen | Coco rennt hinterher und schubst es weiter; solange du es hältst, schaut sie gebannt zu |
| Rechtsklick | Menü: Nickerchen, Wollknäuel werfen, Ab nach Hause, Beenden |
| Tray-Icon | Vorbeischauen, Besuch, Nickerchen, Maus jagen, Wollknäuel werfen, Pause, Beenden |

### Tageszeit

| Zeit | Coco … |
|---|---|
| Morgen (6–10 Uhr) | kommt öfter, putzt sich gründlich, ist verspielt (Maus, Wolle) |
| Tag (10–18 Uhr) | normal |
| Abend (18–22 Uhr) | ruhiger, macht öfter ein Nickerchen |
| Nacht (22–6 Uhr) | kommt selten, schaut nur vorbei oder schläft, spielt nicht |

Mausjagd und Wollknäuel teilen sich eine Pause: Von selbst wird höchstens alle 8 Minuten gespielt
(über das Menü jederzeit).

## Installieren (Linux)

```bash
./install.sh                  # installiert für deinen Benutzer, mit Autostart
./install.sh --no-autostart   # ohne Autostart
./install.sh --uninstall      # wieder entfernen
```

Das Programm landet in `~/.local/opt/cocopilot`, dazu ein Startmenü-Eintrag (unter „Spiele“)
und optional ein Autostart-Eintrag. Root-Rechte sind nicht nötig.
Nach Änderungen am Code einfach `./install.sh` erneut ausführen.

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
- **Mausjagd unter KDE Plasma (Wayland):** XWayland kennt die Mausposition nur über X11-Fenstern.
  CocoPilot lädt deshalb ein kleines KWin-Skript (`cocopilot-pointer`), das die Position per D-Bus
  meldet. Es wird beim Beenden (auch per `kill`/Abmelden) wieder entfernt.
- **Mausjagd unter anderen Wayland-Desktops:** Bleibt die Position stehen, verliert Coco nach 3 s
  das Interesse.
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
| `CatBrain.cs` | Szenen (Vorbeischauen, Besuch, Nickerchen, Mausjagd, Wollknäuel) und Maus-Reaktionen |
| `DayTime.cs` | Tageszeiten (Morgen, Tag, Abend, Nacht) |
| `PointerTracker.cs` | globale Mausposition (Windows: GetCursorPos, Linux: XQueryPointer / KWin) |
| `KWinPointerSource.cs` | Mausposition unter KDE Wayland über ein KWin-Skript und D-Bus |
| `YarnBall.cs` | Wollknäuel: eigenes Fenster, Pixel-Grafik, Physik, Greifen & Werfen |
| `CatWindow.cs` | transparentes, randloses Fenster, immer im Vordergrund |
| `App.cs` | Start, Tray-Icon, Kontextmenü, sauberes Beenden |
| `install.sh` | Installation für den aktuellen Benutzer (Linux) |
| `Program.cs` | Einstiegspunkt, X11-Optionen, `--debug`-Ausgabe |

Neue Verhalten kommen als weitere `…Scene`-Methode in `CatBrain` dazu.
Neue Animationen entstehen mit dem Python-Generator aus dem Asset-Paket.
