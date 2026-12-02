<#
.SYNOPSIS
    Automatischer End-to-End-Test des Installers (Windows).

.DESCRIPTION
    - installiert unbeaufsichtigt "nur für den aktuellen Benutzer"
    - prüft Programmdateien, Startmenü-/Desktop-Verknüpfung und die .bsr-Dateizuordnung
    - öffnet eine Beispiel-Aufnahme wie per Doppelklick und prüft, dass die App sie lädt
    - deinstalliert wieder und prüft, dass alles entfernt wurde
    - optional: Screenshots von App und Setup-Assistent

    Achtung: Installiert und deinstalliert Better Steps Recorder für den aktuellen Benutzer.
    Gedacht für CI oder eine Test-VM.

.EXAMPLE
    pwsh installer\test-installer.ps1 -SetupPath installer\output\BetterStepsRecorder-Setup-2026.12.2.0.exe -ScreenshotDir installer\output\screenshots
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [string]$ScreenshotDir
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$AppName     = 'Better Steps Recorder'
$ExeName     = 'BetterStepsRecorder.exe'
$ProcessName = 'BetterStepsRecorder'
$ProgId      = 'BetterStepsRecorder.Recording'
$UninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{A330258C-04FC-4546-9362-9166C778AA13}_is1'
$InstallDir  = Join-Path $env:LOCALAPPDATA "Programs\$AppName"
$SpoolRoot   = Join-Path $env:LOCALAPPDATA 'BetterStepsRecorder\spool'
$IsCI        = [bool]$env:GITHUB_ACTIONS

$SetupPath = (Resolve-Path $SetupPath).Path
$failures  = New-Object System.Collections.Generic.List[string]
$passed    = New-Object System.Collections.Generic.List[string]

function Report([string]$Name, [bool]$Ok, [string]$Detail = '') {
    $text = if ($Detail) { "$Name – $Detail" } else { $Name }
    if ($Ok) {
        Write-Host "[OK]     $text" -ForegroundColor Green
        $passed.Add($Name)
    } else {
        Write-Host "[FEHLER] $text" -ForegroundColor Red
        $failures.Add($Name)
        if ($IsCI) { Write-Host "::error title=Installer-Test FEHLER::$text" }
    }
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 500
    }
    return [bool](& $Condition)
}

function Save-Screenshot([string]$Name) {
    if (-not $ScreenshotDir) { return }
    try {
        New-Item -ItemType Directory -Force -Path $ScreenshotDir | Out-Null
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $bounds = [System.Windows.Forms.SystemInformation]::VirtualScreen
        $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($bounds.Left, $bounds.Top, 0, 0, $bmp.Size)
        $path = Join-Path $ScreenshotDir "$Name.png"
        $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        Write-Host "Screenshot gespeichert: $path"
    } catch {
        Write-Host "Screenshot '$Name' nicht möglich: $($_.Exception.Message)"
    }
}

function Get-DefaultValue([string]$Key) {
    if (-not (Test-Path $Key)) { return $null }
    return (Get-Item $Key).GetValue('')
}

function New-SampleRecording([string]$Path, [guid]$EventId) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem, System.Drawing
    $bmp = New-Object System.Drawing.Bitmap 480, 270
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::FromArgb(15, 52, 96))
    $g.FillEllipse([System.Drawing.Brushes]::Crimson, 215, 110, 50, 50)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()

    $recordEvent = [ordered]@{
        ID              = $EventId.ToString()
        CreationTime    = (Get-Date).ToString('s')
        WindowTitle     = 'Testfenster'
        ApplicationName = 'explorer'
        Step            = 1
        EventType       = 'Left Click'
        Screenshotb64   = [Convert]::ToBase64String($ms.ToArray())
        _StepText       = 'In explorer: Linksklick auf Schaltfläche „Test“'
        ElementName     = 'Test'
        ElementType     = 'Button'
    }
    $json = $recordEvent | ConvertTo-Json -Compress

    if (Test-Path $Path) { Remove-Item $Path -Force }
    $zip = [System.IO.Compression.ZipFile]::Open($Path, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $entry = $zip.CreateEntry("events/event_$EventId.json")
        $writer = New-Object System.IO.StreamWriter($entry.Open(), (New-Object System.Text.UTF8Encoding $false))
        $writer.Write($json)
        $writer.Dispose()
    } finally {
        $zip.Dispose()
    }
}

Write-Host "Teste $SetupPath"
Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Stop-Process -Force

