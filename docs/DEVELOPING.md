# Developing eyesNhands

eyesNhands gives Claude Code a body on this Windows PC: it sees the screens, and (as the backlog
lands) uses the real mouse and keyboard, watches and learns, hears speech as words, and works while
the owner is away. Claude Code stays the brain; the body never calls an AI service.

The design is in [docs/features/eyes-n-hands/](features/eyes-n-hands/00-overview.md) (00–07),
the build decisions in [04b-build-decisions.md](features/eyes-n-hands/04b-build-decisions.md),
and the developer's per-item notes in [docs/dev/](dev/).

## What is built

| Backlog item | State |
|---|---|
| BL-1.1 First look | Built: the host, the `body` command, looks, runs, the status light, the skill, the installer |
| BL-1.2 Hands, with a kill switch | Built: move, click, drag, scroll, type, press; the ring; Esc three times → Stopped; re-arm; the freeze hook |
| BL-1.3 Gives way, aims at words, asks | Built: giving way, `wait`, `find` (Windows' text recognition), `confirm` with the on-screen question, `notify` |
| BL-2.1 Watching | Built: Learn mode, the watcher (activity log and pictures), the never-record list, the pause key, `learn forget`, the trimmer, `study begin`/`end` with the timeline |
| BL-2.2 Study sessions write the notebook | Built: `study detail` (the full log of a stretch), `study picture` within `picturesPerStudy`; the skill's study procedure (facts, guides, questions, history) |
| BL-2.3 The behaviour report, and picking jobs | Built: the trust record, `job list`, `job drop`; the skill's report (the ten parts, the job list, picking) |
| BL-3.1 It hears and writes the words | Built: the ears worker (Whisper on this PC, per-app sound, the microphone), the transcript, `hear` in a run, the words window, setup's model fetch, check and speed test |
| BL-3.2 It hears the right things, reliably | Built: the echo rule, following device changes, `mixed`, the never-hear list, the 5-minute limit with `missed` lines, worker restarts (three in an hour), no-microphone handling, stepping days and *Save this day*; calls heard through the whole PC's sound and the microphone fixed (1.1.1, D-143, D-144) |
| BL-3.3 It learns from what it hears | Built: calls in the timeline, words merged into `study detail` within `wordsPerStudy`, word counts in the study answers, `learn words --set`; the skill's `heard` facts, people and talking pages, the report's *Calls* part |
| BL-4.1 Handing over a job, and running it with stops | Built: agreements and `job agree` (the U4 card), Interaction runs of a job, the end question (U5), clean runs |
| BL-4.2 Earning trust, and stepping back | Built: the promotion question, `earned`, stepping back on a no, a correction or a changed agreement, `job reset`, `job runs`, *Jobs and trust* in the menu (now the *Routines* window, BL-7.2) |
| BL-5.1 Leave it in charge | Built: the away card (U6), the away clock and `away wait`, Autonomous runs that answer `confirm` by the agreement and park paying, the session's look limit, `away stop`, `away report` |
| BL-5.2 Coming back, and when things go wrong | Built: *Are you back?* (and carrying on after five quiet minutes), Windows locking → `blocked`, `no-claude`, carrying on after a host restart, a missed job run once, Esc three times → `stopped` |
| BL-6.1 One installer on a clean PC | Built: one installer file that carries its own .NET and everything but the speech model, the setup window (U10), update keeping state, uninstall, the third-party notices, the skill's version check; the clean-PC check is a script for the owner (C-18) |
| BL-7.1 Save a routine, and run it by name | Built (1.1.0, D-137): guide headers with `title`, `description` and `blanks`; `begin --mode action --job <routine> --fill "month=Dec 2026"`; `filled` in `begin`, `status` and the run record; `title`, `description`, `blanks`, `runs`, `problem` in `job list`; the blanks in `job runs`; `owner/routines` → `owner/rhythm` (setup moves it); the skill's routines page |
| BL-7.2 See the routines | Built: *Routines* in the light's menu opens the Routines window (U11) — each routine's steps, blanks, trust and runs, *Copy the words for Claude*, *Edit the steps*, *Open its folder*; real input only, never in a picture |

## The parts

```
src/Body.Core     the rules and the host's brain (no Windows calls; unit-tested)
src/Body.Host     eyesnhands-host.exe — always on, in the owner's session, admin rights via its sign-in task
src/Body.Cli      body.exe — the command Claude runs; one line of JSON back, exit code 0 only on "ok"
src/Body.Ears     eyesnhands-ears.exe — the ears worker: sound in, words out (Whisper, on this PC); keeps no rules, writes no sound
src/Body.Setup    eyesnhands-setup.exe — install, update and uninstall; the setup window (U10)
src/Body.Installer eyesNhands-installer.exe — the one installer: unpacks the body it carries and runs setup
skill/eyesnhands  the Claude Code skill (SKILL.md and one page per mode)
tests/            xUnit: Body.Core.Tests (rules, engine on stand-ins), Body.Integration.Tests (command ↔ host, installer)
install/          build-installer.ps1 (makes the installer), install.ps1 (build and install here),
                  test-clean-pc.ps1 (the scripted check on a clean PC), THIRD-PARTY-NOTICES.txt
tools/ears-check  the C-13 and C-17 check: a made-up call, the real ears worker, a report
```

## Build and test

```
dotnet build
dotnet test
```

Both run from the repo root. The tests need no real screen: the Windows edges are replaced by
stand-ins, and the integration tests run the real `body.exe` against a real channel.

Build checks that run from the repo (results in `04b-build-decisions.md`):

- **C-13 and C-17** — the ears keep up, and no sound reaches the disk. Make a made-up two-person call
  with Windows' own voices, then run the real ears worker on it at the pace of real sound with the PC
  kept busy; it reports how late each line came, `missed`, the word error rate, and any file written
  that holds sound:

  ```
  powershell -ExecutionPolicy Bypass -File tools\ears-check\make-conversation.ps1 -Out C:\tmp\ears-check -Minutes 60
  dotnet build tools\ears-check -c Release
  tools\ears-check\bin\Release\net10.0-windows\ears-check.exe --ears <eyesnhands-ears.exe> --model <ggml model> --sample C:\tmp\ears-check --busy 12
  ```

- **C-8 and C-1** — the text reader on 9-point text, and window looks at each shrink: set
  `EYESNHANDS_SNAPSHOT_DIR` to a folder and run `dotnet test --filter TextAndLookMeasureTests`; the
  numbers and pictures land there (including a window of made-up words for reading blind).

## The installer

### Making it

```
powershell -ExecutionPolicy Bypass -File install\build-installer.ps1
```

It makes `artifacts\eyesNhands-installer-<version>.exe` (about 81 MB): a small launcher with the whole
body, zipped, on its end. The body is published self-contained for 64-bit Windows, so the PC needs no
.NET, nothing but Claude Code. It holds the body command, the host, the ears worker with the speech
engine for the graphics chip (Vulkan) and for the processor, the setup program, the skill, the speech
sample for the speed test, and the third-party notices (`install\THIRD-PARTY-NOTICES.txt`, plus .NET's
own). Only the speech model is fetched, at setup. Before packing, the build stops if anything in it
names this PC, its screens or this user, or if a file is neither ours, nor .NET's, nor in the notices.

### Installing and updating

Run the installer. It shows the setup window and asks for **one admin prompt**; declining it installs
nothing. Then it:

- puts the program in `%ProgramFiles%\eyesNhands` (only an admin can change it), and an entry in
  Settings > Apps;
- registers the sign-in task **eyesNhands body host**: starts the host at sign-in with admin rights,
  checks every minute and starts it again if it stopped, one copy only;
- puts `body` on the owner's PATH (only that entry; the rest of the PATH is left as it is);
- installs the skill to `%USERPROFILE%\.claude\skills\eyesnhands`, with the body command's full path
  and the version in it;
- adds to `%USERPROFILE%\.claude\settings.json` the allow rules `Bash(body *)` and `PowerShell(body *)`,
  `Skill(eyesnhands)` (Claude Code asks before it loads a skill that carries a hook), and a
  session-start hook (a copy of the original is kept as `settings.json.before-eyesnhands`);
- creates the notebook at `%USERPROFILE%\eyesNhands\notebook`, with its own git history;
- sets up the ears: fetches the speech model (large-v3-turbo, 574 MB) from its fixed address, checks
  its fingerprint, and times it on the sample cut into 3-second pieces, the size a call is heard in;
  it keeps it when it runs at least twice as fast as speech, else fetches and times the small one
  (190 MB), else sets the ears off and says so. If the
  model cannot be fetched, the eyes and hands are ready and the ears wait for the next run;
- shows **Ready**, and what it read about the PC (screens, scaling, keyboard, language, the text
  reader's languages). Nothing about a PC is built in: the host reads it all at every start.

Claude Code can stay open while it runs. It reads its settings and skills again whenever they change,
and Windows will not replace a file that is open, so setup writes each file whole and waits (up to half
a minute) while Claude Code is reading it. If that part still fails, the window follows the rest to its
end and says so; running the installer again finishes it.

Running a newer installer is the update: the host stops, the program is replaced (a `body` command a
session is still running included), and the host starts again. Stopped, the trust record, the
recordings, the settings and a speech model whose fingerprint still matches are kept. `body status`
gives the host's version, and the skill tells the owner when it and the host differ.

Switches, for scripts: `--quiet` (plain lines, no window), `--model-source <folder>` (copy the models
from a folder instead of fetching), `--skip-model`, `--freeze-in-settings` (C-3's fallback). Exit code
0 is done, 1 not done, 3 cancelled. The developer's shortcut builds and installs in one go:

```
powershell -ExecutionPolicy Bypass -File install\install.ps1 [-ModelSource C:\tmp\ebody-models]
```

Open a new Claude Code window afterwards so it finds `body`. In VS Code, restart VS Code itself: a new
Claude Code window there still has the PATH that VS Code started with.

### Uninstalling

From Settings > Apps, or `eyesNhands-installer-<version>.exe uninstall`, or
`powershell -ExecutionPolicy Bypass -File install\install.ps1 -Uninstall`. It asks whether to delete
the recordings (the activity log, the pictures and the transcripts; no unless you say yes), then
removes the program, the speech model, the sign-in task, the Settings > Apps entry, the PATH entry,
the allow rules and the hook, the skill and the working folder. It leaves the notebook. For scripts:
`uninstall --quiet --keep-recordings` or `--delete-recordings`.

### On a clean PC (C-18)

On a Windows account or a virtual machine that has never had eyesNhands, with only Claude Code:

```
powershell -ExecutionPolicy Bypass -File test-clean-pc.ps1 -Installer .\eyesNhands-installer-1.1.1.exe
```

It installs, updates and uninstalls, checking each step (approve three admin prompts; it asks for Esc
three times and for Ctrl+Alt+R once, and for the demo in Claude Code).

## Use

In Claude Code: *"You have control of my PC: tell me what is on my screens."* The skill checks
`body status`, reads the notebook's INDEX, opens a run, takes a `map` look and a `window` look, views
them and describes both screens. The status light at the top of the main screen shows *Action*, the
task in a few words and the looks used; afterwards *Ready* (after ten seconds it shrinks to the icon by
the clock).

```
body status
body begin --mode action --task "Tell me what is on my screens"
body look map              # both screens, small
body look                  # the window in front
body look close --at L2:640,300
body end --result done
```

Points are always named inside a look (`L42:613,208`); no verb takes real screen positions. The whole
contract is [03b-command-contract.md](features/eyes-n-hands/03b-command-contract.md).

The hands (inside a run only):

```
body move L2:640,300                       # a hover: glides there, presses nothing
body click L2:640,300 [--button right] [--times 2] [--with ctrl]
body drag L2:10,10 L2:300,200
body drag L2:10,10 L2:60,40 L2:120,50 L2:180,30   # 3+ points: one held stroke along the path
body scroll L2:600,400 down [--notches 5]
body type "Roses are red"                  # key by key
body press ctrl+s
```

Each takes `--speed watch|normal|fast` (the `speed` setting otherwise). The pointer glides on a slight
curve in many small steps — it never jumps — with a green ring around it, rests, then presses. Each
answer has a `peek` (a small picture of the spot once the screen settled) and the `window` that got
the input.

## Giving way and asking

During a run, a real key press, click or wheel turn, or a real mouse move of more than
`giveWayPixels` (30), pauses it: the hands let go, the command answers `gave-way`, and the notice says
*Paused — you have the mouse. Ctrl+Alt+Y to carry on, Ctrl+Alt+N to end.* `body wait` reports which.

```
body find "Save"                                   # points of each match in the latest look; not a look
body confirm --kind pay --step "Buy the test item" # the on-screen question; only the owner answers
body notify "Waiting for you — see Claude Code" --waiting
body wait
```

`confirm` shows the card *eyesNhands asks* with the kind of step (**PAY** in red for paying) at the
lower right of the screen in use. Only the owner's real Ctrl+Alt+Y / Ctrl+Alt+N or a real click on its
buttons answers it; silence is never a yes (`no-answer` after `confirmWaitSeconds`, 240).

## Learn mode (watching)

```
body learn start | stop
body learn never --list | --add app:whatsapp | --add title:"Tax return" | --remove <entry>
body learn forget --from 2026-11-26T09:00 --to 2026-11-26T10:00
body study begin [--from 2026-11-20] [--to 2026-11-26]      # hands over the timeline as a text file
body study detail --from 2026-11-26T09:00 --to 2026-11-26T09:30   # the full log of a stretch
body study picture --at 2026-11-26T09:12                     # one recorded picture, shrunk; counts against picturesPerStudy (40)
body study end
```

The watcher records, in the private store, exactly the activity log of 02 §9 — `focus`, `click` (with
the words read at that place), `shortcut`, `typing` (counts only, never which keys), `scroll`, `idle`
and `back`, `paused` and `resumed`, `skipped` — and pictures of the window in use: when a window
comes to the front, after a click (at most one every 5 s), at least one a minute while the owner is
active, none while idle, and never one that shows no change. It records the owner's real input only,
never during a run, never while the PC is locked, and never the body's own windows. A never-record
window (password managers, *bank*/*banking* titles, private browser windows, and whatever the owner
adds) leaves one `skipped` line and nothing else. **Ctrl+Alt+P** pauses and carries on — the owner's
real keys only. The trimmer deletes the log and pictures after `keepRecordingsDays` (14) and the oldest
pictures first over `recordingsDiskLimitGb` (5).

## The ears

The ears worker is a helper of the host, started with it, at normal priority. It hears the sound
each app plays (as `them`, with the app) and the microphone while an app is using it (as `me`), finds
the stretches of speech and turns them into words with Whisper — on the graphics chip through Vulkan
when it can, on the processor otherwise. **No sound is ever written anywhere**; only the words, one
transcript line per stretch (`at`, `until`, `who`, `app`, `words`, `unclear`), in the private store,
kept `keepTranscriptsDays` (90). The host decides what is heard and where each line goes: the
transcript while watching, the run's hearing during a run (the PC's sound only), nowhere while paused,
Stopped, or for an app on the never-record or never-hear list.

```
body learn ears on | off
body learn never-hear --list | --add app:spotify | --remove <entry>
body learn words --set <notebook>\words.md          # the names and terms the owner uses: spelled right from then on
body hear [--last <seconds>] [--wait-quiet <seconds>]    # in a run: the words the PC played, as a text file
```

*Show the words* in the light's menu opens *Words heard*: today's lines as they come, the days still
kept, and *Save this day* — real input only. Setup fetches the speech model from its fixed address,
checks its SHA-256 fingerprint, times it on a built-in sample cut into call-sized pieces and keeps the
large model when it runs at least twice as fast as speech, otherwise the small one
(`models\model.json` in the install folder says which). The host checks the fingerprint again before
every load. The engine uses flash attention when the graphics chip can, and hears each stretch on its
own, without the words of the one before.

## Jobs

```
body job list              # every job: trust (seen, interaction, earned), cleanRuns, agreed, schedule, lastRun
body job agree <job>       # shows jobs/<job>/agreement.md on screen; the owner's real yes hands it over (interaction, 0)
body begin --mode interaction --job <job>      # every step that matters: body confirm --kind <kind> --step "…"
body end --result done     # asks "Did it do this the way you would?"; answers clean, cleanRuns, trust, promoted
body job reset <job> --why "<correction>"      # back to interaction with 0
body job runs <job>        # every run: date, mode, looks, minutes, stops, result, clean
body job drop <job>        # the owner no longer wants it done: back to seen, no agreement
```

A job is a folder of the notebook with a guide (`jobs/<job>/guide.md`): that makes it `seen`. Its trust
lives in the host's own record in the private store — nothing written in the notebook changes it, and
only the owner's real keys raise it. Three clean Interaction runs in a row (every stop and the end
question answered yes) bring *Let it do "<job>" alone while you are away?*; a yes makes it `earned`.
A no at a stop or at the end, a correction (`job reset`), or any change to the agreement page sends it
back to `interaction` with 0.

## Away sessions

```
body away start --until 16:00 [--looks 400]   # the away card; only the owner's real yes starts it
body away wait                                # run in the background: ends when a job is due, or the session ends
body begin --mode autonomous --job <job>      # only an earned job with an unchanged agreement, in an away session
body away stop                                # ended: owner-back
body away report [<away>]                     # the facts for the away report
```

The host is the clock: `away wait` hands out one due job at a time, from the schedules in the
agreements as they stood when the owner said yes; a job missed several times runs once. In an
Autonomous run `confirm` is answered by the host — `yes` by the agreement for a kind it covers, `park`
by rule for paying or anything else. The PC and its screens are kept awake. The session ends at its
time (`until`), at its look limit (`limit`), on `away stop` or *Are you back?* → Ctrl+Alt+N
(`owner-back`), on the kill switch (`stopped`), when Windows locks or signs out (`blocked`), or 15
minutes after a job came due with nobody asking for it (`no-claude`). A host restart before the end
time carries the session on.

## The kill switch

**Esc three times within 1.5 seconds** on the real keyboard stops everything: the hands stop before
their next event and let go of every key and button, the light turns red (*STOPPED — Ctrl+Alt+R to
re-arm*), the run ends as `stopped`, every `body` verb but `status` answers `stopped`, every key or
click any program sends is dropped, and the Claude Code session that had control has every tool call
refused by the skill's hook. Stopped survives a restart of the host and of the PC. Only the owner's
real **Ctrl+Alt+R**, or *Re-arm* in the light's menu clicked with the real mouse, re-arms; nothing
restarts by itself. Esc pressed by a program never counts.

## Where things live

| What | Where |
|---|---|
| Program | `%ProgramFiles%\eyesNhands` |
| Speech model, and the choice setup made (`model.json`) | `%ProgramFiles%\eyesNhands\models` — removed by uninstall |
| Private store (state, runs, trust, the recordings and transcripts) | `%ProgramData%\eyesNhands\<user SID>\private` — SYSTEM and administrators only |
| Public mirror (state for the hooks, `settings.json`, `host.log`) | `%ProgramData%\eyesNhands\<user SID>\public` — the owner reads, the host writes |
| Working folder (looks; deleted when the run ends) | `%LOCALAPPDATA%\eyesNhands\work` |
| Notebook | `%USERPROFILE%\eyesNhands\notebook` |

Settings are changed from the light's menu (*Settings* opens them with the host's rights), so Claude
cannot raise its own limits.

## A developer's copy

Set `EYESNHANDS_ROOT` to a folder and everything (data, work, notebook, the channel) lives there,
apart from any installed copy:

```
set EYESNHANDS_ROOT=C:\tmp\ebody-dev
src\Body.Host\bin\Debug\net10.0-windows10.0.19041.0\eyesnhands-host.exe
src\Body.Cli\bin\Debug\net10.0-windows\body.exe status
```

Started by hand the host runs with your own rights, so it cannot act in admin windows.

## Habits (D-36)

Length alone is no reason to split a file; new logic gets its tests in the same change; this README is
updated in the same change; logs carry times, counts and status words only — never typed text, window
titles or words heard. Nothing is committed or pushed unless the owner asks.
