# BL-6.1's scripted check on a clean PC (build check C-18): install, update and uninstall, on a Windows
# account or a virtual machine that has never had eyesNhands and has only Claude Code.
#
#   powershell -ExecutionPolicy Bypass -File test-clean-pc.ps1 -Installer .\eyesNhands-installer-1.0.0.exe
#
# Approve the admin prompt each time it appears (install, update, uninstall: three times). Twice it
# stops and asks you to do something with the real keyboard, because only real keys can do it.
# It prints PASS or FAIL for each check, and a summary at the end.
param(
  [Parameter(Mandatory = $true)][string]$Installer,
  [switch]$KeepInstalled
)

$ErrorActionPreference = 'Stop'
$Installer = (Resolve-Path $Installer).Path
$installDir = Join-Path $env:ProgramFiles 'eyesNhands'
$body = Join-Path $installDir 'body.exe'
$claude = Join-Path $env:USERPROFILE '.claude'
$notebook = Join-Path $env:USERPROFILE 'eyesNhands\notebook'
$sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$data = Join-Path $env:ProgramData "eyesNhands\$sid"
$results = New-Object System.Collections.Generic.List[string]

function Check($name, [scriptblock]$test) {
  $ok = $false
  try { $ok = [bool](& $test) } catch { $ok = $false }
  $line = $(if ($ok) { 'PASS' } else { 'FAIL' }) + "  $name"
  $results.Add($line); Write-Output $line
}
function Run-Installer($arguments) {
  Write-Output ">> $([IO.Path]::GetFileName($Installer)) $arguments   (approve the admin prompt)"
  $p = Start-Process $Installer -ArgumentList $arguments -Wait -PassThru
  return $p.ExitCode
}
function Body([string[]]$a) { (& $body @a | Select-Object -Last 1) | ConvertFrom-Json }
function User-Path { (Get-Item 'HKCU:\Environment').GetValue('Path', '', 'DoNotExpandEnvironmentNames') }
function Task-Exists { schtasks /query /tn 'eyesNhands body host' 2>$null | Out-Null; $LASTEXITCODE -eq 0 }
$version = ((Get-Item $Installer).VersionInfo.ProductVersion -split '\+')[0]

Write-Output "== A clean PC?"
Check 'eyesNhands was never installed here' { -not (Test-Path $installDir) -and -not (Test-Path (Join-Path $claude 'skills\eyesnhands')) -and -not (Task-Exists) }
Check 'no command called body on the PATH' { -not (Get-Command body -ErrorAction SilentlyContinue) }

Write-Output "== Install"
Check 'the installer finishes' { (Run-Installer 'install --quiet') -eq 0 }
Check 'the body command, the host, the ears worker and the setup program are in Program Files' {
  -not (@('body.exe', 'eyesnhands-host.exe', 'eyesnhands-ears.exe', 'eyesnhands-setup.exe') | Where-Object { -not (Test-Path (Join-Path $installDir $_)) })
}
Check 'the speech engine for the graphics chip and for the processor' { (Test-Path (Join-Path $installDir 'runtimes\vulkan\win-x64\ggml-vulkan-whisper.dll')) -and (Test-Path (Join-Path $installDir 'runtimes\win-x64\whisper.dll')) }
Check 'the third-party notices' { (Test-Path (Join-Path $installDir 'THIRD-PARTY-NOTICES.txt')) -and (Test-Path (Join-Path $installDir 'THIRD-PARTY-NOTICES-dotnet.txt')) }
Check 'the speech model was fetched, checked and picked (else E57: see the installer''s words)' { Test-Path (Join-Path $installDir 'models\model.json') }
if (Test-Path (Join-Path $installDir 'models\model.json')) { Write-Output ("      picked: " + (Get-Content (Join-Path $installDir 'models\model.json') -Raw)) }
Check 'the sign-in task' { Task-Exists }
Check 'body on the PATH' { (User-Path) -like "*$installDir*" }
Check 'the skill, with its version and hook' { (Get-Content (Join-Path $claude 'skills\eyesnhands\SKILL.md') -Raw) -match [regex]::Escape("This skill is version **$version**") }
Check 'the allow rules and the session-start hook' { $s = Get-Content (Join-Path $claude 'settings.json') -Raw; $s -match 'Bash\(body \*\)' -and $s -match 'PowerShell\(body \*\)' -and $s -match 'Skill\(eyesnhands\)' -and $s -match 'session-start' }
Check 'the notebook' { Test-Path (Join-Path $notebook 'INDEX.md') }
Check 'the entry in Settings > Apps' { Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\eyesNhands' }
Check 'the host answers: Ready, with its version' { $st = Body @('status'); $st.status -eq 'ok' -and $st.mode -eq 'ready' -and $st.host -eq $version }
$st = Body @('status')
Write-Output ("      this PC, read by the host: " + (($st.screens | ForEach-Object { "$($_.width)x$($_.height) at $($_.scale)%" }) -join ', ') + "; ears: $($st.ears) $($st.earsWhy)")

Write-Output "== Something to keep through an update"
Check 'a never-record entry is added' { (Body @('learn', 'never', '--add', 'eyesNhands clean-PC check')).status -eq 'ok' }
$modelFiles = Get-ChildItem (Join-Path $installDir 'models') -Filter *.bin -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name)|$($_.LastWriteTimeUtc.Ticks)" }
Read-Host 'Now press Esc three times (the status light turns red: STOPPED), then press Enter here'
Check 'Stopped' { (Body @('status')).mode -eq 'stopped' }

