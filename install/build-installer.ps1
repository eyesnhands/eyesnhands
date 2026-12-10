# Builds the one installer for eyesNhands (BL-6.1, D-56):
#
#   powershell -ExecutionPolicy Bypass -File install\build-installer.ps1
#
# Result: artifacts\eyesNhands-installer-<version>.exe — a small program with the whole body, zipped,
# on its end. It holds the body command, the host, the ears worker with the speech engine for the
# graphics chip and for the processor, the setup program (sign-in task, skill and hooks, allow rules),
# the skill, the speech sample for the speed test and the third-party notices. It carries its own .NET,
# so a PC needs nothing but Claude Code. Only the speech model is fetched, at setup (D-50).
#
# Before packing, two checks stop the build:
#   - nothing in it names this PC, its screens or this user (C-18);
#   - every file that is not ours or .NET's has its third-party notice (B-6).
param([switch]$KeepPayload)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$art = Join-Path $repo 'artifacts'
$payload = Join-Path $art 'payload'
$stubDir = Join-Path $art 'installer-stub'
$zip = Join-Path $art 'payload.zip'

$version = ((Select-Xml -Path (Join-Path $repo 'Directory.Build.props') -XPath '//Version').Node.InnerText | Select-Object -First 1)
if (-not $version) { throw 'No <Version> in Directory.Build.props' }
$final = Join-Path $art "eyesNhands-installer-$version.exe"

function Step($text) { Write-Output "== $text" }

