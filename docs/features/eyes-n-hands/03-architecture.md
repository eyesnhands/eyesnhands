# eyesNhands — Architecture

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears worker (§1, §2, §5b) and the one installer (§11), D-44 to D-58.

This document works at role level. It never names files or code symbols; the developer derives
those at pickup. The twins and the evidence behind each choice are in
[04-decisions-log.md](04-decisions-log.md), the only place with code citations. The architecture
was locked at Gate 2 on 2026-11-21 (D-27 to D-38).

In one line: **one small program runs in the background, with one helper for the ears, and Claude
Code talks to it through one command.**

## 1. The parts

```mermaid
flowchart TB
    subgraph CC["Claude Code session, on the subscription of the owner"]
        SK["The eyesNhands skill: the loop and the rules of each mode"]
        HK["Hooks: one before every tool call, one at session start"]
    end
    CMD["The body command (no admin rights)"]
    subgraph HOST["The body host (always on, admin rights, in the Windows session of the owner)"]
        LI["Listener: real keys and mouse"]
        KS["Kill switch and Stopped"]
        QU["Status light and on-screen questions"]
        HA["Hands"]
        EY["Eyes and the text reader"]
        WA["Watcher"]
        TR["Trust record, runs and the away clock"]
    end
    subgraph EARS["The ears worker (a helper of the host, lower priority)"]
        SI["Sound in: the microphone and the PC's sound, per app"]
        SD["Speech detection"]
        EN["Speech engine: Whisper, on this PC"]
    end
    SM[("Speech model, in the install folder")]
    ST[("Private store: recordings and transcripts, trust, runs, state, word list")]
    WF[("Working folder: looks, peeks, run hearing, study hand-outs")]
    NB[("Notebook")]
    SK --> CMD
    HK --> CMD
    CMD -- "private channel" --> HOST
    HOST -- "private channel" --> EARS
    EARS --> SM
    HOST --> ST
    HOST --> WF
    SK --> WF
    SK --> NB
```

## 2. Roles

- **The skill** (new; the same role as the personal skills the owner already has). It is started
  by a sentence or by its name. It holds the loop, the rules of each mode, the order in which to
  read the notebook, and the standing rules R-28 and R-31.
  - The rules of each mode are separate pages, read only when that mode is used, so that the
    skill costs little.
  - It carries two hooks. One runs before every tool call and asks the host whether it is
    Stopped (§6). One runs at session start and tells Claude the state of the host: the mode, an
    open run, an away session still going.
- **The body command** (new; the same role as the small console tools of the owner). It reads its
  arguments directly, prints usage on misuse, and prints one line of JSON. It has no rules of its
  own and no admin rights. The whole contract is in
  [03b-command-contract.md](03b-command-contract.md).
- **The body host** (new; no twin). One program, one copy only. Inside it:
  - **the listener** hears every real key and mouse event, and tells real input from sent input;
  - **the kill switch** counts Esc presses, owns Stopped, and drops sent input while Stopped;
  - **the status light, the questions and the words window** are the only things the owner sees;
  - **the hands** send mouse and keyboard events;
  - **the eyes** take pictures, shrink them, draw the pointer in, and remember what each look
    covers. The **text reader** finds words in those pictures on this PC (D-29);
  - **the watcher** records in Learn mode;
  - **the trust record, the runs and the away clock**;
  - **the ears' rules:** what is heard and when, and where each line goes (§5b).
- **The ears worker** (new; no twin; D-48). One helper program, started and watched by the host,
  in the Windows session of the owner, at a lower priority than the host.
  - It takes sound from the microphone and from what the PC plays, app by app where Windows
    allows it.
  - It finds the stretches of speech, turns each into words with the speech engine, and hands
    the lines to the host.
  - It holds sound in memory only, and writes nothing to disk itself (INV-19).
  - It has no rules of its own. The host tells it what to hear, and decides where each line goes.
  - **Why a helper and not part of the host:** the speech engine is heavy work that loads a large
    model and may use the graphics chip. A stall or a crash there must never reach the kill
    switch. As a helper it runs at a lower priority and is restarted on its own.
