# BL-1.1 — code-level design (developer note)

Developer notes live in `docs/dev/` and may name code. The design docs (00–07) never do.

## Solution

| Project | Target | Role |
|---|---|---|
| `src/Body.Core` | `net10.0` | The rules and the host's brain (`BodyEngine`), no Windows calls. Edges are interfaces in `Edges.cs`. |
| `src/Body.Host` | `net10.0-windows10.0.19041.0`, WinForms, PerMonitorV2 | `eyesnhands-host.exe`: the pipe server, the Windows edges (screens, capture, windows), the status light, the store. |
| `src/Body.Cli` | `net10.0-windows` | `body.exe`: argv → pipe → one JSON line; `host start`; the hook entry points. |
| `tests/Body.Core.Tests` | `net10.0` | Unit tests of the rules and the engine with fakes. |
| `tests/Body.Integration.Tests` | `net10.0-windows` | The real `body.exe` against the real pipe server hosting the engine with fake edges. |
| `skill/eyesnhands` | — | The skill (SKILL.md + one page per mode). |
| `install/install.ps1` | — | The developer's installer (BL-6.1 replaces it with the one installer). |

## Where things live (resolved at every start, nothing fixed to this PC)

| What | Installed | Dev (`EYESNHANDS_ROOT` set) |
|---|---|---|
| Program | `%ProgramFiles%\eyesNhands` (admin-only write) | build output |
| Private store | `%ProgramData%\eyesNhands\<user SID>\private` (SYSTEM + Administrators only) | `<root>\data\private` |
| Public mirror (state for the hooks, settings, host log) | `%ProgramData%\eyesNhands\<user SID>\public` (admins write, owner reads) | `<root>\data\public` |
| Working folder (looks, peeks) | `%LOCALAPPDATA%\eyesNhands\work` | `<root>\work` |
| Notebook | `%USERPROFILE%\eyesNhands\notebook` (its own git history) | `<root>\notebook` |
| Pipe | `\\.\pipe\eyesnhands-<user SID>` | `\\.\pipe\eyesnhands-dev-<hash of root>` |

Settings are a file in the public mirror: the owner and Claude can read it; only the elevated host (and
an elevated editor opened from the menu) can write it, so Claude cannot raise its own limits or empty
the never-record list.

## The channel (D-28)

- Named pipe, many instances, async. DACL: the owner's SID read/write, an explicit deny for the
  NETWORK SID; owner of the pipe object set to the owner's SID (an elevated process would otherwise
  make Administrators the owner).
- Request: one line of JSON `{"argv":[…],"cwd":"…","pid":n}`. Answer: one line of JSON.
- The command parses nothing: the host parses argv with `Args` and answers `bad-request` itself.
  `host start` and `hook …` are the only verbs the command handles locally.
- Output is ASCII-only JSON (non-ASCII escaped), so PowerShell 5.1, pwsh and Git Bash all read it.

## Engine (BL-1.1 slice)

- `HostState` (persisted, private): stopped flag, learn flag, the open run, counters. Mode is derived:
  stopped › away › run mode › learn › ready.
- `status`, `begin --mode action --task`, `end --result done|parked|failed [--note]`,
  `look [map|window|close] [--at <point>]`. Every other verb answers `bad-request` ("not in this
  version") until its PBI.
- Looks: `LookBook` per run. A look records its region in physical pixels, its shrink, the screen
  layout version, the give-way epoch, and a z-ordered snapshot of the visible top-level windows. A
  point maps to `region + (x+0.5)·scale`. Stale when: the layout changed, the epoch moved, or the
  window that was under that point moved, resized or closed.
- Picture sizes (`PictureFit`): `map` ≤ 800 tokens, `window` ≤ 1 100 tokens and ≤ 1 280 wide, `close`
  960×720 physical at true size. Never upscaled. Tokens = ⌈w/28⌉·⌈h/28⌉.
- Run watchdog: `Tick()` every 15 s from the host; a run with no command in progress and no activity
  for 15 minutes ends `interrupted`.
- The host keeps the display and the system awake while a run is open (answers C-7 either way).

## Edge cases

- Host restart with a run open → the run is recorded `interrupted` at start (E9).
- `look` at the limit → `limit-reached`, no file, no count.
- Screens change → layout version bump, all looks stale; `status` reads the screens fresh each time.
- A black capture (protected video, a stale DisplayLink frame) is detected (near-uniform black) and
  retried once; a `window` look then falls back to the window's own rendering; if still black the
  answer is `ok` with `"blank":true` so Claude never takes it as a good picture (C-12).
- The body's own windows are excluded from every capture (`WDA_EXCLUDEFROMCAPTURE`).

## Risks surfaced before coding

1. **Admin prompt.** Installing needs the owner's UAC yes; this session runs without admin rights, so
   the scripted install and C-10/C-3 are verified on a dev host and a temp profile, and the real
   install is an owner step.
2. **Readability vs. the token cap (C-1).** A maximised wide window shrunk to fit 1 100 tokens is
   a 2× shrink or more; text may not be readable. Measured in the build check; the answer may force a
   decision (04b).
3. **Session identity for the freeze (D-30).** The session id exists only in hook input, so the
   PreToolUse hook registers the session that runs `body begin`; see BL-1.2.