Write-Output "== Update (the same installer again)"
Check 'the installer finishes again' { (Run-Installer 'install --quiet') -eq 0 }
Check 'Stopped is kept' { (Body @('status')).mode -eq 'stopped' }
Check 'the settings are kept' { ((Body @('learn', 'never', '--list')).never) -contains 'eyesNhands clean-PC check' }
Check 'the speech model is kept, not fetched again' { (Get-ChildItem (Join-Path $installDir 'models') -Filter *.bin -ErrorAction SilentlyContinue | ForEach-Object { "$($_.Name)|$($_.LastWriteTimeUtc.Ticks)" }) -join ',' -eq ($modelFiles -join ',') }
Read-Host 'Now press Ctrl+Alt+R to re-arm, then press Enter here'
Check 'Re-armed: Ready' { (Body @('status')).mode -eq 'ready' }

Write-Output "== The demo"
Write-Output '   In Claude Code (a new window), type:  You have control of my PC: tell me what is on my screen'
Read-Host 'When Claude has told you what is on this PC''s screen, press Enter here'

if ($KeepInstalled) { Write-Output 'Left installed (-KeepInstalled).' }
else {
  Write-Output "== Uninstall, keeping the recordings"
  Check 'the uninstall finishes' { (Run-Installer 'uninstall --quiet --keep-recordings') -eq 0 }
  Start-Sleep -Seconds 5
  Check 'the program and the speech model are gone' { -not (Test-Path $installDir) }
  Check 'the sign-in task is gone' { -not (Task-Exists) }
  Check 'the PATH entry is gone' { -not ((User-Path) -like "*$installDir*") }
  Check 'the skill and its hooks are gone' { -not (Test-Path (Join-Path $claude 'skills\eyesnhands')) -and -not ((Get-Content (Join-Path $claude 'settings.json') -Raw -ErrorAction SilentlyContinue) -match 'body') }
  Check 'the entry in Settings > Apps is gone' { -not (Test-Path 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\eyesNhands') }
  Check 'the notebook is still there' { Test-Path (Join-Path $notebook 'INDEX.md') }
  Check 'the body''s state and settings are gone (the recordings, if any, are kept)' { -not (Test-Path (Join-Path $data 'public')) }

  Write-Output "== Uninstall again, deleting the recordings"
  Check 'the second uninstall finishes' { (Run-Installer 'uninstall --quiet --delete-recordings') -eq 0 }
  Check 'nothing of the body''s data is left' { -not (Test-Path $data) }
  Check 'the notebook is still there' { Test-Path (Join-Path $notebook 'INDEX.md') }
}

Write-Output ''
Write-Output "== Summary: $(($results | Where-Object { $_ -like 'PASS*' }).Count) passed, $(($results | Where-Object { $_ -like 'FAIL*' }).Count) failed"
$results | Where-Object { $_ -like 'FAIL*' }