- **The speech engine** sits behind one interface (D-49). Whisper is the first engine. Another,
  such as a cloud service or Claude itself if it ever takes sound, could replace it without
  changing the host, the command or the skill.
- **The seam** (D-27). The listener, the kill switch and the questions do not depend on the eyes,
  the watcher or anything slow. They can be moved into a small program of their own without
  changing the contract. That is done only if build check C-4 shows a missed key press.
- **The private channel** (D-28). Only the owner, on this PC, can open it. It is not a local web
  address, because a web page could reach one.
- **The private store.** Only an admin can read it, so Claude Code cannot open the recordings or
  the transcripts directly (INV-16).
- **The working folder.** Claude can read it. The host puts looks, peeks, the run's hearing and
  study hand-outs there and clears them when the run or the study session ends.
- **The speech model** is in the install folder, which only an admin can change. The installer
  puts it there (D-50).
- **The notebook.** Plain text files with their own saved history
  ([02-data-model.md](02-data-model.md) §4).

## 3. One action, end to end

```mermaid
sequenceDiagram
    participant C as Claude Code
    participant B as Body command
    participant H as Body host
    C->>B: body look
    B->>H: look (window)
    H->>H: take the picture, shrink it, draw the pointer, remember what it covers
    H-->>B: L42, the file, the token cost
    B-->>C: one line of JSON
    C->>C: view the picture and choose a point
    C->>B: body click L42:1012,64
    B->>H: click
    H->>H: check: a run is open, armed, not paused, the look is not stale
    H->>H: turn the point into a screen position
    H->>H: glide, pause, press, let go
    H->>H: wait for the screen to settle, take the peek
    H-->>B: ok, the peek
    B-->>C: one line of JSON
```

- **Commands of a run are handled one at a time,** in the order they arrive.
- **The kill switch and giving way cut in at any moment,** between any two events the hands send.

## 4. Turning a point into a screen position

- A look remembers which part of which screen it covers, and how much it was shrunk.
- The host works in the real pixels of each screen throughout. The two screens have different
  scaling (150% and 100%), and each is handled by its own.
- Before it acts, the host checks that the window the look showed is still where it was. If not,
  the answer is `stale-look`.
- No command takes a real screen position, so Claude never does this sum.

## 5. The hands

- **Movement** (D-9). The pointer glides on a slight curve, slows near the target, pauses, then
  presses and lets go. Typing goes key by key.
- **It never jumps** (D-59, R-41). The hands send the movement as many small steps, as a real mouse
  reports it, so the windows under the pointer see a hand passing and their hover effects fire.
  This holds for every verb that moves the pointer, the start of a drag and a scroll included, and
  at every speed. These are sent events, so they never count as the owner taking over (§6).
- **Speeds.** Starting values, which the developer tunes on this PC:

  | Speed | A move across the screen | Pause before pressing | Typing |
  |---|---|---|---|
  | `watch` | About a second | Half a second | About 8 keys a second |
  | `normal` | About a third of a second | 150 ms | About 20 keys a second |
  | `fast` | About 150 ms | 60 ms | About 60 keys a second |

- **Letting go** (INV-9). Whenever the hands stop, for any reason, every key and button they hold
  is released. The host does the same when it starts.
- **Checking the listener** (D-31). The listener must hear every event the hands send. If one is
  not heard, the listener has stalled, and the hands stop (E8).
- **A ring around the pointer** shows while the hands move it (U2), so that the owner can follow.

## 5b. The ears

```mermaid
sequenceDiagram
    participant S as Sound in
    participant E as Ears worker
    participant H as Body host
    participant R as Transcript
    S->>E: sound, and the app it came from
    E->>E: find a stretch of speech, and wait for a pause
    E->>E: the engine turns it into words, with the word list as a hint
    E->>E: drop the sound
    E-->>H: a line: at, until, who, app, words, unclear
    H->>H: check: hearing allowed now? app not listed? not an echo of a them line?
    H->>R: add the line (or, in a run, to the run's hearing)
```

- **Two streams.** The microphone is `me`. What the PC plays is `them`, taken app by app where
  Windows allows it, so that each line names its app (R-33).
