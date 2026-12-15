<#
The build's end-to-end test of a packaged kit, on a Windows machine, in Windows PowerShell as users run
it: Modern Voices Config builds its window and its controls work (speakers, duplicate warning, sliders
saving to voice.json, Apply changes handing the ticked voices to the installer); install three voices (one a speaker of a multi-speaker voice); each speaks through
System.Speech (SAPI 5) in 64-bit and, when built, 32-bit PowerShell, reporting words and a bookmark, at
the loudness its voice.json sets (measured); a settings change takes effect, also in a process already
speaking; speed works; repair; change the voices (removed ones go); uninstall (nothing left).
#>
param([Parameter(Mandatory)][string]$Kit)

$ErrorActionPreference = 'Stop'
$Kit = (Resolve-Path $Kit).Path
# Installed somewhere other than Program Files, chosen as a person would choose a folder: the program
# makes its own folder inside it.
$InstallParent = 'C:\MV Test'
$App = Join-Path $InstallParent 'Modern Voices'
$Tokens64 = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens'
$Tokens32 = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Speech\Voices\Tokens'
$has32 = Test-Path (Join-Path $Kit 'engine\x86\modern_voices.dll')
$failures = New-Object System.Collections.Generic.List[string]

function Step([string]$Title) { Write-Host "`n=== $Title ===" -ForegroundColor Cyan }
function Check([bool]$Condition, [string]$What) {
    if ($Condition) { Write-Host "  ok   $What" -ForegroundColor Green }
    else { Write-Host "  FAIL $What" -ForegroundColor Red; $failures.Add($What) }
}
function Get-OurTokens([string]$Root) {
    if (-not (Test-Path $Root)) { return @() }
    return @(Get-ChildItem $Root | Where-Object { (Get-ItemProperty $_.PSPath).ModernVoice -eq 1 } | ForEach-Object { $_.PSChildName })
}
# Runs the installer with a time limit (a window waiting for a click would otherwise stop the build
# for hours), shows what it printed, and returns its exit code (-1 when it had to be stopped).
function Invoke-Install([string[]]$Arguments, [int]$Seconds = 1200) {
    $started = Get-Date
    $out = [System.IO.Path]::GetTempFileName(); $err = [System.IO.Path]::GetTempFileName()
    $quoted = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $Kit 'installer\Install.ps1')`"") +
        @($Arguments | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } })
    $run = Start-Process powershell.exe -ArgumentList $quoted -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
    $null = $run.Handle   # (without this, Windows PowerShell has no exit code to give afterwards)
    $finished = $run.WaitForExit($Seconds * 1000)
    if (-not $finished) { try { $run.Kill() } catch { } } else { $run.WaitForExit() }
    Get-Content $out, $err -ErrorAction SilentlyContinue | Out-Host
    Remove-Item $out, $err -ErrorAction SilentlyContinue
    $code = if ($finished) { $run.ExitCode } else { -1 }
    if (-not $finished) { Write-Host "  STOPPED after $Seconds s: it was waiting for something" -ForegroundColor Red }
    Write-Host ("  (exit code {0}, {1:N0} s)" -f $code, ((Get-Date) - $started).TotalSeconds)
    return $code
}
# Runs Modern Voices Config's own test (ModernVoicesConfig.exe --selftest FOLDER ...), with a time limit,
# shows its log, and returns its exit code: the number of failures (-1 when it had to be stopped).
function Invoke-ConfigTest([string]$Exe, [string[]]$Options = @(), [string]$Dir = '', [int]$Seconds = 300) {
    if (-not $Dir) { $Dir = Join-Path $env:TEMP ('mv-config-test-' + [guid]::NewGuid().ToString('N').Substring(0, 8)) }
    $started = Get-Date
    $log = Join-Path $Dir 'config-selftest.log'
    Remove-Item $log -ErrorAction SilentlyContinue
    if (-not (Test-Path $Exe)) { Write-Host "  $Exe is missing" -ForegroundColor Red; return -1 }
    $run = Start-Process $Exe -ArgumentList (@('--selftest', "`"$Dir`"") + $Options) -PassThru
    $null = $run.Handle
    $finished = $run.WaitForExit($Seconds * 1000)
    if (-not $finished) { try { $run.Kill() } catch { } } else { $run.WaitForExit() }
    if (Test-Path $log) { Get-Content $log | Out-Host } else { Write-Host '  (it wrote no log)' -ForegroundColor Red }
    $code = if ($finished) { $run.ExitCode } else { -1 }
    if (-not $finished) { Write-Host "  STOPPED after $Seconds s: it was waiting for something" -ForegroundColor Red }
    Write-Host ("  (exit code {0}, {1:N0} s)" -f $code, ((Get-Date) - $started).TotalSeconds)
    return $code
}
# Speaks with every voice (Test.ps1 -Quiet), checks words and bookmark, and returns the results by
# name; $Peaks maps a voice name to the peak it should reach (else 1, full; -1: as Piper made it, any
# level that is heard).
function Test-Speech([string]$PowerShell, [int]$Bits, [int]$Expected, [hashtable]$Peaks = @{}) {
    $lines = & $PowerShell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $App 'installer\Test.ps1') -Quiet 2>&1
    $results = @{}
    foreach ($line in $lines) {
        $text = [string]$line
        Write-Host "  $text"
        if ($text.StartsWith('{')) { $r = $text | ConvertFrom-Json; if ($r.name) { $results[$r.name] = $r } }
    }
    Check ($results.Count -eq $Expected) "$Bits-bit: $Expected voices listed (got $($results.Count))"
    foreach ($r in $results.Values) {
        Check (-not $r.error -and $r.seconds -gt 0.5) "$Bits-bit $($r.name): speaks ($($r.seconds) s of audio in $($r.ms) ms) $($r.error)"
        Check ($r.words -ge 7) "$Bits-bit $($r.name): word events ($($r.words), 9 words said)"
        Check ($r.bookmark -eq '7') "$Bits-bit $($r.name): bookmark event ('$($r.bookmark)')"
        $want = if ($Peaks.ContainsKey($r.name)) { $Peaks[$r.name] } else { 1 }
        # (A line is made as loud on the whole as the voice is set; its loudest moment comes near that, never over.)
        if ($want -lt 0) { Check ($r.peak -gt 0.05 -and $r.peak -le 1.01) "$Bits-bit $($r.name): loudness, peak $($r.peak) (Amplify off: as Piper made it)"; continue }
        Check ($r.peak -le $want + 0.01 -and $r.peak -ge $want * 0.6) "$Bits-bit $($r.name): loudness, peak $($r.peak) (set: $want)"
    }
    return $results
}
# The engine's verbose log (every call, fragment and sentence), shown at the end.
$logFolder = Join-Path $env:LOCALAPPDATA 'ModernVoices'
New-Item $logFolder -ItemType Directory -Force | Out-Null
New-Item (Join-Path $logFolder 'verbose') -ItemType File -Force | Out-Null
# (0.23.4, exact-timing stage 4c) The engine's own model run: every voice in every test is loaded and said with it
# instead of sherpa-onnx (so every check below tests it), and each process's first voice says "Hello, world." for the log.
# (0.24.0) On by default: the file MV-Speech-OFF (0.24.5; was exact-timing-off) turns it off (checks below), so none is left lying here.
Remove-Item (Join-Path $logFolder 'MV-Speech-OFF') -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $logFolder 'exact-timing-off') -Force -ErrorAction SilentlyContinue

$PS64 = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$PS32 = "$env:SystemRoot\SysWOW64\WindowsPowerShell\v1.0\powershell.exe"
$albaDir = Join-Path $App 'voices\en_GB-alba-medium'
$albaName = 'Alba (British)'
# The settings folder: what people change is kept here, where changing it needs no administrator.
$Data = Join-Path $env:ProgramData 'Modern Voices'      # (0.25.4: was 'Modern Voices for Windows')
$settingsFile = Join-Path $Data 'settings.json'
$rulesFile = Join-Path $Data 'dictionary.txt'

Step 'The "where to install" screen, and Modern Voices Config (before installing)'
# (Pictures of the installer's two windows go with the others.)
$env:MV_PICTURES = Join-Path (Split-Path (Resolve-Path $Kit).Path -Parent) 'screens'
$code = Invoke-Install @('-PickerSelfTest') 300
$env:MV_PICTURES = $null
Check ($code -eq 0) 'the "where to install" screen builds, makes its own folder in the one chosen, and offers the languages, each with its note'
$code = Invoke-ConfigTest (Join-Path $Kit 'config\ModernVoicesConfig.exe')
Check ($code -eq 0) "Modern Voices Config's window builds from the real catalogue; speakers and duplicate warning work"
# From here the kit is as a download leaves it: its programs carry Windows' "from the internet" mark (the
# installed copies must not: see Install-Engine). Only now, as nothing starts the kit's own programs after
# this: Start-Process on a marked program waits for ever at Windows' "Open file?" box.
foreach ($markedExe in @((Join-Path $Kit 'config\ModernVoicesConfig.exe'), (Join-Path $Kit 'reader\ModernVoicesReader.exe'))) {
    Set-Content -LiteralPath $markedExe -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3"
}

