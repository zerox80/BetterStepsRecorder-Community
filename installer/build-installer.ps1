<#
.SYNOPSIS
    Baut den Windows-Installer für Better Steps Recorder.

.DESCRIPTION
    1. Veröffentlicht die App eigenständig für win-x64 (inkl. .NET-Laufzeit – auf dem
       Zielrechner muss nichts zusätzlich installiert werden).
    2. Lädt bei Bedarf Inno Setup 7 (NuGet-Paket Tools.InnoSetup) herunter und prüft dessen SHA-256.
    3. Kompiliert installer\BetterStepsRecorder.iss.

    Ergebnis in installer\output:
      BetterStepsRecorder-Setup-<Version>.exe      (Installer)
      BetterStepsRecorder-Portable-<Version>.zip   (ohne Installation nutzbar)

.PARAMETER Version
    Überschreibt die Version aus der .csproj (z. B. 2026.12.2.0).

.PARAMETER SignCommand
    Optional: Befehl zum Signieren, $f steht für die Datei. Beispiel:
    'signtool sign /fd sha256 /a /tr http://timestamp.digicert.com /td sha256 $f'

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
#>
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Configuration = 'Release',
    [string]$SignCommand,
    [switch]$SkipPortableZip
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Inno Setup 7 aus NuGet (fest gepinnt + Prüfsumme)
$InnoSetupVersion = '7.1.1'
$InnoSetupSha256  = '116CC1548C861F2F9BB9AEF9B3017ED834E49804B6435853A8B6BA2E8F76BA67'

$InstallerDir = $PSScriptRoot
$RepoRoot     = Split-Path $InstallerDir -Parent
$Project      = Join-Path $RepoRoot 'src\BetterStepsRecorder\BetterStepsRecorder.csproj'
$IssFile      = Join-Path $InstallerDir 'BetterStepsRecorder.iss'
$PublishDir   = Join-Path $InstallerDir 'build\app'
$OutputDir    = Join-Path $InstallerDir 'output'
$ToolsDir     = Join-Path $InstallerDir 'tools'

function Write-Step([string]$Message) {
    Write-Host ''
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Get-InnoCompiler {
    $packageDir = Join-Path $ToolsDir "Tools.InnoSetup.$InnoSetupVersion"
    $iscc = Join-Path $packageDir 'tools\ISCC.exe'
    if (Test-Path $iscc) { return $iscc }

    Write-Step "Inno Setup $InnoSetupVersion herunterladen (NuGet)"
    New-Item -ItemType Directory -Force -Path $ToolsDir | Out-Null
    $zip = Join-Path $ToolsDir "tools.innosetup.$InnoSetupVersion.zip"
    $url = "https://api.nuget.org/v3-flatcontainer/tools.innosetup/$InnoSetupVersion/tools.innosetup.$InnoSetupVersion.nupkg"
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing

    $hash = (Get-FileHash -Path $zip -Algorithm SHA256).Hash
    if ($hash -ne $InnoSetupSha256) {
        Remove-Item $zip -Force
        throw "Prüfsumme des Inno-Setup-Pakets stimmt nicht (erwartet $InnoSetupSha256, erhalten $hash)."
    }

    if (Test-Path $packageDir) { Remove-Item $packageDir -Recurse -Force }
    Expand-Archive -Path $zip -DestinationPath $packageDir -Force
    Remove-Item $zip -Force
    if (-not (Test-Path $iscc)) { throw "ISCC.exe wurde im Paket nicht gefunden: $iscc" }
    return $iscc
}

# ── Voraussetzungen ─────────────────────────────────────────────────────────
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'Das .NET SDK 10 wurde nicht gefunden. Download: https://dotnet.microsoft.com/download/dotnet/10.0'
}

if (-not $Version) {
    $Version = (& dotnet msbuild $Project -nologo -getProperty:Version | Out-String).Trim()
}
if ($Version -notmatch '^\d+(\.\d+){1,3}$') {
    throw "Ungültige Version '$Version' (erwartet z. B. 2026.12.2.0)."
}
Write-Step "Better Steps Recorder $Version"

# ── 1. App veröffentlichen ──────────────────────────────────────────────────
Write-Step 'App veröffentlichen (eigenständig, win-x64)'
if (Test-Path $PublishDir) { Remove-Item $PublishDir -Recurse -Force }
& dotnet publish $Project -c $Configuration -r win-x64 --self-contained true `
    -p:DebugType=none -p:Version=$Version -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish ist fehlgeschlagen.' }

$exe = Join-Path $PublishDir 'BetterStepsRecorder.exe'
if (-not (Test-Path $exe)) { throw "Die veröffentlichte App fehlt: $exe" }

# ── 2. Installer kompilieren ────────────────────────────────────────────────
$iscc = Get-InnoCompiler
Write-Step 'Installer kompilieren (Inno Setup)'
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$isccArgs = @("/DAppVersion=$Version", "/DSourceDir=$PublishDir", "/DOutputDir=$OutputDir")
if ($SignCommand) {
    $isccArgs += "/Sbsrsign=$SignCommand"
    $isccArgs += '/DSignTool=bsrsign'
}
$isccArgs += $IssFile
& $iscc @isccArgs
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup: Kompilierung fehlgeschlagen.' }

$setup = Join-Path $OutputDir "BetterStepsRecorder-Setup-$Version.exe"
if (-not (Test-Path $setup)) { throw "Installer wurde nicht erzeugt: $setup" }

# ── 3. Portable ZIP ─────────────────────────────────────────────────────────
$portable = Join-Path $OutputDir "BetterStepsRecorder-Portable-$Version.zip"
if (-not $SkipPortableZip) {
    Write-Step 'Portable ZIP erstellen'
    if (Test-Path $portable) { Remove-Item $portable -Force }
    Compress-Archive -Path (Join-Path $PublishDir '*') -DestinationPath $portable -CompressionLevel Optimal
}

# ── Zusammenfassung ─────────────────────────────────────────────────────────
Write-Step 'Fertig'
foreach ($file in @($setup, $portable)) {
    if (Test-Path $file) {
        $item = Get-Item $file
        $sha = (Get-FileHash $file -Algorithm SHA256).Hash
        Write-Host ("  {0}  ({1:N1} MB)" -f $item.FullName, ($item.Length / 1MB))
        Write-Host "    SHA-256: $sha"
    }
}