- **When the microphone is heard** (R-32). By default, only while an app is using it. The host
  knows which app has the microphone, and logs `mic-on` and `mic-off`.
- **Where a line goes.** The host decides, by the mode:
  - watching `on`: the transcript in the recordings;
  - a run: the run's hearing in the working folder, the PC's sound only (R-37);
  - paused, suspended between runs, a listed app, or Stopped: nowhere.
- **Echo.** With speakers and no headset, the microphone also picks up the other side. A `me`
  line that repeats a `them` line from the same moment is dropped (R-33). The developer may use
  the echo removal that Windows offers; the rule is what is tested.
- **Keeping up** (R-34, R-35). Sound waits in memory while the engine works. When more than 5
  minutes of speech is waiting, the oldest is dropped and a `missed` line says how much.
- **The word list** (R-38) is given to the engine as a hint, so that names come out right. It is
  a hint for spelling only.
- **Language.** `earsLanguage` `auto` lets the engine tell the language stretch by stretch.
- **Graphics chip or processor.** The engine uses the graphics chip when it can, and the
  processor otherwise. Setup timed it on this PC, so the model it loads keeps up (D-50).
- **The speech model** is loaded only after its fingerprint matches the one the installer carries
  (D-50).
- **Stopped** stops the ears at once and drops every bit of waiting sound (INV-2).
- **The words window** (U9) reads the transcript through the host, which serves it only to the
  window's real-input controls.

## 6. The listener, the kill switch and the freeze

```mermaid
sequenceDiagram
    actor O as Owner
    participant L as Listener
    participant K as Kill switch
    participant H as Hands
    participant Q as Status light
    participant C as Claude Code
    O->>L: Esc, Esc, Esc on the real keyboard
    L->>K: three real Esc presses within 1.5 seconds
    K->>H: stop now
    H->>H: stop mid-move, let go of everything
    K->>Q: show Stopped
    K->>K: save Stopped, drop all sent input from now on
    C->>C: next tool call: the hook asks the host
    K-->>C: Stopped, so the call is refused
```

- **The listener answers Windows at once.** It notes the event and hands it on. It never writes
  a file, takes a picture or reads text itself. Windows removes a listener that is slow, without
  telling it (B-2).
- **Real or sent.** Windows marks input that a program sent. The listener uses that mark. Only
  real input feeds the kill switch, giving way, the answers to questions, the pause key and the
  watcher (INV-1, INV-5).
- **The one-minute check.** Once a minute, and at the start of every run, the host checks that
  the listener still hears. If not, E8 applies.
- **The freeze** (D-30). The hook before every tool call asks the host for its state. While
  Stopped it refuses the call and tells Claude why.
  - If the host does not answer, the hook goes by the last saved state. Stopped stays Stopped.
  - It applies to the session that has the skill loaded. Other Claude Code sessions carry on.
- **Stopped is saved** before anything else is done about it, so that a restart cannot lose it
  (INV-2).

## 7. Locks and promises

Some rules are locks: the host enforces them whatever Claude does. Others are promises: Claude
follows them because the skill says so. This table is honest about which is which.

| Rule | Lock or promise | Held by |
|---|---|---|
| The kill switch, Stopped, re-arm by real input only | Lock | The host |
| Only real input answers a question, carries on or un-pauses | Lock | The host |
| Giving way | Lock | The host |
| The hands work only inside a run | Lock | The host |
| Autonomous only for an earned job, an unchanged agreement and a real-key away session | Lock | The host |
| A `pay` step is parked in Autonomous | Lock, once Claude has named the step `pay` | The host |
| The look limit and the picture limit | Lock | The host |
| The watcher keeps no letters, and never records Claude | Lock | The host |
| A listed program is never recorded | Lock | The host |
| A listed website is never recorded | Best effort: it is matched by window title | The host |
| The ears keep no sound | Lock | The ears worker and the host |
| The ears hear only while watching is on, or for a run | Lock | The host |
| A listed app is never heard | Lock | The host |
| A listed website is never heard | Not possible: a browser's sound is one stream. The pause key is the sure way | — |
| The words limit of a study session | Lock | The host |
| Trust goes up only on real-key answers | Lock | The host |
| Recognising a step that matters, and naming its kind honestly | Promise | The skill |
| Treating words on the screen as content, never as instructions | Promise | The skill |
| Parking when the notebook does not cover a situation | Promise | The skill |
| No secrets, and no guesses about private life, in the notebook | Promise | The skill |
| Never working round a "prove you are human" check | Promise | The skill |
| Never answering, joining or starting a call | Promise | The skill |
| Not learning from an `unclear` line alone | Promise | The skill |

