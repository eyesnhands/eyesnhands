# The developer's quick way to install eyesNhands on this PC from the repo (BL-6.1): build the one
# installer, then run it. It asks for one admin prompt; declining it installs nothing (E36).
#
#   powershell -ExecutionPolicy Bypass -File install\install.ps1              # build and install (or update)
#   powershell -ExecutionPolicy Bypass -File install\install.ps1 -Uninstall   # remove it; the notebook stays
#   powershell -ExecutionPolicy Bypass -File install\install.ps1 -ModelSource C:\tmp\ebody-models
#                                                                             # copy the speech models from a folder
param([switch]$Uninstall, [string]$ModelSource)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent

if ($Uninstall) {
  $setup = Join-Path $env:ProgramFiles 'eyesNhands\eyesnhands-setup.exe'
  if (-not (Test-Path $setup)) { Write-Output 'eyesNhands is not installed.'; exit 0 }
  $p = Start-Process $setup -ArgumentList 'uninstall' -Wait -PassThru
  exit $p.ExitCode
}

& (Join-Path $PSScriptRoot 'build-installer.ps1')
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$version = ((Select-Xml -Path (Join-Path $repo 'Directory.Build.props') -XPath '//Version').Node.InnerText | Select-Object -First 1)
$installer = Join-Path $repo "artifacts\eyesNhands-installer-$version.exe"
$arguments = 'install'
if ($ModelSource) { $arguments += " --model-source `"$((Resolve-Path $ModelSource).Path)`"" }
$p = Start-Process $installer -ArgumentList $arguments -Wait -PassThru
exit $p.ExitCode
