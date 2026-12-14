# CocoPilot 🐱

Coco wohnt auf deinem Desktop: Sie schaut ab und zu über die Taskleiste, läuft vorbei,
putzt sich (gelegentlich auch mit Bein in der Luft), schläft ein, reagiert auf die Maus, jagt sie ab und zu ein paar Sekunden lang
und spielt mit einem Wollknäuel. Was sie tut, hängt von der Tageszeit ab.

## Installieren

CocoPilot läuft unter **Linux, Windows und macOS**. Installiert wird immer nur für deinen
Benutzer, Administrator- bzw. Root-Rechte brauchst du nicht.

### 1. .NET SDK 10 installieren (einmalig)

| System | Befehl |
|---|---|
| Fedora | `sudo dnf install dotnet-sdk-10.0` |
| Ubuntu / Debian | `sudo apt install dotnet-sdk-10.0` (sonst: [Microsoft-Anleitung](https://learn.microsoft.com/dotnet/core/install/linux)) |
| Arch | `sudo pacman -S dotnet-sdk` |
| Windows | `winget install Microsoft.DotNet.SDK.10` (danach ein neues Terminal öffnen) |
| macOS | `brew install --cask dotnet-sdk` oder Installer von [dotnet.microsoft.com](https://dotnet.microsoft.com/download) |

Prüfen: `dotnet --version` zeigt `10.x`.

### 2. CocoPilot herunterladen

```bash
git clone https://github.com/Schmo1/CocoPilot.git
cd CocoPilot
```

Ohne Git: auf GitHub **Code → Download ZIP**, entpacken und im Terminal in den Ordner wechseln.

### 3. Installieren

#### Linux

```bash
./install.sh                  # mit Autostart
./install.sh --no-autostart   # ohne Autostart
./install.sh --uninstall      # wieder entfernen
```

- Programm: `~/.local/opt/cocopilot/CocoPilot`
- Startmenü-Eintrag „CocoPilot“ (unter „Spiele“), Terminal-Befehl `cocopilot`
- Autostart: `~/.config/autostart/cocopilot.desktop`

#### Windows

In PowerShell im CocoPilot-Ordner:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1                # mit Autostart
powershell -ExecutionPolicy Bypass -File install.ps1 -NoAutostart   # ohne Autostart
powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall     # wieder entfernen
```

- Programm: `%LOCALAPPDATA%\Programs\CocoPilot\CocoPilot.exe`
- Startmenü-Eintrag „CocoPilot“
- Autostart: Verknüpfung im Autostart-Ordner (`Win + R` → `shell:startup`)

#### macOS

```bash
./install-macos.sh                  # mit Autostart
./install-macos.sh --no-autostart   # ohne Autostart
./install-macos.sh --uninstall      # wieder entfernen
```

- Programm: `~/Applications/CocoPilot.app` (Apple Silicon und Intel werden automatisch erkannt)
- Starten: `open ~/Applications/CocoPilot.app` oder im Finder/Launchpad
- Autostart: `~/Library/LaunchAgents/cocopilot.plist`

Nach Änderungen am Code einfach das Installationsskript noch einmal ausführen.
Nach etwa **3 Sekunden** taucht Coco zum ersten Mal auf. Danach kommt sie alle 10–25 Minuten
(morgens etwas öfter, nachts seltener). Gesteuert wird sie über das Katzen-Icon im
Infobereich (Windows), in der Systemleiste (Linux) bzw. in der Menüleiste (macOS).

### Nur ausprobieren, ohne Installation

```bash
dotnet run
```

### Optionen

Die Optionen funktionieren mit `dotnet run -- …` und genauso mit dem installierten Programm
(z. B. `cocopilot --pause 20-40`).

```bash
dotnet run -- --demo          # Coco kommt alle 5–15 Sekunden (zum Testen)
dotnet run -- --scale 4       # größer (Standard: 3)
dotnet run -- --taskbar 48    # Höhe der Taskleiste in Pixeln, falls sie nicht erkannt wird
dotnet run -- --debug         # protokolliert Szenen, Bildschirmdaten und Maus-Ereignisse auf der Konsole
dotnet run -- --pause 20-40   # Pause zwischen zwei Auftritten in Minuten (Standard: 10-25)
dotnet run -- --no-chase      # Coco jagt die Maus nicht von selbst (für diesen Start)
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
| Tray-Icon | Vorbeischauen, Besuch, Nickerchen, Maus jagen, Wollknäuel werfen, „Maus von selbst jagen“ (ein/aus), Pause, Beenden |

### Tageszeit

| Zeit | Coco … |
|---|---|
| Morgen (6–10 Uhr) | kommt öfter, putzt sich gründlich, ist verspielt (Maus, Wolle) |
| Tag (10–18 Uhr) | normal |
| Abend (18–22 Uhr) | ruhiger, macht öfter ein Nickerchen |
| Nacht (22–6 Uhr) | kommt selten, schaut nur vorbei oder schläft, spielt nicht |

Mausjagd und Wollknäuel teilen sich eine Pause: Von selbst wird höchstens alle 8 Minuten gespielt
(über das Menü jederzeit).

Ob Coco die Maus von selbst jagt, schaltest du im Tray-Menü mit **„Maus von selbst jagen“** ein und aus.
Die Einstellung bleibt nach einem Neustart erhalten (`~/.config/CocoPilot/settings.txt`, unter Windows
`%APPDATA%\CocoPilot\settings.txt`). „Maus jagen“ im Menü funktioniert immer.

## Als fertiges Programm veröffentlichen

```bash
dotnet publish CocoPilot.csproj -c Release -r linux-x64 -o publish/linux
dotnet publish CocoPilot.csproj -c Release -r win-x64   -o publish/windows
dotnet publish CocoPilot.csproj -c Release -r osx-arm64 -o publish/macos   # Intel-Mac: osx-x64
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

## Hinweise für Windows

- Coco sitzt auf der Taskleiste (erkannt über `WorkingArea`). Steht die Taskleiste seitlich
  oder oben, sitzt Coco am unteren Bildschirmrand.
- Das Tray-Icon landet oft im ausgeblendeten Bereich (Pfeil `^` neben der Uhr). Dort kannst du es
  auf die Taskleiste ziehen.
- Windows Defender SmartScreen meldet sich nicht, weil du das Programm selbst baust.

## Hinweise für macOS

- Die „Taskleiste“ ist hier das **Dock**: Coco sitzt darauf. Ist das Dock ausgeblendet oder
  seitlich, sitzt sie am unteren Bildschirmrand.
- Coco hat **kein Dock-Symbol**. Sie wird über das Katzen-Icon in der Menüleiste gesteuert.
- Ein selbst gebautes Programm wird von Gatekeeper nicht blockiert. Hast du eine fertige
  `CocoPilot.app` von jemand anderem bekommen: Rechtsklick → **Öffnen**, oder
  `xattr -dr com.apple.quarantine CocoPilot.app`.
- Die Mausjagd liest nur die Mausposition. Dafür ist keine Bedienungshilfen-Freigabe nötig.

## Aufbau

| Datei | Aufgabe |
|---|---|
| `SpriteAtlas.cs` | lädt `Assets/coco_atlas.png` + `.json` (Frames und Zeiten) |
| `AnimationPlayer.cs` | spielt Animationen; Basis-Spur + Overlay (Schnurren, Miau) |
| `Settings.cs` | Menü-Einstellungen, die einen Neustart überleben (Mausjagd ein/aus) |
| `CatBrain.cs` | Szenen (Vorbeischauen, Besuch, Nickerchen, Mausjagd, Wollknäuel) und Maus-Reaktionen |
| `DayTime.cs` | Tageszeiten (Morgen, Tag, Abend, Nacht) |
| `PointerTracker.cs` | globale Mausposition (Windows: GetCursorPos, macOS: CoreGraphics, Linux: XQueryPointer / KWin) |
| `KWinPointerSource.cs` | Mausposition unter KDE Wayland über ein KWin-Skript und D-Bus |
| `YarnBall.cs` | Wollknäuel: eigenes Fenster, Pixel-Grafik, Physik, Greifen & Werfen |
| `CatWindow.cs` | transparentes, randloses Fenster, immer im Vordergrund |
| `App.cs` | Start, Tray-Icon, Kontextmenü, sauberes Beenden |
| `install.sh` / `install.ps1` / `install-macos.sh` | Installation für den aktuellen Benutzer (Linux / Windows / macOS) |
| `Program.cs` | Einstiegspunkt, X11- und macOS-Optionen, `--debug`-Ausgabe |

Neue Verhalten kommen als weitere `…Scene`-Methode in `CatBrain` dazu.
Neue Animationen entstehen mit dem Python-Generator aus dem Asset-Paket.