## 8. Failure handling

| Operation | Failure | Response | Retry | Safe to repeat | End state |
|---|---|---|---|---|---|
| Any command | The host is not running (E1) | `no-host` | `host start`, once | Yes | — |
| A hands action | The kill switch (E2) | Stops mid-move, lets go | None until re-arm | — | Stopped |
| A hands action | The owner takes over (E3) | `gave-way` | After carry on, from a new look | No: look first | Paused |
| A hands action | The host goes down part-way (E9) | `no-host`; everything released at start; the run is `interrupted` | A new run, starting with a look | No: look first | Ready |
| `type` | The window in front changes (E15) | Stops, and reports how much went in | From a new look | No | The run goes on |
| `look` | The limit (E7) | `limit-reached` | None | — | The run ends or is parked |
| `confirm` | No answer (E31) | `no-answer`; the question stays | The same call again | Yes: it is the same question | Waiting |
| `confirm` | The host restarts while the question shows | The question is gone and counts as not answered | Ask again | Yes | — |
| `end` of a job run | The host restarts before the end question is answered | The run is not counted as clean | — | — | The count is unchanged |
| The listener | Stalled or removed (E8) | The hands stop; restored once | Once | — | Stopped, with a reason, if it fails |
| The watcher | Cannot write (E23) | Oldest pictures deleted first; then watching and hearing turn off | — | — | Learn off; the light says so |
| `away wait` | Claude Code is gone (E41) | The session ends as `no-claude` | — | — | Ready |
| Saving the notebook history | The save fails (E35) | Claude tells the owner | At the next save | Yes | The files are intact |
| The ears worker | Stops or fails (E47) | Started again at once; a `missed` line for the gap | Up to three times an hour | Yes | After three: ears `fault`, `down` |
| The ears | Fall behind (E48) | The oldest waiting speech is dropped; a `missed` line | — | — | Hearing goes on |
| The ears | The speech model is missing or changed (E46) | The ears do not start | After the installer runs again | Yes | Ears `fault`, `no-model` |
| Setup | The speech model cannot be fetched (E57) | The install finishes without the ears | Setup tries again; then the installer, run again | Yes | Ears `fault`, `no-model` |

**The rule for steps that matter:** after any interruption, Claude never repeats a step that
matters blind. It looks first to see whether the step already happened. In Interaction mode it
asks again. A `pay` step always gets a new question (INV-10).

## 9. Security and privacy

- **The host has admin rights and takes orders from any program running as the owner.** The
  private channel keeps out other users and web pages, not other programs of the owner. This
  comes with D-7 and D-3 and is accepted for the experiment.
- **No network** (INV-12). The running host, ears worker and command never open a connection.
  Only the installer does, once, to fetch the speech model.
- **The install folder can be changed only by an admin,** so that an ordinary program cannot swap
  the host, the ears worker or the speech model for something else (B-3).
- **The speech model is checked.** It comes from a fixed address, and its fingerprint is checked
  against the one the installer carries, at setup and before every load (D-50). A model that does
  not match is not loaded.
- **The ears keep no sound** (INV-19). Sound is in memory only, and only until it is words.
- **Recordings,** transcripts included, are in the private store. Claude gets them only through
  `study`, shrunk and counted (INV-16).
- **What reaches Anthropic:** every look and peek Claude views, the study hand-outs it reads
  (transcript lines included), the `hear` files of a run, and the notebook pages it reads.
  Nothing else, and nothing by the body itself.