Step 'Install: Alba, Northern English Male, VCTK speaker p239'
$code = Invoke-Install @('-Voices', 'en_GB-alba-medium,en_GB-northern_english_male-medium,en_GB-vctk-medium#p239', '-Unattended', '-NoPause',
    '-Progress', '-InstallDir', $InstallParent, '-InstallLanguage', 'en_GB')
# A fresh install's language choice is left for Modern Voices Config (which takes it up when it first opens,
# and deletes it: taken away here, so that the tests below start from no choice).
$choiceFile = Join-Path $Data 'install-language.txt'
Check ((Test-Path $choiceFile) -and (Get-Content $choiceFile -Raw).Trim() -eq 'en_GB') 'the language chosen at install is left for Modern Voices Config (install-language.txt)'
Remove-Item $choiceFile -Force -ErrorAction SilentlyContinue
Check ((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows').InstallLocation -eq $App) "installed in the chosen folder ($App)"
$users = (New-Object Security.Principal.SecurityIdentifier 'S-1-5-32-545').Translate([Security.Principal.NTAccount]).Value
$rules = @((Get-Acl $App).Access)
$userWrite = @($rules | Where-Object { $_.IdentityReference.Value -eq $users -and
    ($_.FileSystemRights -band [Security.AccessControl.FileSystemRights]::Write) })
Write-Host ("  folder permissions: " + (($rules | ForEach-Object { "$($_.IdentityReference.Value): $($_.FileSystemRights)" }) -join '; '))
Check ($userWrite.Count -eq 0 -and @($rules | Where-Object { $_.IdentityReference.Value -eq $users }).Count -gt 0) 'outside Program Files: ordinary users can read the files, not change them'
$token = Get-ItemProperty (Join-Path $Tokens64 'ModernVoices_en_GB-alba-medium')
Check ($token.SettingsFile -eq $settingsFile -and (Test-Path $token.SettingsFile)) "voices point at the settings file ($($token.SettingsFile))"
$dataRules = @((Get-Acl $Data).Access)
$modify = [Security.AccessControl.FileSystemRights]::Modify
Check (@($dataRules | Where-Object { $_.IdentityReference.Value -eq $users -and ($_.FileSystemRights -band $modify) -eq $modify }).Count -gt 0 -and
    -not (Test-Path (Join-Path $App 'settings.json'))) 'the settings folder: every user may change the settings (Modern Voices Config needs no administrator); none are kept in the program folder'
Check ($code -eq 0) 'installer finished without errors'
Check ((Get-OurTokens $Tokens64).Count -eq 3) "3 voices for 64-bit programs ($((Get-OurTokens $Tokens64) -join ', '))"
if ($has32) { Check ((Get-OurTokens $Tokens32).Count -eq 3) '3 voices for 32-bit programs' }
$signature = Get-AuthenticodeSignature (Join-Path $App 'engine\x64\modern_voices.dll')
Check ($signature.Status -eq 'Valid') "64-bit engine signature trusted ($($signature.Status))"
$menu = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Modern Voices'
Check ((Test-Path "$menu\Modern Voices Config.lnk") -and (Test-Path "$menu\Modern Voices Repair.lnk") -and (Test-Path "$menu\Modern Voices Test.lnk")) 'Start menu: Modern Voices Config, Modern Voices Repair, Modern Voices Test'
$configExe = Join-Path $App 'config\ModernVoicesConfig.exe'
Check ((Test-Path $configExe) -and (Get-AuthenticodeSignature $configExe).Status -eq 'Valid') 'Modern Voices Config is installed, and signed by the build (trusted as the engine is)'
$stillMarked = @($configExe, (Join-Path $App 'reader\ModernVoicesReader.exe')) | Where-Object { Get-Item -LiteralPath $_ -Stream Zone.Identifier -ErrorAction SilentlyContinue }
Check ((Get-Item -LiteralPath (Join-Path $Kit 'config\ModernVoicesConfig.exe') -Stream Zone.Identifier -ErrorAction SilentlyContinue) -and @($stillMarked).Count -eq 0) "the kit's programs carried the `"from the internet`" mark; the installed ones don't"
$configLink = (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\Modern Voices Config.lnk")
Check ($configLink.TargetPath -eq $configExe -and -not $configLink.Arguments) "Start menu: Modern Voices Config starts the program itself ($($configLink.TargetPath))"
Check ((Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows').ModifyPath -eq "`"$configExe`"") "Installed apps' Modify opens Modern Voices Config"
Check (Test-Path (Join-Path $App 'catalogue.json')) 'the voice list is kept in the program folder (Modern Voices Config opens from it, without the internet)'
# (0.19.0) The installer's warm-up of Config's fonts: ends by itself (no log since 0.19.2).
$warmClock = [Diagnostics.Stopwatch]::StartNew()
$warmRun = Start-Process $configExe -ArgumentList '--warm' -PassThru -WindowStyle Hidden
$warmEnded = $warmRun.WaitForExit(90000)
Check ($warmEnded -and $warmRun.ExitCode -eq 0) "Config's warm-up (--warm) ends by itself ($($warmClock.ElapsedMilliseconds) ms)"
# (0.20.7) The Reader's warm-up, run by the installer beside Config's.
$readerWarmExe = Join-Path $App 'reader\ModernVoicesReader.exe'
$warmClock = [Diagnostics.Stopwatch]::StartNew()
$readerWarm = Start-Process $readerWarmExe -ArgumentList '--warm' -PassThru -WindowStyle Hidden
$readerWarmEnded = $readerWarm.WaitForExit(90000)
Check ($readerWarmEnded -and $readerWarm.ExitCode -eq 0) "the Reader's warm-up (--warm) ends by itself, with no window ($($warmClock.ElapsedMilliseconds) ms)"
Check (Test-Path (Join-Path $App 'installer\repair.ico')) "Repair's icon (the wrench) is installed"
$rulesText = if (Test-Path $rulesFile) { Get-Content $rulesFile -Raw } else { '' }
Check ($rulesText.Contains("1`tw`ti`t<3`tlove heart") -and $rulesText.Contains("1`tw`ti`t:D`tbig grin")) 'the pronunciation rules the program comes with (smileys) are in the list'
Check ($rulesText.Contains("1`tw`ti`tty`tthank you") -and $rulesText.Contains("1`tw`ti`twts`twant to sell") -and $rulesText.Contains("0`tw`ti`trn`tright now") -and $rulesText.Contains("0`tw`ti`tlf`tlooking for") -and
    @($rulesText -split "`n" | Where-Object { $_ -match '^[01]\t' }).Count -eq 37 -and @($rulesText -split "`n" | Where-Object { $_ -match '^0\t' }).Count -eq 4) 'chat and trade rules are in the list (37 rules in all; rn, np, wp and lf switched off)'
Check (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows') 'Installed apps entry'
$alba = Get-ItemProperty (Join-Path $Tokens64 'ModernVoices_en_GB-alba-medium\Attributes')
Check ($alba.Language -eq '809' -and $alba.Gender -eq 'Female') "Alba tagged British, female ($($alba.Language), $($alba.Gender))"
Check ((Get-Content (Join-Path $albaDir 'voice.json') -Raw) -match '"peak": 1,') 'voice.json: loudness set (Amplify MAX, 1.5x)'
$settingsText = Get-Content $settingsFile -Raw
$freshOk = ($settingsText -match '"speed_percent": 100' -and $settingsText -match '"sentence_ms": 600' -and $settingsText -match '"comma_ms": 200' -and $settingsText -match '"paragraph_ms": 1200' -and $settingsText -match '"output_percent": 50' -and ($settingsText -notmatch '"rhythm_percent"' -or $settingsText -match '"rhythm_percent": 65\b'))
Check $freshOk 'settings.json: speed 100%, sentence 600 ms, comma 200 ms, paragraph 1200 ms, output volume 50%, Rhythm 65% (or not written: the default)'
if (-not $freshOk) { Write-Host $settingsText }
# (The loudness checks below measure against a known level: every voice amplified to MAX, the output at 100%.)
. (Join-Path $App 'installer\VoiceConvert.ps1')
foreach ($voiceDir in Get-ChildItem (Split-Path $albaDir) -Directory) { Set-VoiceSettings $voiceDir.FullName 1 1.5 1 }
Set-OutputVolume $settingsFile 100

Step 'Speaking through System.Speech (SAPI 5), at the set loudness'
$normal = Test-Speech $PS64 64 3
if ($has32) { [void](Test-Speech $PS32 32 3) }

Step 'Modern Voices Config (installed voices: sliders save to voice.json)'
$code = Invoke-ConfigTest $configExe
Check ($code -eq 0) 'Modern Voices Config: sliders, pauses, nickname, pronunciation rules, default voice'

Step 'Settings take effect: volume, speed'
. (Join-Path $App 'installer\VoiceConvert.ps1')
Set-VoiceSettings $albaDir 0.5 1 1
[void](Test-Speech $PS64 64 3 @{ $albaName = 0.5 })
Set-VoiceSettings $albaDir 1 1.5 2
$slow = Test-Speech $PS64 64 3
$ratio = $slow[$albaName].seconds / $normal[$albaName].seconds
Check ($ratio -gt 1.45) ("length_scale 2: Alba {0:N2}x as long" -f $ratio)
Check ((Test-Path (Get-VoiceFile $albaDir)) -and (Get-VoiceFile $albaDir).StartsWith($Data)) "a voice's settings are kept in the settings folder ($(Get-VoiceFile $albaDir))"
Set-VoiceSettings $albaDir 1 1.5 1
# The output volume (for every voice): half, every voice comes out at half.
Set-OutputVolume $settingsFile 50
[void](Test-Speech $PS64 64 3 @{ $albaName = 0.5; 'Northern English Male (British)' = 0.5; 'VCTK p239 (British)' = 0.5 })
Set-OutputVolume $settingsFile 0
$silent = Test-Speech $PS64 64 3 @{ $albaName = 0; 'Northern English Male (British)' = 0; 'VCTK p239 (British)' = 0 }
Check ($silent[$albaName].seconds -gt 0.5) "output volume 0: the speech is still there (its words and timing), with no sound ($($silent[$albaName].seconds) s)"
Set-OutputVolume $settingsFile 100
Check ((Get-OutputVolume $settingsFile) -eq 100 -and (Get-GlobalSpeed $settingsFile) -eq 100) 'the output volume is back at 100%, the speed beside it untouched'

Step 'A speaker''s own settings (VCTK p239, of a voice of several speakers)'
$vctkDir = Join-Path $App 'voices\en_GB-vctk-medium'
$vctkName = 'VCTK p239 (British)'
$vctkToken = Get-ItemProperty (Join-Path $Tokens64 'ModernVoices_en_GB-vctk-medium_sp239')
Check ($null -ne $vctkToken.SpeakerId) "Windows has VCTK p239 as the model's speaker $($vctkToken.SpeakerId)"
$vctkNumber = [int]$vctkToken.SpeakerId
$vctkOther = $vctkNumber + 1
$vctkWas = Get-VoiceSettings $vctkDir
# Half as loud for p239; another speaker of the voice set quieter and slower still (not p239's business).
Set-SpeakerSettings $vctkDir $vctkNumber 0.5 1 1
Set-SpeakerSettings $vctkDir $vctkOther 0.2 1 2
$ownLoud = Test-Speech $PS64 64 3 @{ $vctkName = 0.5 }
$ratio = $ownLoud[$vctkName].seconds / $normal[$vctkName].seconds
Check ([math]::Abs($ratio - 1) -lt 0.15) ("another speaker's settings leave p239 alone: as long as before ({0:N2}x)" -f $ratio)
$vctkNow = Get-VoiceSettings $vctkDir
Check ($vctkNow.Peak -eq $vctkWas.Peak -and $vctkNow.Boost -eq $vctkWas.Boost -and $vctkNow.LengthScale -eq $vctkWas.LengthScale) "the voice's own settings are as they were (peak $($vctkNow.Peak), boost $($vctkNow.Boost), length_scale $($vctkNow.LengthScale))"
$read = Get-SpeakerSettings $vctkDir $vctkNumber
$readOther = Get-SpeakerSettings $vctkDir $vctkOther
$readNone = Get-SpeakerSettings $vctkDir ($vctkNumber + 2)
Check ($read.Stored -and $read.Peak -eq 0.5 -and $read.Boost -eq 1 -and $readOther.Peak -eq 0.2 -and $readOther.LengthScale -eq 2 -and -not $readNone.Stored -and $null -eq $readNone.Peak) "each speaker's block is read back as its own (p239 peak $($read.Peak), the other $($readOther.Peak), a third has none)"
# Half speed for p239 alone.
Set-SpeakerSettings $vctkDir $vctkNumber 1 1.5 2
$ownSlow = Test-Speech $PS64 64 3
$ratio = $ownSlow[$vctkName].seconds / $normal[$vctkName].seconds
$albaRatio = $ownSlow[$albaName].seconds / $normal[$albaName].seconds
# (0.19.11: a voice's own speed no longer stretches the pauses, which stay as set: so the whole is less than
# twice as long. p239's speech here has a large share of pause: 1.35x measured. Unchanged would be 1.0x.)
Check ($ratio -gt 1.25 -and [math]::Abs($albaRatio - 1) -lt 0.15) ("p239's own length_scale 2: p239 {0:N2}x as long, Alba {1:N2}x" -f $ratio, $albaRatio)
# Its block taken out: as the voice has it again.
Clear-SpeakerSettings $vctkDir $vctkNumber
Clear-SpeakerSettings $vctkDir $vctkOther
$vctkText = [System.IO.File]::ReadAllText((Get-VoiceFile $vctkDir))
Check ($vctkText -notmatch 'speaker_' -and $vctkText -notmatch ',\s*\}' -and $vctkText -match '"peak"') 'the blocks taken out, the voice''s own file is as before'
$ownGone = Test-Speech $PS64 64 3
$ratio = $ownGone[$vctkName].seconds / $normal[$vctkName].seconds
Check ([math]::Abs($ratio - 1) -lt 0.15) ("without a block p239 is as the voice has it: full loudness, {0:N2}x as long" -f $ratio)

Step 'Settings take effect in a program already speaking'
$lines = & $PS64 -NoProfile -ExecutionPolicy Bypass -File (Join-Path $App 'installer\Test.ps1') -Live $albaName -Dir $albaDir 2>&1
$lines | ForEach-Object { Write-Host "  $_" }
$liveResult = ($lines | Where-Object { ([string]$_).StartsWith('{') } | Select-Object -First 1) | ConvertFrom-Json
Check ($liveResult -and $liveResult.before -le 1.01 -and $liveResult.before -ge 0.6 -and [math]::Abs($liveResult.after / $liveResult.before - 0.5) -lt 0.12) "same process: peak $($liveResult.before), then $($liveResult.after) after the change"

Step 'Pauses: measured gaps'
$maleName = 'Northern English Male (British)'
function Measure-Speech([string]$Voice, [string]$Text, [int]$Rate = 0) {
    $b64 = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($Text))
    # (0.24.3) When it started: Windows reuses process ids, so the log lines of this measurement are those of its id
    # written from then on (an earlier process with the same id added its words once: 15 for 6).
    $started = (Get-Date).AddSeconds(-1)
    $line = & $PS64 -NoProfile -ExecutionPolicy Bypass -File (Join-Path $App 'installer\Test.ps1') -Measure $Voice -TextBase64 $b64 -Rate $Rate 2>&1 |
        Where-Object { ([string]$_).StartsWith('{') } | Select-Object -First 1
    Write-Host "    measured ($Voice, rate $Rate): $line" -ForegroundColor DarkGray
    $r = $line | ConvertFrom-Json
    $longest = if (@($r.gaps).Count) { (@($r.gaps) | Measure-Object -Maximum).Maximum } else { 0 }
    return [pscustomobject]@{ Seconds = [double]$r.seconds; Longest = [double]$longest; Tail = [double]$r.tail; Gaps = @($r.gaps); Crossings = [double]$r.crossings
        GapEnds = @($r.gap_ends); WordMs = @($r.word_ms); Pid = [int]$r.pid; Started = $started; Peak = [double]$r.peak; Marks = @($r.marks) }
}
function Check-Added([string]$What, $Without, $With, [double]$Expected, [double]$Slack) {
    # Without the gap, the silence where it goes can be too short to be counted as one (then there is one
    # gap more with it, and other silences in the sentence may be longer): it is taken as nothing, give or
    # take what a silence must be to count.
    $fresh = @($With.Gaps).Count -gt @($Without.Gaps).Count
    $baseline = if ($fresh) { 0 } else { $Without.Longest }
    $allowed = if ($fresh) { [math]::Max($Slack, 50) } else { $Slack }
    $added = $With.Longest - $baseline
    Check ([math]::Abs($added - $Expected) -le $allowed) ("{0}: +{1:N0} ms (expected {2:N0} +/- {3:N0}; the gap {4:N0} -> {5:N0} ms)" -f $What, $added, $Expected, $allowed, $baseline, $With.Longest)
}
# Piper varies its timing (noise_w) and its sound (noise_scale, which can put a faint breath inside a
# pause) a little each time it speaks: both off for these measurements, so that each "with" and
# "without" differ only by the gap. (Read when a voice loads: each measurement is a new process.)
function Set-Noise([string]$Dir, [string[]]$Values) {
    $path = Join-Path $Dir 'voice.json'
    $text = [System.IO.File]::ReadAllText($path)
    $was = @()
    $keys = @('noise_scale', 'noise_w')
    for ($i = 0; $i -lt 2; $i++) {
        $m = [regex]::Match($text, '"' + $keys[$i] + '"\s*:\s*(-?[0-9.]+)')
        $was += $m.Groups[1].Value
        $text = $text.Substring(0, $m.Groups[1].Index) + $Values[$i] + $text.Substring($m.Groups[1].Index + $m.Groups[1].Length)
    }
    [System.IO.File]::WriteAllText($path, $text)
    return ,$was
}
$maleDir = Join-Path $App 'voices\en_GB-northern_english_male-medium'
$albaNoise = Set-Noise $albaDir @('0', '0')
$maleNoise = Set-Noise $maleDir @('0', '0')
$vctkNoise = Set-Noise $vctkDir @('0', '0')
$two = 'Pulling in three. Watch the patrol on the left.'
$para = "Pulling in three.`nWatch the patrol on the left."
$comma = 'Pulling in three, watch the patrol on the left.'
$one = 'Watch the patrol on the left.'

# The gaps below are measured at 100% speed for every voice; 125% (as fast as rate +2) after.
Set-GlobalSpeed $settingsFile 100
Set-GlobalPauses $settingsFile 0 0 0
$base = Measure-Speech $albaName $two
$baseFast = Measure-Speech $albaName $two 5
$baseRate2 = Measure-Speech $albaName $two 2

# The pronunciation dictionary: a rule's replacement is what is said (heard here as longer speech) by
# the next program to speak; switched off, the speech is as it was.
$dictFile = $rulesFile
$troll = [pscustomobject]@{ On = $true; Whole = $true; Case = $false; From = 'PATROL'; To = 'patrol of seven very large and extremely angry mountain trolls' }
Set-Dictionary $dictFile @($troll)
$longer = Measure-Speech $albaName $two
Check ($longer.Seconds -gt $base.Seconds + 1.5) ("pronunciation rule: 'patrol' said as a longer phrase ({0:N2} s -> {1:N2} s)" -f $base.Seconds, $longer.Seconds)
$troll.On = $false
Set-Dictionary $dictFile @($troll)
$asBefore = Measure-Speech $albaName $two
Check ([math]::Abs($asBefore.Seconds - $base.Seconds) -lt 0.05) ("pronunciation rule switched off: as before ({0:N2} s)" -f $asBefore.Seconds)
# (0.24.8) A rule for chosen voices: one for another voice leaves Alba as she was; one naming Alba (with
# another) changes what she says.
$troll.On = $true
$troll | Add-Member -NotePropertyName Voices -NotePropertyValue 'en_GB-northern_english_male-medium' -Force
Set-Dictionary $dictFile @($troll)
$otherVoice = Measure-Speech $albaName $two
$troll.Voices = 'en_GB-northern_english_male-medium,en_GB-alba-medium'
Set-Dictionary $dictFile @($troll)
$forAlba = Measure-Speech $albaName $two
$saved = @(Get-Dictionary $dictFile)
Check ([math]::Abs($otherVoice.Seconds - $base.Seconds) -lt 0.05 -and $forAlba.Seconds -gt $base.Seconds + 1.5 -and $saved.Count -eq 1 -and $saved[0].Voices -eq $troll.Voices) `
    ("pronunciation rule for chosen voices: another voice's leaves Alba as before ({0:N2} s); one naming Alba changes her ({1:N2} s); kept in the file" -f $otherVoice.Seconds, $forAlba.Seconds)
Remove-Item $dictFile -ErrorAction SilentlyContinue
# (0.25.0) A voice's own pitch: higher or lower (its sound crosses zero more or less often), its length kept.
Set-VoiceSettings $albaDir 1 1.5 1 6
$higher = Measure-Speech $albaName $two
Set-VoiceSettings $albaDir 1 1.5 1 -6
$lower = Measure-Speech $albaName $two
Set-VoiceSettings $albaDir 1 1.5 1 0
$level = Measure-Speech $albaName $two
$upBy = $higher.Crossings / [math]::Max(1, $level.Crossings); $downBy = $lower.Crossings / [math]::Max(1, $level.Crossings)
$upLong = $higher.Seconds / $level.Seconds; $downLong = $lower.Seconds / $level.Seconds
Check ($upBy -gt 1.15 -and $downBy -lt 0.87 -and [math]::Abs($upLong - 1) -lt 0.12 -and [math]::Abs($downLong - 1) -lt 0.12) `
    ("pitch +6 / -6: Alba's sound crosses zero {0:N2}x / {1:N2}x as often, as long as before ({2:N2}x / {3:N2}x)" -f $upBy, $downBy, $upLong, $downLong)
# (0.25.6, voice tags stage 0) A bookmark named mv:... sets speed, pitch and volume for the text after it (the Reader's
# tags will send it). Alba is at her own 100% here, with no pitch of her own: speed 200 replaces that 100% (about half
# as long, with the pauses at 0 here), pitch 6 is higher at the same length, volume 50 halves the peak;
# "mv:" alone is Alba as normal. The mv: bookmark is never reported to the program; a program's own bookmark still is.
$tagFast = Measure-Speech $albaName ('[[mv:speed=200]]' + $two)
$tagHigh = Measure-Speech $albaName ('[[mv:pitch=6]]' + $two)
$tagQuiet = Measure-Speech $albaName ('[[mv:volume=50]]' + $two)
$tagNormal = Measure-Speech $albaName ('[[mv:]]' + $two)
$tagMid = Measure-Speech $albaName ('Pulling in three. [[mv:speed=200;pitch=-3]][[7]]Watch the patrol on the left.')
$fastBy = $tagFast.Seconds / $level.Seconds
$highBy = $tagHigh.Crossings / [math]::Max(1, $level.Crossings); $highLong = $tagHigh.Seconds / $level.Seconds
$quietBy = $tagQuiet.Peak / [math]::Max(0.001, $level.Peak)
Check ($fastBy -lt 0.7 -and $fastBy -gt 0.4) ("voice tag mv:speed=200: {0:N2} s against {1:N2} s ({2:N2}x)" -f $tagFast.Seconds, $level.Seconds, $fastBy)
Check ($highBy -gt 1.15 -and [math]::Abs($highLong - 1) -lt 0.12) ("voice tag mv:pitch=6: crosses zero {0:N2}x as often, {1:N2}x as long" -f $highBy, $highLong)
Check ($quietBy -gt 0.4 -and $quietBy -lt 0.62) ("voice tag mv:volume=50: peak {0} against {1} ({2:N2}x)" -f $tagQuiet.Peak, $level.Peak, $quietBy)
Check ([math]::Abs($tagNormal.Seconds - $level.Seconds) -lt 0.05 -and [math]::Abs($tagNormal.Peak - $level.Peak) -lt 0.02) `
    ("voice tag mv: alone: Alba as normal ({0:N2} s, peak {1}; without it {2:N2} s, peak {3})" -f $tagNormal.Seconds, $tagNormal.Peak, $level.Seconds, $level.Peak)
$allMarks = @($tagFast.Marks) + @($tagHigh.Marks) + @($tagQuiet.Marks) + @($tagNormal.Marks)
$midMs = @($tagMid.WordMs | ForEach-Object { [double]$_ })
$midInOrder = @(for ($k = 1; $k -lt $midMs.Count; $k++) { if ($midMs[$k] -le $midMs[$k - 1]) { $k } }).Count -eq 0
Check ($allMarks.Count -eq 0 -and @($tagMid.Marks).Count -eq 1 -and $tagMid.Marks[0] -eq '7') `
    ("voice tags not reported as bookmarks ({0} reported); a program's own bookmark beside one still is ('{1}')" -f $allMarks.Count, (@($tagMid.Marks) -join "', '"))
Check ($midMs.Count -eq 9 -and $midInOrder -and $tagMid.Seconds -lt $level.Seconds) `
    ("voice tag between sentences: 9 word events in order ({0}: {1}), the second sentence faster ({2:N2} s against {3:N2} s)" -f $midMs.Count, ($midMs -join ', '), $tagMid.Seconds, $level.Seconds)
# (0.26.2) mv:pause=paragraph: the voice's paragraph pause before the text after it, at the start of a call (the Reader's
# gap where one voice hands over to the next) and between sentences (in place of the sentence pause). Paragraph 1000 ms.
Set-GlobalPauses $settingsFile 0 0 1000
$gapNone = Measure-Speech $albaName $two
$gapFirst = Measure-Speech $albaName ('[[mv:pause=paragraph]]' + $two)
$gapMid = Measure-Speech $albaName 'Pulling in three. [[mv:pause=paragraph]]Watch the patrol on the left.'
Set-GlobalPauses $settingsFile 0 0 0
$firstAdded = ($gapFirst.Seconds - $gapNone.Seconds) * 1000; $midAdded = ($gapMid.Seconds - $gapNone.Seconds) * 1000
Check ([math]::Abs($firstAdded - 1000) -le 60 -and [math]::Abs($midAdded - 1000) -le 60) `
    ("voice tag mv:pause=paragraph: +{0:N0} ms before the first sentence, +{1:N0} ms between sentences (1000 wanted, +/- 60)" -f $firstAdded, $midAdded)
$basePara = Measure-Speech $albaName $para
$baseComma = Measure-Speech $albaName $comma
$baseOne = Measure-Speech $albaName $one
# The last word is heard whole: a tail of silence after it (the stream's end swallows that, not the
# word's last sound), and a sentence with no full stop is said as if it had one (without, the voice
# clipped "test" to "tes").
Check ($baseOne.Tail -ge 100 -and $baseOne.Tail -le 500) ("tail of silence after the last word: {0:N0} ms (150 ms added)" -f $baseOne.Tail)
$marked = Measure-Speech $albaName 'This is a test.'
$unmarked = Measure-Speech $albaName 'This is a test'
Check ([math]::Abs($marked.Seconds - $unmarked.Seconds) -lt 0.03) ("'This is a test' without a full stop said as with one: {0:N2} s and {1:N2} s" -f $unmarked.Seconds, $marked.Seconds)
$baseMale = Measure-Speech $maleName $two
$baseVctk = Measure-Speech $vctkName $two
Set-GlobalPauses $settingsFile 1000 0 2000
# Sums of money are said as they are read aloud: a pound sign and 150 as "150 pounds".
$sum = Measure-Speech $albaName ('It costs ' + [char]0xA3 + '150 a session.')
$sumSaid = Measure-Speech $albaName 'It costs 150 pounds a session.'
Check ([math]::Abs($sum.Seconds - $sumSaid.Seconds) -lt 0.03) ("a sum of money said as '150 pounds': {0:N2} s and {1:N2} s" -f $sum.Seconds, $sumSaid.Seconds)
Check-Added 'sentence gap 1000 ms, rate 0' $base (Measure-Speech $albaName $two) 1000 30
Check-Added 'sentence gap 1000 ms, rate +5 (1.73x as fast: 577 ms)' $baseFast (Measure-Speech $albaName $two 5) 577 30
Check-Added 'paragraph gap 2000 ms at a line break' $basePara (Measure-Speech $albaName $para) 2000 30
$withOne = Measure-Speech $albaName $one
# (Not by total length: Piper varies its timing a little each time it speaks.)
Check ($withOne.Tail -lt $baseOne.Tail + 150) ("no gap after the last sentence: silence at the end {0:N0} ms with a 1000 ms sentence gap, {1:N0} ms without" -f $withOne.Tail, $baseOne.Tail)
Set-GlobalPauses $settingsFile 0 600 0
$withComma = Measure-Speech $albaName $comma
Check-Added 'comma gap 600 ms (in one go where the voice pauses cleanly, else in parts)' $baseComma $withComma 600 80
# (0.23.7, stage 6c) Exact word events: each word's event where the model starts saying it. The engine logs where it
# put each (the model's own phoneme times, moved with the gap); SAPI's AudioPosition for each word must be there,
# within about one frame (+/- 15 ms). And "watch", after the 600 ms comma gap, where the sound starts again.
function Get-LoggedWords($Measured) {
    $lines = @(Get-ChildItem $logFolder -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName } |
        ForEach-Object {
            if ($_ -match ('^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\.\d+ \[' + $Measured.Pid + ':') -and
                [datetime]::ParseExact($Matches[1], 'yyyy-MM-dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture) -ge $Measured.Started.AddSeconds(-1) -and
                $_ -match 'word events \(ms in the stream\): (.*)$') { $Matches[1] } })
    return @($lines | ForEach-Object { $_ -split ' \| ' } | ForEach-Object {
        $at = $_.LastIndexOf('@'); [pscustomobject]@{ Word = $_.Substring(0, $at); Ms = [double]$_.Substring($at + 1) } })
}
function Check-WordEvents([string]$What, $Measured, [int]$Count) {
    $logged = @(Get-LoggedWords $Measured)
    $sapiMs = @($Measured.WordMs | ForEach-Object { [double]$_ })
    Write-Host ("    logged: {0}" -f (($logged | ForEach-Object { "$($_.Word)@$($_.Ms)" }) -join ' | ')) -ForegroundColor DarkGray
    Write-Host ("    SAPI:   {0}; sound starts after a silence at {1} ms" -f ($sapiMs -join ', '), (@($Measured.GapEnds) -join ', ')) -ForegroundColor DarkGray
    $off = 0
    for ($k = 0; $k -lt [math]::Min($logged.Count, $sapiMs.Count); $k++) { $off = [math]::Max($off, [math]::Abs($sapiMs[$k] - $logged[$k].Ms)) }
    $inOrder = @(for ($k = 1; $k -lt $sapiMs.Count; $k++) { if ($sapiMs[$k] -lt $sapiMs[$k - 1]) { $k } }).Count -eq 0
    Check ($logged.Count -eq $Count -and $sapiMs.Count -eq $Count -and $off -le 15 -and $inOrder) ("exact word events (stage 6c), {0}: {1} words logged at the model's times ({2}) and reported by SAPI ({3}), in order, at most {4:N1} ms apart (+/- 15)" -f $What, $Count, $logged.Count, $sapiMs.Count, $off)
    return ,$sapiMs
}
$sapiMs = Check-WordEvents 'said in parts or in one go' $withComma 9
# "watch": where the sound starts again after the comma's silence (the one nearest it, after "three," and before
# "the": a breath can split the silence in two).
$watchMs = if ($sapiMs.Count -ge 5) { $sapiMs[3] } else { -1 }
$gapEnd = -1000
foreach ($e in @($withComma.GapEnds)) {
    $e = [double]$e
    if ($sapiMs.Count -ge 5 -and $e -gt $sapiMs[2] -and $e -lt $sapiMs[4] -and [math]::Abs($e - $watchMs) -lt [math]::Abs($gapEnd - $watchMs)) { $gapEnd = $e }
}
Check ([math]::Abs($watchMs - $gapEnd) -le 15) ("exact word events: 'watch' at {0:N0} ms, its sound after the comma gap at {1:N0} ms (+/- 15)" -f $watchMs, $gapEnd)
# (0.22.1) An ellipsis is a pause three times the comma pause (not the end of a sentence): the same
# "Wait... what happened" with a 200 ms comma pause is 300 ms longer than with 100 ms (600 against 300 ms
# after the ellipsis; the parts said are the same). Expression and Rhythm 0: said the same way each time.
Set-GlobalNumber $settingsFile 'rhythm_percent' 0
Set-GlobalNumber $settingsFile 'expression_percent' 0
Set-GlobalPauses $settingsFile 1000 100 2000
$dotsShort = Measure-Speech $albaName 'Wait... what happened to the car'
Set-GlobalPauses $settingsFile 1000 200 2000
$dotsLong = Measure-Speech $albaName 'Wait... what happened to the car'
$dotsAdded = ($dotsLong.Seconds - $dotsShort.Seconds) * 1000
# (0.23.7) Said in one go (Alba pauses cleanly there): the word events as above.
Check-WordEvents "'Wait... what happened to the car' (in one go, 600 ms ellipsis gap)" $dotsLong 6 | Out-Null
# (0.24.1) A comma before a word starting with a voiceless hiss (f, s, sh, th, h): said in parts (checked in the log below).
$hissNext = Measure-Speech $albaName 'Look at the fox, she said.'
Check-WordEvents "'Look at the fox, she said.' (in parts: 'she' starts with a hiss)" $hissNext 6 | Out-Null
Check ([math]::Abs($dotsAdded - 300) -lt 40) ("an ellipsis pauses three times the comma pause: 100 ms more comma pause, {0:N0} ms longer (300 wanted)" -f $dotsAdded)
Set-GlobalNumber $settingsFile 'rhythm_percent' 65
Set-GlobalNumber $settingsFile 'expression_percent' 60
Set-GlobalPauses $settingsFile 0 600 0
# A voice's own pauses (0.19.13: + or - ms on those for every voice): Alba -700 (300 ms) while every
# other voice has 1000; +400 (1400 ms); -1000 (none: never below 0).
Set-GlobalPauses $settingsFile 1000 0 2000
Set-VoicePauses $albaDir $true -700 0 0
Check-Added "Alba's own sentence offset -700 ms: 300 ms" $base (Measure-Speech $albaName $two) 300 30
Check-Added 'Northern English Male still the global 1000 ms' $baseMale (Measure-Speech $maleName $two) 1000 30
Set-VoicePauses $albaDir $true 400 0 0
Check-Added "Alba's own sentence offset +400 ms: 1400 ms" $base (Measure-Speech $albaName $two) 1400 30
Set-VoicePauses $albaDir $true -1000 0 0
Check-Added "Alba's own sentence offset -1000 ms: none (1000 - 1000)" $base (Measure-Speech $albaName $two) 0 30
$albaPauses = Get-VoicePauses $albaDir
Check ($albaPauses.Own -and $albaPauses.Sentence -eq -1000 -and $albaPauses.Comma -eq 0) "Alba's offsets read back (own $($albaPauses.Own), sentence $($albaPauses.Sentence) ms)"
$threw = $false
try { Set-VoicePauses $albaDir $true 0 600 0 } catch { $threw = $true }
Check $threw 'a comma offset beyond +500 ms is refused'
Set-VoicePauses $albaDir $false -700 0 0
Check-Added 'Alba back on the global 1000 ms' $base (Measure-Speech $albaName $two) 1000 30
Set-VoicePauses $albaDir $false 0 0 0
# (0.19.11) A voice's own Dictation speed does not change its gaps: Alba at its own 125% still gets the
# full 1000 ms (before 0.19.11: 800 ms).
Set-VoiceSettings $albaDir 1 1.5 0.8
Set-GlobalPauses $settingsFile 0 0 0
$baseAlbaFast = Measure-Speech $albaName $two
Set-GlobalPauses $settingsFile 1000 0 2000
Check-Added "Alba at its own 125% speed: sentence gap still 1000 ms" $baseAlbaFast (Measure-Speech $albaName $two) 1000 30
Set-VoiceSettings $albaDir 1 1.5 1
# A speaker's own pauses: VCTK p239 -700 (300 ms); switched off again (its values kept), the global 1000 ms.
Set-SpeakerSettings $vctkDir $vctkNumber 1 1.5 1 $true -700 0 0
Check-Added "VCTK p239's own sentence offset -700 ms: 300 ms" $baseVctk (Measure-Speech $vctkName $two) 300 30
Set-SpeakerSettings $vctkDir $vctkNumber 1 1.5 1 $false -700 0 0
Check-Added 'VCTK p239 back on the global 1000 ms' $baseVctk (Measure-Speech $vctkName $two) 1000 30
# Speed for every voice 125%: speech and gaps 1.25x as fast (sentence gap 1000 ms -> 800 ms).
Set-GlobalSpeed $settingsFile 125
Set-GlobalPauses $settingsFile 0 0 0
$fastBase = Measure-Speech $albaName $two
$ratio = $fastBase.Seconds / $baseRate2.Seconds
Check ([math]::Abs($ratio - 1) -lt 0.05) ("speed 125% at rate 0 as long as 100% at rate +2: {0:N2} s and {1:N2} s" -f $fastBase.Seconds, $baseRate2.Seconds)
Set-GlobalPauses $settingsFile 1000 0 2000
Check-Added 'speed 125%, sentence gap 1000 ms (800 ms)' $fastBase (Measure-Speech $albaName $two) 800 30
Set-GlobalPauses $settingsFile 500 0 1200
Set-GlobalSpeed $settingsFile 100
[void](Set-Noise $albaDir $albaNoise)
[void](Set-Noise $maleDir $maleNoise)
[void](Set-Noise $vctkDir $vctkNoise)
$screens = Join-Path (Split-Path (Resolve-Path $Kit).Path -Parent) 'screens'
$code = Invoke-ConfigTest $configExe @('--pictures', '--apply') $screens 1800
Check ($code -eq 0) 'Modern Voices Config again, with pictures; Apply changes adds a voice and removes it (the installer run from the window)'
Check ((Get-OurTokens $Tokens64).Count -eq 3) "after that, the 3 voices are as they were ($((Get-OurTokens $Tokens64) -join ', '))"
Check (@(Get-ChildItem $screens -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^(open|dark|small)-[1-4]\.png$' }).Count -eq 12) 'pictures of its four tabs: as it opens, dark, and made small'

Step 'The Reader'
$readerExe = Join-Path $App 'reader\ModernVoicesReader.exe'
Check (Test-Path $readerExe) 'the Reader is installed'
Check (Test-Path (Join-Path $App 'installer\manager.ico')) "the Voice manager's icon is installed"
Check (Test-Path (Join-Path $env:ProgramData "Microsoft\Windows\Start Menu\Programs\Modern Voices\Modern Voices Reader.lnk")) 'Start menu: Modern Voices Reader'
if (Test-Path $readerExe) {
    Check ((Get-AuthenticodeSignature $readerExe).Status -eq 'Valid') 'the Reader is signed by the build (trusted as the engine is)'
    $readerRun = Start-Process $readerExe -ArgumentList '--selftest', "`"$screens`"" -PassThru
    $null = $readerRun.Handle
    if (-not $readerRun.WaitForExit(300000)) { $readerRun.Kill(); Check $false "the Reader's own test finished" }
    $readerLog = Join-Path $screens 'reader-selftest.log'
    if (Test-Path $readerLog) { Get-Content $readerLog | Out-Host }
    Check ($readerRun.HasExited -and $readerRun.ExitCode -eq 0) "the Reader: tidying, reading with a Modern Voice, pause, the place kept, files, pictures, light and dark"
    Remove-Item (Join-Path $screens 'data') -Recurse -Force -ErrorAction SilentlyContinue
}

Step 'The Reader closes to the notification area (0.21.0)'
# (Its message on hiding is turned off for this: it is pictured by the Reader's own test.)
$readerData = Join-Path $env:APPDATA 'Modern Voices Reader'
$readerState = Join-Path $readerData 'state.json'
$readerStateWas = if (Test-Path $readerState) { [System.IO.File]::ReadAllText($readerState) } else { $null }
New-Item $readerData -ItemType Directory -Force | Out-Null
[System.IO.File]::WriteAllText($readerState, '{"TrayNoticeOff":true}')
# The window's X as Windows sends it (WM_SYSCOMMAND, SC_CLOSE). (CloseMainWindow's WM_CLOSE from another
# program reaches the Reader as Task Manager closing it, which ends it, as the installer's fallback needs.)
Add-Type -Namespace TestKit -Name Win -MemberDefinition '[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);'
function Close-ReaderWindow([System.Diagnostics.Process]$Reader) {
    $Reader.Refresh()
    [void][TestKit.Win]::PostMessage($Reader.MainWindowHandle, 0x0112, [IntPtr]0xF060, [IntPtr]::Zero)
}
function Wait-ReaderWindow([System.Diagnostics.Process]$Reader, [bool]$Shown, [int]$Seconds) {
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $Seconds) {
        $Reader.Refresh()
        if ($Reader.HasExited) { return $false }
        if (($Reader.MainWindowHandle -ne [IntPtr]::Zero) -eq $Shown) { return $true }
        Start-Sleep -Milliseconds 200
    }
    return $false
}
if (Test-Path $readerExe) {
    $hidden = Start-Process $readerExe -PassThru
    $null = $hidden.Handle
    Check (Wait-ReaderWindow $hidden $true 90) 'the Reader opens'
    Close-ReaderWindow $hidden
    Check (Wait-ReaderWindow $hidden $false 10) "its window's X hides it: still running, no window"
    $second = Start-Process $readerExe -PassThru
    $null = $second.Handle
    $secondEnded = $second.WaitForExit(15000)
    Check ($secondEnded -and $second.ExitCode -eq 0) 'starting it again: the second one ends at once, nothing asked'
    Check (Wait-ReaderWindow $hidden $true 10) '...and the hidden Reader shows itself again'
    Close-ReaderWindow $hidden
    [void](Wait-ReaderWindow $hidden $false 10)
    $quit = Start-Process $readerExe -ArgumentList '--quit' -PassThru
    $null = $quit.Handle
    $quitEnded = $quit.WaitForExit(15000)
    Check ($quitEnded -and $quit.ExitCode -eq 0 -and $hidden.WaitForExit(5000)) '--quit ends the hidden Reader (as the installer and uninstaller do)'
    if (-not $hidden.HasExited) { $hidden.Kill() }
    if ($second -and -not $second.HasExited) { $second.Kill() }
}
if ($null -ne $readerStateWas) { [System.IO.File]::WriteAllText($readerState, $readerStateWas) } else { Remove-Item $readerState -Force -ErrorAction SilentlyContinue }

Step 'Repair (registers everything again; settings kept)'
Set-VoiceSettings $albaDir 0.8 2 1
Set-SpeakerSettings $vctkDir $vctkNumber 0.6 1 1 $true -300 0 0 35 70
$code = Invoke-Install @('-Repair', '-Unattended', '-NoPause')
Check ($code -eq 0) 'repair finished without errors'
[void](Test-Speech $PS64 64 3 @{ $albaName = 0.8; $vctkName = 0.6 })
$kept = Get-SpeakerSettings $vctkDir $vctkNumber
Check ($kept.Peak -eq 0.6 -and $kept.Own -and $kept.Sentence -eq -300 -and $kept.Expression -eq 35 -and $kept.Rhythm -eq 70) "a speaker's own settings are kept too (VCTK p239: peak $($kept.Peak), own sentence offset $($kept.Sentence) ms, expression $($kept.Expression)%, rhythm $($kept.Rhythm)%)"
Set-VoiceSettings $albaDir 1 1.5 1
Clear-SpeakerSettings $vctkDir $vctkNumber

Step 'A nickname from the Reader (Nickname.ps1, which it runs as administrator)'
$nickScript = Join-Path $App 'installer\Nickname.ps1'
$albaToken = 'ModernVoices_en_GB-alba-medium'
$nameWas = (Get-ItemProperty (Join-Path $Tokens64 $albaToken)).'(default)'
$nick64 = [Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes(' Story (teller) '))
& $PS64 -NoProfile -ExecutionPolicy Bypass -File $nickScript -Token $albaToken -Nick64 $nick64
Check ($LASTEXITCODE -eq 0) 'the nickname script finished without errors'
$nameNow = (Get-ItemProperty (Join-Path $Tokens64 $albaToken)).'(default)'
$name32 = if ($has32) { (Get-ItemProperty (Join-Path $Tokens32 "$albaToken\Attributes")).Name } else { $nameNow }
$nameWanted = $nameWas -replace '\([^()]*\)\s*$', '(Story teller)'
$kept = (Get-ItemProperty 'HKLM:\SOFTWARE\Modern Voices\Nicknames').'en_GB-alba-medium'
Check ($nameNow -eq $nameWanted -and $nameNow -ne $nameWas -and $name32 -eq $nameNow -and $kept -eq 'Story teller') "the voice is renamed for 64- and 32-bit programs, and Config knows the nickname ($nameWas -> $nameNow)"
& $PS64 -NoProfile -ExecutionPolicy Bypass -File $nickScript -Token 'TTS_MS_EN-US_DAVID_11.0' -Nick64 $nick64
Check ($LASTEXITCODE -eq 2) "a voice that is not a Modern Voice is refused"
& $PS64 -NoProfile -ExecutionPolicy Bypass -File $nickScript -Token $albaToken -Nick64 ([Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes('  ')))
Check ($LASTEXITCODE -eq 2) "an empty nickname is refused"
# The same script staying, as the Reader starts it once: nicknames asked for over its pipe, one after another.
function Send-NickRequest([string]$PipeName, [string]$Line) {
    $client = New-Object System.IO.Pipes.NamedPipeClientStream('.', $PipeName, [System.IO.Pipes.PipeDirection]::InOut)
    try {
        $client.Connect(15000)
        $bytes = [System.Text.Encoding]::UTF8.GetBytes("$Line`n")
        $client.Write($bytes, 0, $bytes.Length); $client.Flush()
        $answer = ''
        while (($b = $client.ReadByte()) -ge 0 -and $b -ne 10) { $answer += [char]$b }
        return $answer.Trim()
    } catch { return "no answer ($($_.Exception.Message))" } finally { $client.Dispose() }
}
$pipeName = 'ModernVoicesNickname_' + [guid]::NewGuid().ToString('N')
$mySid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$helper = Start-Process $PS64 -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$nickScript`" -Serve $pipeName -OwnerPid $PID -OwnerSid $mySid" -PassThru -WindowStyle Hidden
$first = Send-NickRequest $pipeName "$albaToken $([Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes('First')))"
$nameFirst = (Get-ItemProperty (Join-Path $Tokens64 $albaToken)).'(default)'
$second = Send-NickRequest $pipeName "$albaToken $([Convert]::ToBase64String([System.Text.Encoding]::UTF8.GetBytes('Second')))"
$nameSecond = (Get-ItemProperty (Join-Path $Tokens64 $albaToken)).'(default)'
$refused = Send-NickRequest $pipeName "TTS_MS_EN-US_DAVID_11.0 $nick64"
$junk = Send-NickRequest $pipeName 'something else entirely'
Check ($first -eq '0' -and $nameFirst -like '*(First)' -and $second -eq '0' -and $nameSecond -like '*(Second)' -and -not $helper.HasExited) "the staying helper gives two nicknames, one after the other, without being started again ($nameFirst, $nameSecond)"
Check ($refused -eq '2' -and $junk -eq '2') "the staying helper refuses anything but a Modern Voice's nickname ($refused, $junk)"
[void](Send-NickRequest $pipeName 'quit')
Check ($helper.WaitForExit(5000)) 'the staying helper ends when told to (as it does when the Reader closes)'
if (-not $helper.HasExited) { $helper.Kill() }
# (As it was.)
foreach ($root in $Tokens64, $Tokens32) {
    Set-ItemProperty (Join-Path $root $albaToken) -Name '(default)' -Value $nameWas
    Set-ItemProperty (Join-Path $root "$albaToken\Attributes") -Name 'Name' -Value $nameWas
}
Remove-ItemProperty 'HKLM:\SOFTWARE\Modern Voices\Nicknames' -Name 'en_GB-alba-medium' -ErrorAction SilentlyContinue
$menuTest = (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\Modern Voices Test.lnk").IconLocation
$menuGone = (New-Object -ComObject WScript.Shell).CreateShortcut("$menu\Uninstall.lnk").IconLocation
Check ($menuTest -like '*repair.ico,0' -and $menuGone -like '*repair.ico,0') "Start menu: Modern Voices Test and Uninstall have the wrench"

Step 'Update (a kit run over an older version: voices and settings kept)'
$ourKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\ModernVoicesForWindows'
$versionNow = (Get-ItemProperty $ourKey).DisplayVersion
Set-ItemProperty $ourKey -Name 'DisplayVersion' -Value '0.0.1'
$oldDll = Join-Path $App 'engine\x64\gone_in_this_version.dll'
$oldScript = Join-Path $App 'installer\GoneInThisVersion.ps1'
Set-Content $oldDll 'old'; Set-Content $oldScript '# old'
# (A rule of the person's own, one of the program's changed, and the rest of the program's removed: the list stays as it is.)
$own = @(
    [pscustomobject]@{ On = $true; Whole = $true; Case = $false; From = ':)'; To = 'smile' },
    [pscustomobject]@{ On = $false; Whole = $true; Case = $false; From = ':D'; To = 'big grin' },
    [pscustomobject]@{ On = $true; Whole = $true; Case = $false; From = 'Niamh'; To = 'Neev' })
Set-Dictionary $rulesFile $own
Set-GlobalSpeed $settingsFile 115
$pausesBefore = Get-Pauses $settingsFile
$voiceFile = Get-ChildItem $albaDir -Filter '*.onnx' | Select-Object -First 1
$voiceWritten = $voiceFile.LastWriteTimeUtc
$code = Invoke-Install @('-Unattended', '-NoPause')
Check ($code -eq 0) 'update finished without errors'
Check ((Get-ItemProperty $ourKey).DisplayVersion -eq $versionNow -and $versionNow -ne '0.0.1') "Installed apps shows this version again ($versionNow)"
Check (-not (Test-Path $oldDll) -and -not (Test-Path $oldScript)) "the older version's leftover program files are gone"
Check ((Get-GlobalSpeed $settingsFile) -eq 115) 'the speed set before the update is kept'
$updatedPauses = Get-Pauses $settingsFile
Check ($updatedPauses.Sentence -eq $pausesBefore.Sentence -and $updatedPauses.Comma -eq $pausesBefore.Comma -and $updatedPauses.Paragraph -eq $pausesBefore.Paragraph) "the pauses set before the update are kept (sentence $($updatedPauses.Sentence), comma $($updatedPauses.Comma), paragraph $($updatedPauses.Paragraph) ms)"
$after = @(Get-Dictionary $rulesFile)
Check (@($after | Where-Object { $_.From -eq 'Niamh' -and $_.To -eq 'Neev' }).Count -eq 1 -and @($after | Where-Object { $_.From -eq ':)' -and $_.To -eq 'smile' }).Count -eq 1 -and @($after | Where-Object { $_.From -eq ':D' -and -not $_.On }).Count -eq 1 -and @($after | Where-Object { $_.From -eq '<3' }).Count -eq 0 -and $after.Count -eq 3) "pronunciation rules: the added, changed, switched off and removed ones are as they were left ($($after.Count) rules)"
Set-Dictionary $rulesFile @()
Check ((Get-Item $voiceFile.FullName).LastWriteTimeUtc -eq $voiceWritten) 'the voice files were not downloaded again'
Check ((Get-ItemProperty $ourKey).DisplayIcon -like '*ModernVoicesReader.exe,0') "Installed apps shows the program's icon (the speaker), not Config's cog"
Set-GlobalSpeed $settingsFile 100
Set-VoiceSettings $albaDir 1 1.5 1
Set-VoiceSettings $maleDir 1 1.5 1

Step 'A voice of another language (German): Windows knows its language, it speaks, and it has its own pronunciation rules'
$code = Invoke-Install @('-Voices', 'en_GB-alba-medium,en_GB-northern_english_male-medium,en_GB-vctk-medium#p239,de_DE-thorsten-medium', '-UsEnglishTags', '-Unattended', '-NoPause')
Check ($code -eq 0) 'a German voice installs beside the English ones'
$germanToken = Join-Path $Tokens64 'ModernVoices_de_DE-thorsten-medium'
$germanName = if (Test-Path $germanToken) { [string](Get-ItemProperty $germanToken).'(default)' } else { '' }
$germanLanguage = if (Test-Path "$germanToken\Attributes") { [string](Get-ItemProperty "$germanToken\Attributes").Language } else { '' }
$albaLanguage = [string](Get-ItemProperty (Join-Path $Tokens64 'ModernVoices_en_GB-alba-medium\Attributes')).Language
Write-Host "    $germanName : language $germanLanguage (Alba, listed as US English: $albaLanguage)" -ForegroundColor DarkGray
Check ($germanName -eq 'Thorsten (German)' -and $germanLanguage -eq '407') "it is named Thorsten (German), and Windows has it as German (407)"
Check ($albaLanguage -eq '409') '"Also list British voices as US English" is for the English voices only (German stays German)'
$germanText = 'Guten Tag. Das ist ein Test.'
$germanBase = Measure-Speech $germanName $germanText
Check ($germanBase.Seconds -gt 1 -and $germanBase.Seconds -lt 8) ("it speaks ({0:N2} s)" -f $germanBase.Seconds)
$albaTest = 'Good day. This is a test.'
$albaBase = Measure-Speech $albaName $albaTest
$germanRules = Join-Path $Data 'dictionary-de.txt'
$trolle = [pscustomobject]@{ On = $true; Whole = $true; Case = $false; From = 'Test'; To = 'Test mit sieben sehr grossen und wirklich furchtbar schlecht gelaunten Bergtrollen' }
Set-Dictionary $germanRules @($trolle)
$germanLonger = Measure-Speech $germanName $germanText
$albaSame = Measure-Speech $albaName $albaTest
Check ($germanLonger.Seconds -gt $germanBase.Seconds + 1.5) ("a German rule (dictionary-de.txt) changes what the German voice says ({0:N2} s -> {1:N2} s)" -f $germanBase.Seconds, $germanLonger.Seconds)
Check ([math]::Abs($albaSame.Seconds - $albaBase.Seconds) -lt 0.4) ("and not what an English voice says ({0:N2} s, as before)" -f $albaSame.Seconds)
Set-Dictionary $germanRules @($trolle) $true
$germanOff = Measure-Speech $germanName $germanText
Check ([math]::Abs($germanOff.Seconds - $germanBase.Seconds) -lt 0.6) ("the German list switched off as a whole: as without it ({0:N2} s)" -f $germanOff.Seconds)
Remove-Item $germanRules -ErrorAction SilentlyContinue
# (0.22.0) Rhythm (settings.json's rhythm_percent) is the timing: at 0 a voice says a sentence at the same
# length each time, even with Expression (the tone, expression_percent) high.
Set-GlobalNumber $settingsFile 'expression_percent' 100
Set-GlobalNumber $settingsFile 'rhythm_percent' 0
$steadyOne = Measure-Speech $germanName $germanText
$steadyTwo = Measure-Speech $germanName $germanText
Check ([math]::Abs($steadyOne.Seconds - $steadyTwo.Seconds) -lt 0.03) ("rhythm 0% (expression 100%): the same sentence comes out the same length twice ({0:N3} s, {1:N3} s)" -f $steadyOne.Seconds, $steadyTwo.Seconds)
Set-GlobalNumber $settingsFile 'expression_percent' 60
Set-GlobalNumber $settingsFile 'rhythm_percent' 65
# (0.24.0) The own run is on by default; the file MV-Speech-OFF (0.24.5; was exact-timing-off) beside the log turns it off (sherpa-onnx speaks).
$offSwitch = Join-Path $logFolder 'MV-Speech-OFF'
New-Item $offSwitch -ItemType File -Force | Out-Null
$sherpaSaid = Measure-Speech $germanName $germanText
Remove-Item $offSwitch -Force
$offLog = (Get-ChildItem $logFolder -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
Check ($sherpaSaid.Seconds -gt 0.5 -and $offLog -match 'MV-Speech: switched off') ("the file MV-Speech-OFF switches MV-Speech off: said by sherpa-onnx ({0:N2} s)" -f $sherpaSaid.Seconds)

Step 'Change voices: Alba only'
$code = Invoke-Install @('-Voices', 'en_GB-alba-medium', '-Unattended', '-NoPause')
Check ($code -eq 0) 'change finished without errors'
Check ((Get-OurTokens $Tokens64).Count -eq 1) 'one voice left'
Check (-not (Test-Path (Join-Path $App 'voices\en_GB-vctk-medium'))) 'removed voice''s files gone'
Check (-not (Test-Path (Get-VoiceFile $maleDir)) -and (Test-Path (Get-VoiceFile $albaDir))) "a removed voice's own settings go with it; the others' stay"

Step 'Remove every voice (Modern Voices Config with nothing ticked: -ExactVoices and no voices)'
$code = Invoke-Install @('-ExactVoices', '-Unattended', '-NoPause')
Check ($code -eq 0) 'finished without errors'
Check ((Get-OurTokens $Tokens64).Count -eq 0 -and (Get-OurTokens $Tokens32).Count -eq 0) 'no voices left'
Check ((Test-Path $configExe) -and -not (Test-Path (Join-Path $App 'voices\en_GB-alba-medium'))) "the last voice's files are gone; the program stays"

# (0.23.3; 0.23.4: all speech) The engine's own model run worked in 64- and 32-bit programs, and never failed (read before Uninstall).
$allLog = (Get-ChildItem $logFolder -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
foreach ($bits in 64, 32) {
    Check ($allLog -match "own model run ok \($bits-bit\)") "exact timing (stage 4b): the engine's own model run said ""Hello, world."" in a $bits-bit program"
}
Check ($allLog -notmatch 'own model run: |own model run failed') "exact timing (stage 4b): the engine's own model run never failed"
$allLog -split "`n" | Where-Object { $_ -match 'own model run' } | Select-Object -First 4 | ForEach-Object { Write-Host "  $_" }
# (0.23.6, stage 6b) Sentences with breaks said in one go where the voice pauses cleanly at each, else in parts.
$oneGo = @($allLog -split "`n" | Where-Object { $_ -match 'said in one go' })
$inParts = @($allLog -split "`n" | Where-Object { $_ -match 'said in parts: (no clean pause|a "t" after the pause|the next word starts with a hiss)' })
$hissParts = @($allLog -split "`n" | Where-Object { $_ -match 'said in parts: the next word starts with a hiss at a break: "Look at the fox, she said\.' })
Check ($hissParts.Count -gt 0) "(0.24.1) 'Look at the fox, she said.' said in parts: 'she' starts with a hiss ($($hissParts.Count) time(s) in the log)"
$unmatched = @($allLog -split "`n" | Where-Object { $_ -match 'said in parts: \d+ breaks, the voice marked' })
Check ($oneGo.Count -gt 0) ("exact gaps (stage 6b): sentences said in one go: {0}; in parts, no clean pause or a ""t"" after it (0.23.9): {1}; breaks and marks differing: {2}" -f $oneGo.Count, $inParts.Count, $unmatched.Count)
$oneGo + $inParts + $unmatched | Select-Object -First 12 | ForEach-Object { Write-Host "  $_" }
# (0.23.8) A part said ending in a comma has the voice's "t" or hiss after its last word cut out (the comma ending check ran).
$commaEndings = @($allLog -split "`n" | Where-Object { $_ -match 'comma ending \((Voiced|Hissing|Plosive)\)' })
Check ($commaEndings.Count -gt 0) ("comma endings (0.23.8): parts ending in a comma looked at for a ""t"" after the word: {0} (cut: {1})" -f $commaEndings.Count, @($commaEndings | Where-Object { $_ -match 'ms cut' }).Count)
$commaEndings | Select-Object -First 6 | ForEach-Object { Write-Host "  $_" }

# (Read before Uninstall, which removes it since 0.18.23; shown at the end.)
$engineLog = @(Get-ChildItem $logFolder -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object {
    "--- $($_.FullName)"
    Get-Content $_.FullName -Tail 150 | ForEach-Object { "  $_" }
})
$startLog = Join-Path $env:TEMP 'ModernVoicesConfig-start.log'
New-Item $startLog -ItemType File -Force | Out-Null      # (0.18.23 to 0.19.1 wrote it: Uninstall still removes one left behind)

Step 'Uninstall'
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $App 'installer\Uninstall.ps1') -NoPause
Check ((Get-OurTokens $Tokens64).Count -eq 0 -and (Get-OurTokens $Tokens32).Count -eq 0) 'no voices left'
Check (-not (Test-Path $App)) 'program folder gone'
Check (-not (Test-Path $Data)) 'settings folder gone'
Check (-not (Test-Path (Join-Path $env:APPDATA 'Modern Voices Reader'))) "the Reader's saved texts gone"
Check (-not (Test-Path 'HKLM:\SOFTWARE\Classes\CLSID\{F9857585-FF01-467B-84C0-D6CA4E0572D2}')) 'engine registration gone'

Check (-not (Test-Path $logFolder) -and -not (Test-Path $startLog)) "the engine's log folder and Config's start-up log gone"

Step 'Engine log (last 150 lines, read before Uninstall)'
$engineLog | ForEach-Object { Write-Host $_ }

Write-Host ''
if ($failures.Count -gt 0) {
    Write-Host "$($failures.Count) check(s) failed:" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  $_" -ForegroundColor Red }
    exit 1
}
Write-Host 'All checks passed.' -ForegroundColor Green