# 1. The body, self-contained for 64-bit Windows, in one folder (they share one copy of .NET).
Step "Publishing the body $version"
foreach ($dir in $payload, $stubDir) { if (Test-Path $dir) { Remove-Item -Recurse -Force $dir } }
foreach ($project in 'Body.Host', 'Body.Cli', 'Body.Ears', 'Body.Setup') {
  dotnet publish (Join-Path $repo "src\$project") -c Release -r win-x64 --self-contained true -o $payload --nologo -v quiet `
    -p:DebugType=none -p:DebugSymbols=false -p:GenerateDocumentationFile=false
  if ($LASTEXITCODE -ne 0) { throw "dotnet publish $project failed" }
}

# Only the 64-bit Windows speech engines: Whisper.net's packages also bring Linux, macOS and other Windows builds.
$runtimes = Join-Path $payload 'runtimes'
Get-ChildItem $runtimes -Directory | Where-Object { $_.Name -notin 'win-x64', 'vulkan' } | Remove-Item -Recurse -Force
Get-ChildItem (Join-Path $runtimes 'vulkan') -Directory | Where-Object { $_.Name -ne 'win-x64' } | Remove-Item -Recurse -Force

Copy-Item -Recurse (Join-Path $repo 'skill') (Join-Path $payload 'skill')
Copy-Item (Join-Path $repo 'src\Body.Ears\sample\sample-speech.wav') $payload
Copy-Item (Join-Path $repo 'install\THIRD-PARTY-NOTICES.txt') $payload

# .NET's own notices, from the runtime pack this build used.
$nuget = ((dotnet nuget locals global-packages -l) -replace '^global-packages:\s*', '').Trim()
$rtConfig = Get-Content (Join-Path $payload 'body.runtimeconfig.json') -Raw | ConvertFrom-Json
$netVersion = ($rtConfig.runtimeOptions.includedFrameworks | Where-Object { $_.name -eq 'Microsoft.NETCore.App' }).version
$netPack = Join-Path $nuget "microsoft.netcore.app.runtime.win-x64\$netVersion"
$deskPack = Join-Path $nuget "microsoft.windowsdesktop.app.runtime.win-x64\$netVersion"
$netNotices = Get-ChildItem $netPack -File | Where-Object { $_.Name -ieq 'THIRD-PARTY-NOTICES.TXT' } | Select-Object -First 1
if (-not $netNotices) { throw ".NET's third-party notices were not found in $netPack" }
Copy-Item $netNotices.FullName (Join-Path $payload 'THIRD-PARTY-NOTICES-dotnet.txt')

# 2. The checks.
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

public static class PayloadScan
{
    // Finds any of the needles, as ASCII or UTF-16, ignoring case, in every file under a folder.
    public static string[] Find(string dir, string[] files, string[] needles)
    {
        var patterns = new List<KeyValuePair<string, byte[]>>();
        foreach (var n in needles)
        {
            if (string.IsNullOrEmpty(n) || n.Length < 4) continue;
            var lower = n.ToLowerInvariant();
            patterns.Add(new KeyValuePair<string, byte[]>(n, Encoding.ASCII.GetBytes(lower)));
            patterns.Add(new KeyValuePair<string, byte[]>(n + " (UTF-16)", Encoding.Unicode.GetBytes(lower)));
        }
        var hits = new List<string>();
        foreach (var f in files)
        {
            var b = File.ReadAllBytes(f);
            for (var i = 0; i < b.Length; i++) { var c = b[i]; if (c >= 65 && c <= 90) b[i] = (byte)(c + 32); }
            foreach (var p in patterns)
                if (IndexOf(b, p.Value) >= 0) hits.Add(f.Substring(dir.Length).TrimStart('\\') + ": " + p.Key);
        }
        return hits.ToArray();
    }

    private static int IndexOf(byte[] hay, byte[] needle)
    {
        var first = needle[0];
        for (var i = Array.IndexOf(hay, first); i >= 0 && i <= hay.Length - needle.Length; i = Array.IndexOf(hay, first, i + 1))
        {
            var j = 1;
            while (j < needle.Length && hay[i + j] == needle[j]) j++;
            if (j == needle.Length) return i;
        }
        return -1;
    }
}
'@

Step 'Checking that nothing in it names this PC, its screens or this user (C-18)'
$all = Get-ChildItem $payload -Recurse -File
$ours = $all | Where-Object { $_.Name -match '^(body|eyesnhands-[a-z]+|Body\.Core)\.' -or $_.FullName -like (Join-Path $payload 'skill\*') }
$pcNeedles = @($env:USERNAME, $env:COMPUTERNAME, $env:USERPROFILE, $repo, (Split-Path $repo -Leaf), $env:USERDOMAIN) | Where-Object { $_ } | Select-Object -Unique
$hits = [PayloadScan]::Find($payload, [string[]]($all.FullName), [string[]]$pcNeedles)
# The screens of the PC it was built on: their widths, in our own files (in other files a number is just a number).
$screenNeedles = @()
Add-Type -AssemblyName System.Windows.Forms
foreach ($s in [System.Windows.Forms.Screen]::AllScreens) { $screenNeedles += "$($s.Bounds.Width)x$($s.Bounds.Height)"; $screenNeedles += "$($s.Bounds.Width)×$($s.Bounds.Height)" }
$hits += [PayloadScan]::Find($payload, [string[]]($ours.FullName), [string[]]($screenNeedles | Select-Object -Unique))
if ($hits.Count -gt 0) { $hits | ForEach-Object { Write-Output "  names this PC: $_" }; throw 'The installer would name this PC (C-18).' }

Step 'Checking that every third-party file has its notice (B-6)'
$dotnetFiles = @{}
foreach ($pack in $netPack, $deskPack) {
  $list = Join-Path $pack 'data\RuntimeList.xml'
  if (-not (Test-Path $list)) { throw "No file list in $pack" }
  foreach ($f in (Select-Xml -Path $list -XPath '//File').Node) { $dotnetFiles[[IO.Path]::GetFileName($f.Path).ToLowerInvariant()] = $true }
}
# The parts install\THIRD-PARTY-NOTICES.txt names (a test checks the file names each of them).
$noticed = '^(NAudio\.[A-Za-z]+\.dll|Whisper\.net\.dll|whisper\.dll|ggml-[a-z]+-?whisper\.dll|ggml-whisper\.dll|Microsoft\.Windows\.SDK\.NET\.dll|WinRT\.Runtime\.dll|Microsoft\.Extensions\.AI\.Abstractions\.dll|System\.Numerics\.Tensors\.dll)$'
$unknown = $all | Where-Object {
  $n = $_.Name
  -not ($ours -contains $_) -and
  -not $dotnetFiles.ContainsKey($n.ToLowerInvariant()) -and
  -not ($n -match $noticed) -and
  -not ($n -match '^(sample-speech\.wav|THIRD-PARTY-NOTICES(-dotnet)?\.txt|createdump\.exe)$')
}
if ($unknown) { $unknown | ForEach-Object { Write-Output "  no notice: $($_.FullName.Substring($payload.Length + 1))" }; throw 'Add these parts to install\THIRD-PARTY-NOTICES.txt (B-6).' }

# 3. Pack: the launcher, then the zip, then where the zip is.
Step 'Packing'
if (Test-Path $zip) { Remove-Item -Force $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)

dotnet publish (Join-Path $repo 'src\Body.Installer') -c Release -r win-x64 --self-contained true -o $stubDir --nologo -v quiet `
  -p:PublishSingleFile=true -p:PublishTrimmed=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish Body.Installer failed' }

if (Test-Path $final) { Remove-Item -Force $final }
$out = [IO.File]::Create($final)
try {
  $stub = [IO.File]::OpenRead((Join-Path $stubDir 'eyesNhands-installer.exe')); $stub.CopyTo($out); $stub.Close()
  $offset = $out.Position
  $z = [IO.File]::OpenRead($zip); $z.CopyTo($out); $z.Close()
  $length = $out.Position - $offset
  $out.Write([BitConverter]::GetBytes([long]$offset), 0, 8)
  $out.Write([BitConverter]::GetBytes([long]$length), 0, 8)
  $mark = [Text.Encoding]::ASCII.GetBytes('EYNHPAY1')
  $out.Write($mark, 0, 8)
} finally { $out.Close() }

Remove-Item -Force $zip
Remove-Item -Recurse -Force $stubDir
if (-not $KeepPayload) { Remove-Item -Recurse -Force $payload }
$mb = [math]::Round((Get-Item $final).Length / 1MB, 1)
Write-Output "Built $final ($mb MB)"