# ── 1. Unbeaufsichtigte Installation ────────────────────────────────────────
$log = Join-Path $env:TEMP 'bsr-setup.log'
$proc = Start-Process -FilePath $SetupPath -PassThru -Wait -ArgumentList @(
    '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER',
    '/TASKS="desktopicon,fileassoc"', "/LOG=`"$log`"")
Report 'Installation' ($proc.ExitCode -eq 0) "Exitcode $($proc.ExitCode)"
if ($proc.ExitCode -ne 0 -and (Test-Path $log)) { Get-Content $log -Tail 40 }

$exe = Join-Path $InstallDir $ExeName
Report 'Programmdatei installiert' (Test-Path $exe) $exe
Report 'Deinstallationsprogramm vorhanden' (Test-Path (Join-Path $InstallDir 'unins000.exe'))
Report '.NET-Laufzeit mitgeliefert' (Test-Path (Join-Path $InstallDir 'coreclr.dll'))

$startMenuLink = Join-Path ([Environment]::GetFolderPath('Programs')) "$AppName.lnk"
$desktopLink   = Join-Path ([Environment]::GetFolderPath('Desktop')) "$AppName.lnk"
Report 'Startmenü-Verknüpfung' (Test-Path $startMenuLink) $startMenuLink
Report 'Desktop-Verknüpfung' (Test-Path $desktopLink) $desktopLink

$assoc = Get-DefaultValue 'HKCU:\Software\Classes\.bsr'
$command = Get-DefaultValue "HKCU:\Software\Classes\$ProgId\shell\open\command"
Report 'Dateizuordnung .bsr' ($assoc -eq $ProgId) "$assoc"
Report 'Öffnen-Befehl' ([bool]($command -like "*$ExeName*%1*")) "$command"

$displayVersion = $null
if (Test-Path $UninstallKey) { $displayVersion = (Get-ItemProperty $UninstallKey).DisplayVersion }
Report 'Eintrag in "Apps & Features"' ([bool]$displayVersion) "Version $displayVersion"

# ── 2. Beispiel-Aufnahme wie per Doppelklick öffnen ─────────────────────────
$eventId = [guid]::NewGuid()
$sample = Join-Path $env:TEMP 'Beispiel-Aufnahme.bsr'
New-SampleRecording -Path $sample -EventId $eventId
Start-Process -FilePath $sample   # nutzt die Dateizuordnung

$started = Wait-Until { $p = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue; [bool]($p | Where-Object { $_.MainWindowHandle -ne 0 }) } 30
$appProcess = Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Select-Object -First 1
Report 'App startet (Fenster sichtbar)' $started ($(if ($appProcess) { "Titel: $($appProcess.MainWindowTitle)" } else { '' }))

$spoolFile = "$($eventId.ToString('N')).png"
$loaded = Wait-Until { [bool](Get-ChildItem -Path $SpoolRoot -Recurse -Filter $spoolFile -ErrorAction SilentlyContinue) } 20
Report 'Aufnahme per Doppelklick geöffnet' $loaded

Start-Sleep -Seconds 2
Save-Screenshot 'app-mit-beispielaufnahme'

$stillRunning = [bool](Get-Process -Name $ProcessName -ErrorAction SilentlyContinue)
Report 'App läuft stabil' $stillRunning

foreach ($p in @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue)) {
    [void]$p.CloseMainWindow()
}
if (-not (Wait-Until { -not (Get-Process -Name $ProcessName -ErrorAction SilentlyContinue) } 15)) {
    Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Stop-Process -Force
}

# ── 3. Unbeaufsichtigte Deinstallation ──────────────────────────────────────
$uninstaller = Join-Path $InstallDir 'unins000.exe'
if (Test-Path $uninstaller) {
    $u = Start-Process -FilePath $uninstaller -PassThru -Wait -ArgumentList @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
    $removed = Wait-Until { -not (Test-Path $exe) } 60
    Report 'Deinstallation' ($removed -and $u.ExitCode -eq 0) "Exitcode $($u.ExitCode)"
    Report 'Verknüpfungen entfernt' (-not (Test-Path $startMenuLink) -and -not (Test-Path $desktopLink))
    Report 'Dateizuordnung entfernt' (-not (Test-Path "HKCU:\Software\Classes\$ProgId"))
    Report 'Eintrag in "Apps & Features" entfernt' (-not (Test-Path $UninstallKey))
} else {
    Report 'Deinstallation' $false 'unins000.exe fehlt'
}

# ── 4. Screenshot des Setup-Assistenten (nur zur Ansicht) ───────────────────
if ($ScreenshotDir) {
    $wizard = Start-Process -FilePath $SetupPath -PassThru -ArgumentList @('/CURRENTUSER', '/LANG=de')
    Start-Sleep -Seconds 8
    Save-Screenshot 'setup-willkommen'
    $setupName = [IO.Path]::GetFileNameWithoutExtension($SetupPath)
    Get-Process | Where-Object { $_.ProcessName -like "$setupName*" } | Stop-Process -Force -ErrorAction SilentlyContinue
    if (-not $wizard.HasExited) { $wizard | Stop-Process -Force -ErrorAction SilentlyContinue }
}

Remove-Item $sample -Force -ErrorAction SilentlyContinue

Write-Host ''
if ($IsCI -and $passed.Count -gt 0) {
    # Eine Zusammenfassung statt vieler Einzelmeldungen (GitHub zeigt nur 10 Hinweise pro Schritt)
    Write-Host "::notice title=Installer-Test $($passed.Count) von $($passed.Count + $failures.Count) bestanden::$($passed -join ' ✓ ')"
}
if ($failures.Count -gt 0) {
    Write-Host "Installer-Test: $($failures.Count) Fehler: $($failures -join ', ')" -ForegroundColor Red
    exit 1
}
Write-Host 'Installer-Test: alles in Ordnung.' -ForegroundColor Green
