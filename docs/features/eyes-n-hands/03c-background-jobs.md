# eyesNhands — Background Jobs

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears worker (Job 3), and hearing in the shared rules, the trimmer and
the run watchdog (D-44 to D-55).

Seven things run by themselves. Five are parts of the body host. One, the ears worker, is a
helper program the host starts and watches. One is a Windows task that keeps the host alive. An
eighth, the waiting command, runs on the Claude Code side.

## Shared rules

- **No network.** None of them opens a connection (INV-12). Only the installer does, once, to
  fetch the speech model.
- **Stopped.** While Stopped, only the listener and the trimmer work. Nothing records, nothing is
  heard and nothing acts (INV-2).
- **The light.** Whatever records, hears or acts shows on the status light (INV-6).
- **Logs** hold times, counts and status words only, and never words heard (03 §10).
- **Shutdown.** When the host stops, the hands let go first, the ears drop any waiting sound, the
  watcher finishes the line it is writing, and the listener stops last.

## Job 1 — The listener

- **Trigger and cadence:** every real key and mouse event, in every mode, for as long as the host
  runs (INV-3).
- **What it does:** tells real input from sent input, and hands real events to the kill switch,
  giving way, the questions, the pause key and the watcher.
- **Speed:** it answers Windows at once and does no slow work itself (03 §6).
- **Failure:** a stalled or removed listener is found by the hands (D-31), or by the one-minute
  check. The host restores it once. If that fails, the mode becomes Stopped with a reason (E8).
- **Concurrency:** one listener serves everything. There is no second one for the watcher.
- **Seen by the owner:** the light says *cannot hear the keyboard* when it fails.

## Job 2 — The watcher

- **Trigger:** watching is `on`: Learn mode, not paused, no run and no away session.
- **Cadence:**
  - one log line per event, as it happens;
  - a picture when a window comes to the front;
  - a picture after a click, once the screen settles, at most one every 5 seconds;
  - at least one picture a minute while the owner is active, and none while idle;
  - a picture that shows no change is not kept.
- **What it never does:** save which keys were typed (INV-4); record sent input, or anything
  during a run (INV-5); record a never-record window (R-16); record the body's own windows
  (INV-20).
- **Repeat safety:** the log is only added to. Nothing is rewritten.
- **Failure:** when it cannot write, the oldest pictures are deleted first. If it still cannot,
  watching and hearing turn off and the light says so (E23).
- **Across restarts:** watching `on` is saved, so it starts again at the next sign-in. Paused is
  saved too: it stays paused until the owner presses the key.
- **Seen by the owner:** the red dot on the light; `status`.

## Job 3 — The ears worker

- **What it is:** a helper program of the host (D-48), at a lower priority than the host. The
  host starts it when the host starts, and tells it what to hear.
- **Trigger:**
  - for learning: watching is `on` and the `ears` setting is on (R-32);
  - for a run: a run is open (R-37).
- **Cadence:**
  - continuous while triggered; silence, music and noise cost almost nothing, because only
    stretches of speech reach the engine;
  - one line per stretch of speech, written within 5 seconds of its end (R-35);
  - `mic-on` and `mic-off` as apps start and stop using the microphone.
- **What it never does:** keep sound (INV-19); hear a listed app, or the microphone while a
  listed app has it (INV-21); hear the microphone in a run, or outside a call unless `earsMic` is
  `always` (R-32, R-37); write anything while Stopped (INV-2).
- **Keeping up:** speech waits in memory while the engine works. Beyond 5 minutes of waiting
  speech, the oldest is dropped and a `missed` line says how much (R-34, E48).
- **Failure:** the host starts it again at once and writes a `missed` line for the gap. After
  three failures in an hour the ears stay off, with the reason on the light, until the owner turns
  them on again or the next sign-in (E47). A missing or changed speech model stops it from
  starting at all (E46).
