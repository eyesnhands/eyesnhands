# BL-6.1 — code-level design (developer note)

The one installer: everything but the speech model in one file, for a PC with nothing but Claude Code.

## The installer file (`install/build-installer.ps1`, Body.Installer)

- **The payload** is one folder: Body.Host, Body.Cli, Body.Ears and Body.Setup published
  self-contained for `win-x64` into the same output, so they share one copy of .NET (about 196 MB).
  `DebugType=none`, so no PDB path names the build PC. Whisper.net's targets copy every platform's
  natives; the script keeps only `runtimes/win-x64` (processor) and `runtimes/vulkan/win-x64`
  (graphics). Then the skill, `sample-speech.wav`, `THIRD-PARTY-NOTICES.txt` and .NET's own notices
  (`THIRD-PARTY-NOTICES-dotnet.txt`, from the runtime pack this build used).
- **Two checks stop the build**: (1) no file holds this PC's user name, computer name, profile path,
  repo path, or (in our own files) the screen sizes, as ASCII or UTF-16 (C-18); (2) every file is ours,
  is in .NET's runtime file lists (`data/RuntimeList.xml` of both runtime packs), or is a part the
  notices name (B-6). The second check found Microsoft.Extensions.AI.Abstractions and
  System.Numerics.Tensors (pulled in by Whisper.net); they were added to the notices.
- **The launcher** (`eyesNhands-installer.exe`, Body.Installer, namespace Body.Launcher) is published
  self-contained, single-file, trimmed and compressed (about 10 MB). The script appends the zipped
  payload and a 24-byte trailer: zip offset, zip length, `EYNHPAY1`. The .NET single-file host finds its
  bundle through a header offset stamped into the program, so bytes after the bundle are ignored.
  Result: `artifacts/eyesNhands-installer-<version>.exe`, 81 MB.
- At run time the launcher unzips into `%TEMP%\eyesNhands-setup-<random>` (refusing entries that point
  outside it), runs `eyesnhands-setup.exe` there with the same arguments, waits, deletes the folder.

## The setup program (Body.Setup, now a windowed program with `--quiet`)

- `Installer` (the owner's side) and `Elevated` (behind the one admin prompt) talk through a progress
  file: the admin copy appends lines, the owner's copy tails them (`LineTail`). Tags: `@body` (install
  folder in place), `@fetch <done> <total> <model>`, `@test <model>`, `@ears <outcome>`, `@task`,
  `@failed <why>`; anything else is a detail line. Cancel writes `<progress>.cancel`; the admin copy
  polls for it (`Progress`).
- The owner's files (PATH, skill, settings, notebook) are touched only after `@body`, so a declined
  prompt, a cancel before `@body`, or a failure before it, change nothing (E36). Exit codes: 0 done,
  1 not done, 2 wrong arguments, 3 cancelled before anything changed.
- `ISetupSystem` is the seam for everything Windows: the elevated run, PATH, waiting for the host,
  stopping the body, the sign-in task, the Apps entry (`HKLM\...\Uninstall\eyesNhands`), deleting a
  folder once a process has ended. `WindowsSystem` is the real one; the tests use a stand-in.
- **Update** (`Elevated.Install` over an existing folder): the sign-in task is ended and disabled, the
  host and ears worker that run from the folder are stopped, then `InstallFolder.Mirror` copies the
  payload in and removes files the new payload no longer has, keeping `models/`. A file in use (a
  `body` command a session is still running) is renamed `*.eyesnhands-old-*` and replaced; the old one
  is deleted when free, or at the next reboot (`MoveFileEx`). The data root (state, trust, recordings,
  settings) is never touched. The task is registered again (enabled) and started at the end, and also
  after a failure once the body was in place.
- A folder that has things in it but holds neither `eyesnhands-host.exe` nor `eyesnhands-setup.exe`
  is never written into or deleted (`--install-dir` mistakes).
- **The ears** (`ModelSetup`): the fetcher and the timer are delegates. The real timer runs the ears
  worker's `--speed-test`; when that run fails outright it runs it again with the processor only
  (`EYESNHANDS_EARS_CPU=1`) and records `processorOnly` in `models/model.json`; the host then starts
  the worker the same way (E58 on PCs whose graphics path fails). Cancel keeps fully fetched files, so
  the next run does not fetch them again.
- **Uninstall**: the recordings question (default no, U10's message box; `--delete-recordings` or
  `--keep-recordings` for a script), then the admin copy deletes the task, stops the host, the ears
  worker and the body commands that run from the install folder, deletes the data root except
  `private/recordings` when kept, removes the Apps entry and the install folder. When setup runs from
  inside the install folder (Settings > Apps), a hidden Windows PowerShell waits for both setup copies
  to end and deletes the folder. The owner's side takes away the PATH entry, the skill and the settings
  entries (a settings file the install created, now empty, is deleted), and the working folder.
