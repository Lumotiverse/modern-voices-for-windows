<#
Modern Voices - uninstaller. Removes the voices (64- and 32-bit), the engine's
registration and its certificate's trust, the Start menu folder, the Installed apps entry, the
program's folder (Modern Voices Config and the Reader with it) and the Reader's saved texts. Nothing else is touched.
#>
param([switch]$NoPause)

$ErrorActionPreference = 'Stop'
Set-Location $env:TEMP   # out of the folder being deleted
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$isAdmin = (New-Object Security.Principal.WindowsPrincipal $identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) {
    $forward = "-NoProfile -ExecutionPolicy Bypass -File `"$($MyInvocation.MyCommand.Path)`""
    if ($NoPause) { $forward += ' -NoPause' }
    Start-Process powershell.exe -Verb RunAs -WorkingDirectory $env:TEMP -ArgumentList $forward
    exit
}

$AppName = 'Modern Voices'      # (0.25.5: the Start menu folder's and registry keys' name)
$Clsid = '{F9857585-FF01-467B-84C0-D6CA4E0572D2}'
# Where it is installed: Installed apps' entry says; else the folder this script is in, if it is the
# program's. Only a folder named Modern Voices with the engine in it is ever deleted.
$App = $null
$entry = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows'
if (Test-Path $entry) { $App = (Get-ItemProperty $entry).InstallLocation }
if (-not $App) { $App = Split-Path (Split-Path $MyInvocation.MyCommand.Path -Parent) -Parent }
$App = $App.TrimEnd('\')
$isOurs = ((Split-Path $App -Leaf) -eq 'Modern Voices') -and (Test-Path (Join-Path $App 'engine'))
$Cer = Join-Path $App 'engine\modern_voices.cer'

Write-Host "Uninstalling Modern Voices" -ForegroundColor Cyan
try {
    # Modern Voices Config, if it is open, is closed (its file is about to be deleted).
    foreach ($open in @(Get-Process 'ModernVoicesConfig' -ErrorAction SilentlyContinue)) {
        try { $open.Kill(); [void]$open.WaitForExit(5000) } catch { }
    }
    # (0.21.0) The Reader, often running hidden by the clock, is told to end (--quit), then any left is ended.
    $readerExe = Join-Path $App 'reader\ModernVoicesReader.exe'
    if ((Test-Path $readerExe) -and @(Get-Process 'ModernVoicesReader' -ErrorAction SilentlyContinue).Count -gt 0) {
        try {
            $quit = Start-Process $readerExe -ArgumentList '--quit' -PassThru -WindowStyle Hidden
            if (-not $quit.WaitForExit(10000)) { try { $quit.Kill() } catch { } }
        } catch { }
        foreach ($open in @(Get-Process 'ModernVoicesReader' -ErrorAction SilentlyContinue)) {
            try { $open.Kill(); [void]$open.WaitForExit(5000) } catch { }
        }
    }
    foreach ($tokens in 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Speech\Voices\Tokens') {
        if (-not (Test-Path $tokens)) { continue }
        foreach ($key in Get-ChildItem $tokens) {
            if ((Get-ItemProperty $key.PSPath).ModernVoice -eq 1) {
                Remove-Item $key.PSPath -Recurse -Force
                Write-Host "removed voice $($key.PSChildName)"
            }
        }
    }
    foreach ($class in "HKLM:\SOFTWARE\Classes\CLSID\$Clsid", "HKLM:\SOFTWARE\WOW6432Node\Classes\CLSID\$Clsid") {
        if (Test-Path $class) { Remove-Item $class -Recurse -Force }
    }
    Write-Host 'engine registration removed'
    if (Test-Path $Cer) {
        $thumbprint = (New-Object Security.Cryptography.X509Certificates.X509Certificate2 $Cer).Thumbprint
        foreach ($store in 'Root', 'TrustedPublisher') {
            & "$env:SystemRoot\System32\certutil.exe" -delstore $store $thumbprint | Out-Null
        }
        Write-Host 'engine certificate no longer trusted'
    }
    foreach ($key in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows', 'HKLM:\SOFTWARE\Modern Voices') {
        if (Test-Path $key) { Remove-Item $key -Recurse -Force }
    }
    # The settings: speed, pauses, output volume, pronunciation rules, each voice's own.
    $settingsFolder = Join-Path $env:ProgramData 'Modern Voices'      # (0.25.4: the settings folder's own name)
    if (Test-Path $settingsFolder) { Remove-Item $settingsFolder -Recurse -Force -ErrorAction SilentlyContinue }
    # The Reader's texts and place, and the theme chosen (this Windows user's).
    $readerData = Join-Path $env:APPDATA 'Modern Voices Reader'
    if (Test-Path $readerData) { Remove-Item $readerData -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path 'HKCU:\Software\Modern Voices') { Remove-Item 'HKCU:\Software\Modern Voices' -Recurse -Force }
    # The logs and left-over temporary files (this Windows user's, 0.18.23): the engine's log wherever it
    # could be written (see engine\src\log.rs), Config's start-up times (written by 0.18.23 to 0.19.1), downloads in progress, the voice list
    # and samples Config fetched, the Reader's temporary audio and screen grabs.
    $leftovers = @(
        (Join-Path $env:LOCALAPPDATA 'ModernVoices'),
        (Join-Path $env:USERPROFILE 'AppData\LocalLow\ModernVoices'),
        (Join-Path $env:TEMP 'ModernVoices'),
        (Join-Path $env:PUBLIC 'ModernVoices'),
        (Join-Path $env:TEMP 'ModernVoicesConfig-start.log'),
        (Join-Path $env:TEMP 'modernvoices_catalogue.json'))
    foreach ($leftover in $leftovers) {
        if ($leftover -and (Test-Path $leftover)) { Remove-Item $leftover -Recurse -Force -ErrorAction SilentlyContinue }
    }
    foreach ($pattern in 'modernvoices_sample_*', 'ModernVoicesReader-*') {
        Get-ChildItem $env:TEMP -Filter $pattern -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
    }
    Write-Host 'logs and temporary files removed'
    $menu = Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\$AppName"
    if (Test-Path $menu) { Remove-Item $menu -Recurse -Force }
    if (-not $isOurs) {
        Write-Host "Not deleting $App (it isn't the program's folder)." -ForegroundColor Yellow
    } elseif (Test-Path $App) {
        # A file can be held for a moment (a virus scanner looking at it, a program just closed): tried a few times.
        foreach ($attempt in 1..6) {
            Remove-Item $App -Recurse -Force -ErrorAction SilentlyContinue
            if (-not (Test-Path $App)) { break }
            Start-Sleep -Milliseconds 1500
        }
        if (Test-Path $App) {
            Write-Host "Could not remove all of ${App}: a program still has one of its files open (the engine, if it is speaking, or the Reader). Close programs that speak and the Reader (or restart), then delete the folder." -ForegroundColor Yellow
            Get-ChildItem $App -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 8 | ForEach-Object { Write-Host "  still there: $($_.FullName)" }
        } else {
            Write-Host "removed $App"
        }
    }
    Write-Host 'Done.' -ForegroundColor Green
} catch {
    Write-Host "Stopped: $($_.Exception.Message)" -ForegroundColor Red
}
if (-not $NoPause) { Read-Host 'Press Enter to close' | Out-Null }