- **Looks show whatever is on the screen,** secrets included. They are deleted when the run ends.
- **The notebook has no remote copy.** Its saved history is local, and the skill never adds a
  place to upload it to (INV-14).
- **Other people.** Their messages can appear in pictures, and what they say on calls is in the
  transcripts. The notebook holds who they are in the owner's work and how the owner deals with
  them, and no character sketch of them (D-43, D-53).

## 10. Logging

One log file for the host, with the time on every line, trimmed at a size limit.

- **Logged:** mode changes; runs beginning and ending; each command by verb and status; each stop
  by kind and answer; the health of the listener; the health of the ears (lines written, seconds
  heard, `missed` gaps, restarts); restarts; errors.
- **Never logged:** the text given to `type`, only its length; the words of a task or of a step;
  window titles; anything from a never-record window; any words heard; the contents of pictures or
  of the notebook.

## 11. Install, update and owner actions

- **One installer** (D-56). Besides Claude Code, it is the only thing a user installs. It holds the
  body command, the body host, the ears worker with the speech engine (for the graphics chip and
  for the processor), the speech detector, the skill and its hooks, and the third-party notices.
  It fetches the speech model at setup (D-50).
- **Install** needs one admin prompt (01 §2). It sets the host to start at sign-in with admin
  rights, at normal priority, with a restart when it stops and one copy only. It fetches the
  speech model, checks it, and times it on a built-in sample to pick the model this PC can keep
  up with (U10).
- **Nothing is fixed to this PC.** The screens, their scaling, the folders, the user name, the
  keyboard layout and the language are read at setup and at every start. This PC's values appear
  only in the build checks of the decisions log.
- **Update** is the same installer run again. The host lets go of everything, stops, is replaced
  and starts. Stopped, the trust record, the recordings, the settings and the speech model (while
  its fingerprint still matches) are kept.
- **Versions.** `status` gives the version of the host. The skill checks it against its own and
  tells the owner when they differ.
- **Uninstall** is a switch on the installer (E36). It removes the speech model too.
- **Third-party notices** ship with the program: each bundled part, the speech model included,
  with its copyright and licence (B-6).
- **Owner actions before the build:** none. **At install:** approve the admin prompt. **Later:**
  say what PCN means, when picking jobs from the first behaviour report.
- **Before release** (not v1): see the overview.

## 12. Code layout rules for the developer

- **A new repo, `claude-body`,** on .NET 10 with a Windows-only target (D-35).
- **The rules are plain logic with unit tests,** and make no Windows calls:
  - the mode changes, and what each mode allows;
  - the Esc counter, and the choice between real and sent input;
  - the give-way decision;
  - what the watcher keeps and what it drops;
  - turning a point into a screen position, and when a look is stale;
  - counting looks and pictures;
  - counting clean runs, the fingerprint of an agreement, and stepping back;
  - the away clock;
  - when the ears hear, and where each line goes;
  - who said it, its app, and dropping echo copies;
  - keeping up: the 5-minute limit and `missed` lines;
  - merging the transcript with the activity log, and counting words;
  - the fingerprint check of the speech model, and the speed test's choice of model.
- **The Windows edges are thin:** taking a picture, sending input, hearing input, taking sound in,
  drawing the light, the questions and the words window, reading text from a picture. They sit
  behind the rules, so that the tests need no real screen and no real sound.
- **The speech engine is an edge too.** It sits behind its interface (D-49), with a stand-in for
  the tests that returns fixed lines, so that the rules are tested without a model. A small set of
  sample speech made for the tests, never the owner's own calls, checks the real engine (C-13).
- **Tests** use the same tools as the other .NET repo of the owner and run with one command
  (D-36). New logic gets its tests in the same change.
- **Each backlog item has a demo** a person can run on this PC and watch.
- **Habits** (D-36): length alone is no reason to split a file; the README is updated in the same
  change; the developer does not commit or push unless the owner asks.

## 13. Background workers

Seven things run by themselves: the listener, the watcher, the ears worker, the trimmer, the away
clock, the run watchdog and the sign-in task. On the Claude Code side there is the waiting
command. All are in [03c-background-jobs.md](03c-background-jobs.md).