- `UserPath` adds or removes only its own entry and leaves the rest of the owner's PATH byte for byte
  (found on this PC: an empty entry was dropped by the old split-and-join).
- `ThisPc` reads the screens (PerMonitorV2, so true sizes and scaling), the keyboard layout, the
  language and the text reader's languages, and shows them as a detail line. Nothing is stored.

## The skill

`SKILL.md` carries `{{VERSION}}`, filled at install with the setup program's version; step 1 of
"Starting" compares it with `host` from `body status` and tells the owner when they differ. The
session-start note already carries the host's version.

## Risks, and what could not be checked here

- The admin part cannot run on this PC in this session (no one to approve the prompt; the PC is
  locked). It is covered by the tests through the stand-in, and the real installer file was run
  through the launcher with `--skip-admin-part` into throwaway folders (install and uninstall).
  The payload's programs were run from the payload folder: `body status` (no host, then a host started
  from the payload answering `1.0.0`), and the ears worker's speed test on Vulkan and on the processor.
- C-18 needs a clean Windows account or virtual machine: `install/test-clean-pc.ps1`.
- No code signing (Before release), so SmartScreen warns about the installer and the admin prompt
  shows an unknown publisher.

## Changes made by the build checks run afterwards (2026-11-26)

- **The skill's header** (`skill/eyesnhands/SKILL.md`) was not valid YAML: the description was one
  unquoted line holding ": ". Claude Code ignored the whole header, the freeze hook included. It is now
  a folded block; `InstallerTests` reads the header, as written and as installed, with YamlDotNet
  (a test-only package).
- **`ClaudeConfig.AllowRules`** gains `Skill(eyesnhands)`: a skill that carries a hook asks for
  permission before it loads.
- **`FindRules.Match`** (Body.Core) gains two last fallbacks: neighbouring words run together, and, for
  queries with digits, O/D read as 0 and l/I as 1 inside words that hold a digit.
- **`TextReader.ReadPicture`** (Body.Host): the tiling and reading part, split from the screen grab, so
  it can be measured on drawn windows (`TextAndLookMeasureTests`).
- **The ears worker's test mode** gains `--me-wav <file>` and `--paced`: both sides of a call fed in
  100 ms pieces at the pace of real sound, stamped with the real time; it reports `feeding` and `fed`.
- **`tools/ears-check`**: `make-conversation.ps1` (a made-up call in two of Windows' voices) and the
  `ears-check` program (the real worker at below-normal priority, the PC kept busy, lateness of each
  line, `missed`, word error rate, and a watch of the system drive for anything written that holds
  sound).
- **`WhisperEngine`** (Body.Ears) creates its factory with `UseFlashAttention`, checks it on one second
  of silence, and makes the factory again without it if that fails; processors are built with
  `WithNoContext()`. `--speed-test` times the sample cut into `SpeedTestPieceSeconds` (3 s) pieces and
  reports `pieces` and `flashAttention` too. (A per-stretch `WithAudioContextSize` was measured and
  rejected: 11 % word errors.)

## Changes made by the first real install (2026-11-26, D-131)

The first run failed in the owner's part with "Access to the path is denied" and no file named:
`File.Move(settings.json.tmp, settings.json, overwrite)` is `MoveFileEx(REPLACE_EXISTING)`, which
Windows refuses (error 5) while any handle is open on the target, even one that shares everything
(checked on this PC). The skill had landed a moment before, and Claude Code re-read its settings.

- `ClaudeConfig.WriteWhole` writes `<file>.eyesnhands-new` and moves it over the file;
  `ClaudeConfig.WhenFree` retries an action on access denied, sharing violation (32), lock violation
  (33) or directory not empty (145), from 25 ms doubling to 500 ms, for up to 30 s, then throws an
  `IOException` naming the file. `Apply` writes through `WriteWhole`; the leftover is deleted on failure.
- `InstallSkill` no longer deletes the folder and copies it again: it writes each file through
  `WriteWhole` (skipping files already the same) and deletes files the payload no longer has.
  `RemoveSkill`, and the uninstall's delete of an empty settings file it created, go through `WhenFree`.
- `Installer.Install`: an exception in the owner's part, which runs inside the progress callback, used
  to end the whole tail, so the window stopped following the admin part (the ears row never changed).
  It is now caught: the Claude Code row shows failed, the admin part is followed to its end, the ears
  row shows its outcome, and the window ends with `SetupWords.ClaudeFailed` (exit 1).
- Tests: `SetupTests` (settings replaced once a reader lets go; the skill written over in place while
  watched and read; a file that stays busy is named and left as it was) and `InstallerTests` (Claude
  Code's part failing while the admin part finishes).