- **Devices:** it follows the microphone and the speakers Windows is using, and moves to a new
  one within a few seconds (E50).
- **Across restarts:** it follows the saved state of the host: watching, paused, the `ears`
  setting, the lists and the word list.
- **Concurrency:** one ears worker. It serves both the transcript and the run's hearing; the host
  decides where each line goes (03 §5b).
- **Shutdown:** on Stopped or when the host stops, it drops any waiting sound at once.
- **Seen by the owner:** *hearing* and the app on the light; the words window (U9); `status`.

## Job 4 — The trimmer

- **Trigger and cadence:** when the host starts, once a day, and whenever the recordings pass the
  disk limit.
- **What it does:**
  - deletes the activity log and pictures older than `keepRecordingsDays`;
  - deletes transcripts older than `keepTranscriptsDays`;
  - over `recordingsDiskLimitGb`, deletes the oldest pictures first, then the oldest of the rest;
  - clears looks, peeks, the run's hearing and study hand-outs left by a run or a study session
    that has ended.
- **Repeat safety:** running it twice changes nothing more.
- **Failure:** a file that cannot be deleted is tried again at the next cycle, and logged.

## Job 5 — The away clock

- **Trigger:** an away session is on.
- **What it does:**
  - works out which earned job is due, from the schedules as they stood when the owner said yes;
  - gives one due job at a time to `away wait`;
  - runs a job once when it was missed several times (R-27);
  - keeps the PC and its screens awake for the session;
  - ends the session at the time given, at the look limit, when Windows locks, when the owner
    comes back and says so, and when nobody has asked for a due job for 15 minutes (`no-claude`).
- **Across restarts:** the session is saved. If the host restarts before the end time, the
  session carries on (E43).
- **Concurrency:** one run at a time. A second due job waits (E38).
- **Seen by the owner:** the light shows **Autonomous** and the job, or *waiting for the next job*.

## Job 6 — The run watchdog

- **Trigger:** a run is open.
- **What it does:** when a run has had no command and no answer for 15 minutes, it closes the run
  as `interrupted`, takes down its question or notice, deletes the run's hearing, and turns
  watching and hearing back on if Learn was on (E20).
- **Why:** a run left open by a closed Claude Code session would keep the watcher suspended and
  the light on Action for good.

## Job 7 — The sign-in task (Windows, outside the host)

- **Trigger:** the owner signs in. It also checks on a short cycle.
- **What it does:** starts the host with admin rights and normal priority. Starts it again when it
  has stopped, within about a minute. Allows one copy only. The host, not this task, starts the
  ears worker.
- **On demand:** `body host start` runs the same task at once, so Claude does not wait for the
  cycle.
- **Uninstall** removes it.
- **Twin:** the sign-in task of another project of the owner, with three changes: admin rights,
  normal priority, and a program installed outside the repo (see the decisions log).

## Job 8 — The waiting command (Claude Code side)

- **What it is:** `body away wait`, run by Claude as a background command. A long `confirm`, or
  `hear --wait-quiet`, can be run the same way.
- **Why:** Claude Code is woken when a background command ends. So the host, which is the clock,
  wakes Claude exactly when a job is due, and Claude spends nothing while it waits.
- **Safety net:** a slow tick of the loop feature of Claude Code, every 30 minutes, that runs
  `body status` and picks up a due job if the wake was missed.
- **Limits:** this works only while Claude Code is open. After a pause for the usage limit, Claude
  Code carries on, and the wait is started again. Build checks C-5 and C-6 prove both.
- **No headless runs.** Nothing starts Claude Code from the task scheduler (D-34).

## Later — not in v1

- Telling apart several people on the other side of a call. They are all `them`.
- Speaking. It does not talk, and never answers, joins or starts a call (D-58).
- Sound commands: telling it what to do out loud.
- The listener and the kill switch in a program of their own (the seam, D-27), unless C-4 shows
  it is needed.
