# Installs CocoPilot for the current user on Windows (no admin rights needed).
#   powershell -ExecutionPolicy Bypass -File install.ps1                 install + autostart
#   powershell -ExecutionPolicy Bypass -File install.ps1 -NoAutostart    without autostart
#   powershell -ExecutionPolicy Bypass -File install.ps1 -Uninstall      remove everything
param(
    [switch]$NoAutostart,
    [switch]$Uninstall
)
$ErrorActionPreference = 'Stop'

$AppDir    = Join-Path $env:LOCALAPPDATA 'Programs\CocoPilot'
$StartMenu = Join-Path ([Environment]::GetFolderPath('Programs')) 'CocoPilot.lnk'
$Startup   = Join-Path ([Environment]::GetFolderPath('Startup')) 'CocoPilot.lnk'

function Stop-Coco {
    Get-Process -Name CocoPilot -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

if ($Uninstall) {
    Stop-Coco
    Remove-Item $AppDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $StartMenu, $Startup -Force -ErrorAction SilentlyContinue
    Write-Host 'CocoPilot wurde entfernt.'
    return
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'dotnet fehlt. Installieren mit: winget install Microsoft.DotNet.SDK.10'
}

$rid = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') { 'win-arm64' } else { 'win-x64' }

Write-Host "Baue CocoPilot ($rid) ..."
Stop-Coco
dotnet publish "$PSScriptRoot\CocoPilot.csproj" -c Release -r $rid -o $AppDir --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'Der Build ist fehlgeschlagen.' }

$exe = Join-Path $AppDir 'CocoPilot.exe'
$shell = New-Object -ComObject WScript.Shell
function New-Shortcut([string]$Path) {
    $link = $shell.CreateShortcut($Path)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $AppDir
    $link.Description = 'Coco, die Katze auf deinem Desktop'
    $link.Save()
}

New-Shortcut $StartMenu
if ($NoAutostart) {
    Remove-Item $Startup -Force -ErrorAction SilentlyContinue
} else {
    New-Shortcut $Startup
}

Write-Host "Fertig! CocoPilot ist installiert in $AppDir"
if (-not $NoAutostart) { Write-Host 'Coco startet ab jetzt automatisch nach dem Anmelden.' }
Write-Host 'Jetzt starten: im Startmenue "CocoPilot" suchen.'
