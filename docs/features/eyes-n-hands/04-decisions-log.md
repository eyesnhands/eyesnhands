# eyesNhands — Decisions Log

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears and the package: D-44 to D-58, B-6, C-13 to C-18.
**Amended:** 2026-12-01 — routines: D-137.

- **Part A:** pinned decisions, dated, with the twin or evidence behind each.
- **Part B:** evidence: facts about Claude Code, Windows, this PC and the owner's other repos.
- **Part C:** checks the developer makes during the build.

`file:line` citations are allowed **here only**. Citations into the owner's private repos and user
folder are left out of this public copy.

Build-time decisions go in `04b-build-decisions.md`, numbered from D-61.

# Part A — Decisions

## Owner decisions

- **D-1 — Pixels and input only** (2026-11-12). It knows the screen only from pictures and acts
  only with the real mouse and keyboard. *"The whole computer is just mouse and keyboard and
  images."* No reading of page structure, no accessibility data, no MCP tools for control.
  Extended by D-44 on 2026-11-21: sound joins pixels and input.
- **D-2 — Claude Code is the brain** (2026-11-12, confirmed 2026-11-21). A personal skill drives a
  local program. The program makes no AI calls and never touches the owner's Claude log-in.
  Since D-46 (2026-11-21) it runs one model on this PC, the speech model; it still calls no AI
  service.
- **D-3 — No allowlists, approval layers or rate limits** (2026-11-12). *"Open experiment; just have
  a kill switch."* The modes in D-10 to D-14 are the owner's own additions.
- **D-4 — The kill switch is Esc three times quickly,** on the real keyboard (analyst's choice,
  accepted at Gate 1, 2026-11-21).
- **D-5 — C# on .NET, in a new repo `claude-body`** (2026-11-12). The framework version is settled
  at Gate 2; see B-5.
- **D-6 — Both screens** (2026-11-12).
- **D-7 — It can act in admin windows,** so the body runs with admin rights (2026-11-12).
- **D-8 — It asks only when stuck:** a log-in, or an unclear goal (2026-11-12).
- **D-9 — The pointer moves the way a hand does** (2026-11-12): it glides on a slight curve, slows
  near the target, pauses, then presses and releases. Typing goes key by key. Three speeds: watch,
  normal, fast.
  - **Why:** the owner can follow it, controls that open on hover work, and there is time to stop
    it before a click lands.
  - **Not why:** it is not there to get past a website's bot checks (D-23).
  - Made explicit by D-59 (2026-11-24): the pointer never jumps.
- **D-10 — Four modes** (2026-11-21): Learn, Interaction, Action and Autonomous. The end goal is a
  stand-in for the owner that works while the owner is away.
- **D-11 — Learn mode saves the screen and the clicks, never typed letters** (2026-11-21).
- **D-12 — Interaction mode stops before every step that matters** (2026-11-21): sending, deleting,
  paying, publishing, installing, changing a setting.
- **D-13 — Autonomous mode does only earned jobs, and money always waits** (2026-11-21). A job is
  earned after three clean runs in Interaction mode.
- **D-14 — The first jobs come from the behaviour report** (2026-11-21). *"It should come up with a
  list of behavioural analysis of my life at PC and then I can select."*
- **D-15 — The notebook is in v1** (2026-11-12). The owner wants to see how it learns.
- **D-16 — First demo:** open Notepad, write a poem, save it to the Desktop (2026-11-12).
- **D-17 — Hearing comes later** (2026-11-12). *Superseded by D-44 on 2026-11-21: the ears are in
  v1.*

## Design decisions accepted at Gate 1 (2026-11-21)

- **D-18 — Only the owner's real keys and mouse can stop, pause, confirm or re-arm.** Input that
  Claude sends never counts. Windows marks sent input, so the two can be told apart (B-2).
- **D-19 — A status light is on whenever it records or acts.** There is no silent mode.
- **D-20 — A never-record list and a pause key for Learn mode.** The list starts with password
  managers and banking.
- **D-21 — Recordings stay on this PC and are deleted after a set number of days.** What Claude
  studies is sent to Anthropic, as with any file Claude Code reads.
- **D-22 — It gives way.** When the owner touches the mouse or keyboard while it acts, it pauses.
- **D-23 — It never works round a "prove you're human" check.** It stops and asks the owner. Each
  website's own rules still apply.
- **D-24 — No secrets in the notebook,** and the notebook is never uploaded. It has its own saved
  history, apart from the program's code.
- **D-25 — Any correction sends a job back** from Earned to Interaction.
- **D-26 — Claude studies recordings only when asked,** with a limit on pictures per session.

## The Gate 1 pattern-fit table (approved 2026-11-21, with the two twins found after it)

| New piece | Twin | Pattern reused | Where |
|---|---|---|---|
| The eyesNhands skill | An existing personal skill | Personal skill with a name and description header | — |
| Running the body command without a prompt | The dotnet allow rules | An allow rule of the form `Bash(<command> *)` | — |
| The notebook | Claude Code's memory files | One fact per file, an index read first, a header per file | — |
| The design docs | The design docs of another of the owner's projects | Numbered docs, dated decisions | — |
| Starting the body host at sign-in | The sign-in task of another of the owner's projects | A scheduled task at sign-in, a watchdog trigger, restart on failure, one copy only, an uninstall switch | — |
| The body host's log | That task's wrapper script | One log file, a time on each line, trimmed at 5 MB | — |
| The body command | The console tools of another of the owner's .NET projects | Arguments read directly, usage on misuse, exit code 1 | — |
| A Windows-only .NET target | A Windows tool in that project | A Windows-specific target framework | — |
| Tests | That project's test projects | xUnit and Moq, run with `dotnet test` | — |
| Seeing the screen, moving the mouse, the kill-switch listener, the watcher, the status light | None | No twin anywhere under the owner's repos | — |
| The away session | None in the owner's code | Claude Code's own loop features (B-1) | — |
| The ears: taking sound in, turning speech into words (added 2026-11-21) | None in the owner's repos | No twin (B-6) | — |
| The word list given to the speech model (added 2026-11-21) | An existing Claude Code skill's transcription step | A hint written by Claude and passed to Whisper as its first prompt | — |
| Fetching and checking the speech model at install (added 2026-11-21) | None | No twin | — |

## The architecture — locked at Gate 2 (2026-11-21)

The owner, 2026-11-21: *"Yes lock the design."* Earlier the same day the owner said the three-way
comparison was too technical (*"I don't even understand those options"*), so the analyst made the
technical choices and put them to the owner in plain words: one small program in the background;
Esc three times stops Claude completely; it may read the words in its own pictures; the current
.NET.

- **D-27 — One body host.** One always-on program, in the Windows session of the owner and with
  admin rights, holds the eyes, the hands, the kill switch, the watcher, the status light, the
  on-screen questions and the trust record. The body command is a thin messenger.
  - **Why:** it is the smallest design in which the fixed rules of the owner are locks and not
    promises. One listener serves the kill switch, giving way and the watcher, so typed letters
    are dropped at the source and the actions of Claude are never recorded. The host remembers
    held keys, the pointer and every look, and counts every look.
  - **The seam:** the listener, the kill switch and the questions are kept free of the picture
    work, so they can be moved into a small program of their own. That is done only if C-4 shows
    a missed key press.
  - **Its costs, accepted:** a crash takes the kill switch down with the hands until the restart;
    a held key can stay held for that moment; more code runs with admin rights.
- **D-28 — A private channel.** The command reaches the host over a channel that only the owner,
  on this PC, can open. It is not a local web address, because a web page could reach one. This
  breaks the local-web-address habit of B-4 on purpose.
- **D-29 — The body may read the words in its own pictures,** on this PC, with the text reader
  built into Windows and no AI (B-3). It is used to aim a click at a word, and to label clicks in
  the recordings. It is still pictures in, so it stays inside D-1. It never reads the structure
  of an app or a page.
- **D-30 — Esc three times stops Claude completely.** The hands stop. While Stopped, all sent
  input on this PC is dropped, whoever sent it. The Claude Code session that had control refuses
  every tool call until the owner re-arms. Other Claude Code sessions carry on. Stopped survives
  a restart. Watching and any away session stop too, and nothing restarts by itself.
- **D-31 — The hands check the listener.** The listener must hear every event the hands send. If
  it does not, it has stalled, and the hands stop.
- **D-32 — Trust rests on real-key answers.** Each job has a short agreement that the owner
  approves on screen with real keys. The host keeps the trust record from its own record of
  questions and answers. A changed agreement sends the job back.
- **D-33 — The hands work only inside a run,** and there is one run at a time. This is what lets
  the host hold Autonomous mode to earned jobs.
- **D-34 — An away session is kept going by a waiting command.** Its exit wakes Claude when a job
  is due. A slow tick of the loop feature is the safety net. Nothing starts Claude Code from the
  task scheduler, because that would depend on the billing policy (B-1).
- **D-35 — .NET 10** (B-5).
- **D-36 — Habits for the `claude-body` repo.** They follow the other .NET repo of the owner:
  length alone is no reason to split a file; new logic gets unit tests in
  the same change; the README is updated in the same change; logs carry no secrets. The developer
  does not commit or push unless the owner asks.
- **D-37 — Paying is confirmed in every mode,** Action mode included. In Autonomous it is always
  parked. This extends D-13.
- **D-38 — The keys.** Esc three times: stop. Ctrl+Alt+Y: yes, carry on. Ctrl+Alt+N: no, end,
  I am back. Ctrl+Alt+P: pause watching. Ctrl+Alt+R: re-arm. Combinations are used so that
  nothing is answered by accident while typing. The owner can change them.

## How the owner is recorded (the owner asked, 2026-11-21)

The owner: *"I also want to know how do you plan to record the personality of the user, or AI
decides how to record it."*

- **D-39 — The shape is fixed, and Claude fills it in.**
  - The watcher writes down what happened in a fixed form, with no AI.
  - Claude writes the notebook. The kinds of page and the header on every fact are fixed by this
    design. Which facts to write, and their wording, are the judgement of Claude.
  - Claude may add a fact of the kind `other` when something fits nowhere. The next behaviour
    report lists it.
  - **Why not let Claude choose the layout:** it would come out differently each time. The owner
    could not compare one month with the next, and the skill would not know which pages to read
    before a job.
- **D-40 — Every fact says where it came from and how sure it is:** `seen`, `told`, `corrected`
  or `tried`; `low`, `medium` or `high`; with a count and dates.
- **D-41 — The owner has the last word.** What the owner says or corrects beats what it saw.
- **D-42 — It asks what it cannot see.** Every study session ends with questions for the owner,
  mostly about reasons. The answers are saved as `told`.
- **D-43 — It records how the owner works, not a character sketch.** No guesses about mood,
  health, beliefs or private life, and no profiles of other people. *Clarified by D-53 on
  2026-11-21: who a person is in the owner's work is recorded; a character sketch is not.*

## The ears and the package (the owner, 2026-11-21, after Gate 2)

The owner, the same day the architecture was locked: *"Eyes and hands without ears is kind of
pointless. All the calls that happen, you need to listen to those calls… we really need that is a
transcript of everything, not like the actual sound file, but it should be eyes, ears and hands."*
Then, on the release: *"Eventually my idea is to release this as an open Claude tool… so that I can
monetize it."* The owner turned down consent and legal caveats for the experiment: it is the
owner's own PC.

- **D-44 — The ears are in v1** (owner, 2026-11-21). The body hears the microphone and the sound
  the PC plays, and keeps a transcript. Supersedes D-17 and the overview's "hearing comes later".
  Extends D-1: sound joins pixels and input.
- **D-45 — Words, never sound** (owner, 2026-11-21). *"A transcript of everything, not like the
  actual sound file."* Sound is held in memory only until it is words (INV-19).
- **D-46 — Whisper, on this PC, in the package** (owner, 2026-11-21). *"With Whisper, I agree,
  let's make this part of the package."*
  - **Why:** free, no account, works offline, and the most accurate speech model that runs on an
    ordinary PC. Claude takes no sound (B-6). Its licence allows bundling in a paid product (B-6).
  - **The route:** whisper.cpp through its .NET binding Whisper.net, on the graphics chip through
    Vulkan or on the processor. The developer confirms it at C-13; a different route that keeps
    D-45 to D-50 is a build decision.
- **D-47 — What the ears hear** (analyst, 2026-11-21, put to the owner at Gate 3).
  - The microphone as `me`, by default only while an app is using it: a call, a meeting, a voice
    message. `earsMic: always` hears it whenever the ears hear.
  - The sound the PC plays as `them`, with the app it came from.
  - Nothing from an app on the never-record or never-hear list. The never-hear list starts with
    music players.
  - **Why the microphone only during calls:** the calls are what the owner asked for (*"all the
    calls that happen"*). The room all day adds noise and words to read. It is one setting away.
- **D-48 — The ears worker** (analyst, 2026-11-21; told to the owner the same day). A helper
  program of the body host does the hearing, at a lower priority. It extends D-27: the host still
  holds every rule, and the helper only turns sound into words.
  - **Why:** the speech engine is heavy native work with a large model, and may use the graphics
    chip. A stall or a crash there must never reach the kill switch.
  - **Its cost, accepted:** a second program to start, watch and restart.
- **D-49 — One engine interface** (analyst, 2026-11-21, after the owner asked why Claude cannot
  do the transcribing). Whisper is the first engine. A cloud service, or Claude itself if it ever
  takes sound, can replace it without changing the host, the command or the skill.
- **D-50 — The speech model is fetched at setup** (analyst, 2026-11-21).
  - The installer fetches it from a fixed address and checks it against a fingerprint it carries.
  - It times the model on a built-in sample. It keeps the large model (574 MB) when that runs at
    least twice as fast as speech, so that two people talking at once still keep up; otherwise
    the smaller one (190 MB).
  - The running body never opens a network connection (INV-12 holds for it).
  - **Why not inside the installer:** an installer of about 600 MB, with no way to pick the model
    for the PC. An offline installer can come later.
- **D-51 — The ears follow watching** (analyst, 2026-11-21). They hear when watching is `on`,
  pause with the pause key, stop on Stopped, and are suspended in an away session between runs.
  In a run they hear only the PC's sound, for that run, through `hear` (R-37).
- **D-52 — The word list** (analyst, 2026-11-21; twin: an existing Claude Code skill's transcription step). Claude keeps a `words`
  page of names and terms and hands it to the ears, which pass it to Whisper as a hint. Names then
  come out spelled right.
- **D-53 — Learning from what it hears** (analyst, 2026-11-21).
  - Facts can come from a transcript: the source `heard`.
  - The notebook gains `people` (who the owner works with, and how the owner deals with them)
    and `talking` (how the owner talks on calls).
  - D-43 is clarified: who a person is in the owner's work is recorded; character sketches,
    guesses about private life and long quotes are not.
- **D-54 — Keeping words, and the words limit** (analyst, 2026-11-21). Transcripts are kept 90
  days, longer than pictures, because they are small and worth reading again. A study session
  reads at most 40,000 words (about five hours of calls), as it views at most 40 pictures.
- **D-55 — The owner sees the words** (analyst, 2026-11-21). A small window shows the words as
  they are heard and the days still kept, and saves a day to a file (U9). It takes real input
  only, so it is no back door for Claude.
- **D-56 — Built to be released** (owner, 2026-11-21). *"People should not be downloading all
  these extra tools. All they need is Claude Code and my exe."*
  - One installer holds everything, and fetches the speech model at setup (D-50).
  - Nothing is fixed to this PC.
  - Every user brings their own Claude Code. The body never calls Claude (D-2), so a copy costs the
    seller nothing per user to run.
  - The third-party notices ship with it.
  - Selling it (payments, licence keys, a store listing, automatic updates) is not in v1.
- **D-57 — A Claude Code plugin is considered for release** (analyst, 2026-11-21). The skill and
  its hooks could also ship as a plugin, which is where Claude Code users look for add-ons. The
  installer stays the one thing that sets up the body. Not in v1.
- **D-58 — It never speaks or takes part in a call** (analyst, 2026-11-21; scope). It does not
  talk, and never answers, joins or starts a call. Learning from calls is in v1; taking part in
  them is not.

## Gate 3 — design and contract approved (2026-11-21)

The owner approved the design and the pinned contract surface, the ears and the package included:
the verbs, status words and `refused` reasons of 03b, the names of 02 §11, the settings and their
defaults, the keys, and the pinned wording of 05 §14. From now on, changing any of them needs a
dated entry here.

## Changes after Gate 4 (backlog approved 2026-11-21)

- **D-59 — The pointer never jumps** (owner, 2026-11-24). *"The mouse should hover to the clicking
  point, not just jump."* D-9 already had the pointer glide; this makes it explicit and testable.
  - Every verb that moves the pointer (`move`, `click`, `drag`, `scroll`) takes it from where it is
    to the target through the points in between, in many small steps as a real mouse does. It
    never jumps.
  - Whatever it passes over, and the target itself, react as they would to a hand: highlights,
    tooltips and menus that open on hover.
  - It rests on the target before it presses or turns the wheel. `drag` travels to its first point
    before pressing.
  - `move` on its own is a hover: it stops on the target, presses nothing, and leaves the pointer
    there for the next look.
  - **Contract:** no verb, name or setting changes. R-41 pins the rule; the descriptions of `move`,
    `drag` and `scroll` in 03b §6 now say so; BL-1.2 gains one acceptance line and one scenario.
  - **Not the reason:** as with D-9, it is not for getting round bot checks (D-23).
- **D-67 — A black picture is said to be black** (developer, 2026-11-26, BL-1.1; *proposed, for the
  owner's approval at the Epic 1 checkpoint*). Build check C-12 asks that a black picture is never
  handed to Claude as if it were good. The `look` answer gains one field: `blank` true, with a
  `message`, when the picture came out black after a retry and the window fallback. No name changes;
  the status stays `ok`. Details in [04b-build-decisions.md](04b-build-decisions.md).
- **D-134 — A drag can follow a path** (owner, 2026-11-26, BL-1.2; *asked for and approved by the
  owner after the first drawings*). `drag` takes two or more points, up to 500. With two it is as
  before. With three or more it holds the button down the whole way and follows the points in order,
  straight from one to the next, in small even steps, so a curve is one smooth stroke instead of many
  short ones. Each point is checked before anything moves, as for every hands verb.
  - **Contract:** `drag` gains optional extra points; nothing else changes. 03b §6 says so.
- **D-137 — Routines: tasks saved in chat and run by name** (owner, 2026-12-01; *asked for by the
  owner after the month-end timesheet and invoice were done together: "save the routine … next time I
  can say, call this routine and do it for December … I need to be able to see the routines as
  well"*). A routine is a job the owner teaches in chat instead of one picked from the behaviour
  report.
  - **Saving.** *"Save this as a routine called month-end"*: Claude writes the job's guide (02 §6)
    with a header the body reads — `title`, `description`, and the **blanks**, what changes from one
    run to the next (the month) — and keeps the scripts that made it quick beside it.
  - **Running.** *"Run month-end for December"*: an Action run **of the job**, with its blanks filled
    in. Until now a job ran only in Interaction or Autonomous mode; an Action run of a job is now the
    owner asking for it, so it is allowed at any trust and never changes trust. Its record keeps the
    blanks, so the history says which month each run did.
  - **Seeing.** The light's menu entry *Jobs and trust* becomes *Routines*, and opens a window (U11)
    with each routine's steps, blanks, trust and runs. It is read-only: the brain is Claude Code, so
    the window starts nothing.
  - **One meaning for "routine".** The notebook page `owner/routines` (the shape of a day and of a
    week) becomes `owner/rhythm`, and the fact kind `routine` becomes `rhythm`. Setup moves the page
    and its facts; nothing is deleted.
  - **Contract:** `begin` takes `--job` in `action` mode and a new option `--fill "<blank>=<value>; …"`;
    its answer, `status`'s `run` and the run record gain `filled`. `job list` gains `title`,
    `description`, `blanks`, `runs` and, when a guide's header is wrong, `problem`; `lastRun` is the
    last run in any mode. `job runs` shows the blanks of each run. Names: fact kind `rhythm` for
    `routine`, page `owner/rhythm` for `owner/routines`, guide header lines `title`, `description`,
    `blanks`, job page `tools`. Pinned wording: U8 *Routines*, U11 *Routines*. No status word or
    `refused` reason changes. Details in [04b-build-decisions.md](04b-build-decisions.md) (D-138 to
    D-142) and BL-7.1, BL-7.2 in the backlog.

## Considered alternatives (2026-11-21)

- **A — Light guard: not chosen.** It makes everything Claude Code runs an admin, and the
  borrowed recorder reads accessibility text and key presses, which breaks D-1 and D-11.
- **C — Guard and worker: not chosen for v1.** It is the most to build before the first click.
  B keeps the seam, and the split is made only if C-4 shows a missed key press.
- **Only the hands stop on Esc three times: not chosen.** Claude has a shell and could go on
  acting with a script (D-30).
- **Letting Claude choose the layout of the notebook: not chosen** (D-39).
- **Claude turning the sound into words: not possible.** Claude takes no sound (B-6).
- **A cloud transcription service: not chosen.** It costs per minute, needs an account for every
  user, and sends the sound off the PC. The engine interface keeps it possible later (D-49).
- **The ears inside the host: not chosen.** The engine is heavy native work beside the kill
  switch (D-48).
- **The ears as a second Claude skill: not possible.** A skill runs only while Claude runs. Hearing
  all day needs a program that is always on.
- **Saving the sound and turning it into words later: not chosen.** The owner wants words, not
  sound files (D-45), and in real time.
- **The speech model inside the installer: not chosen for v1** (D-50).

The comparison as it stood before the lock, kept for the record. B is the chosen one.

| | A — Light guard | B — One host | C — Guard and worker |
|---|---|---|---|
| **In one line** | No host has hands. Each action is a small program, and the IDE runs as admin. A small guard holds the kill switch. Watching is borrowed from screenpipe. | One always-on host with admin rights holds the eyes, hands, kill switch, watcher, status light, on-screen question and trust count. The body command is a thin messenger. | B split in two: a tiny guard for what must never fail, and a worker for the heavy work. |
| **Size** | Small, growing to medium as gaps are patched | Medium | Large |
| **First click** | Days | A little later | Latest |
| **Biggest plus** | The least to build | Every rule that can be mechanical lives in one place | Heavy work can never starve the kill switch |
| **Biggest minus** | Everything Claude Code runs becomes admin | The kill switch shares a process with picture work | Two programs and a private channel to build and test |

**Where each option stands on the eight forks**

| Fork | A | B | C |
|---|---|---|---|
| Process shape | Per-action program; IDE as admin; small guard | Thin command and one admin host | Thin command, guard and worker |
| How the command reaches the host | Local web address with request guards | A private pipe: this PC, this owner only | The same pipe, to the guard only |
| The watcher | screenpipe | Built, inside the host | Built, inside the worker |
| Text read from pictures on this PC | screenpipe's own | At study time | At study time and while acting |
| What keeps an away session going | A fixed-interval loop | A waiting body command wakes Claude; a slow loop tick as a safety net | The same, plus a hook that keeps the turn open |
| Where trust is counted | Notebook files kept by Claude | A count kept by the host from its own record of questions and answers | The same, tied to a stop list the owner approved |
| On-screen question and status light | The guard | The host | The guard |
| Claude Code hooks | One, to block the body while Stopped | One, to report the host's state at session start | Two |

# Part B — Evidence

## B-1 — Claude Code (checked against the docs, 2026-11-21)

- A personal skill can be started by a sentence or by its name, and can bundle files.
- Hooks fire in the IDE extension too. A hook that runs before a tool call can read a shell command
  and block it. A hook at session start can add text to the context.
- A picture has to be saved to a file and then viewed. A shell result cannot return a picture.
- A picture costs about (width ÷ 28) × (height ÷ 28) tokens. The computer-use guidance is about
  1280 × 720, and never above 1920 × 1080.
- The loop feature runs only while the session is open. A background shell command wakes Claude
  when it exits, and a local session puts no time limit on it.
- When the plan's usage limit is reached, an open session waits and carries on after the reset.
- An allow rule matches only the bare command name, so the body command must be on the PATH.
- **No sound.** Claude takes text, images and PDFs, and no sound (the features overview of the
  Claude Platform docs, checked 2026-11-21).
- **Billing:** on 2026-11-21 the Agent SDK, `claude -p` and third-party apps all draw on the normal
  subscription limits. Anthropic changed this three times in 2026 (a ban in April, a separate credit
  announced in May, a pause in June). **No design here may depend on it.**

## B-2 — Windows

- A Windows Service cannot see or drive the owner's desktop. The body host must run in the owner's
  own session.
- A program without admin rights cannot send input to an admin window.
- No program can click on the lock screen, the Ctrl+Alt+Del screen, or Windows' own admin prompt.
- Windows marks input that a program sent, so real and sent input can be told apart.
- Screen positions come out wrong unless the program is aware of each screen's scaling.

## B-3 — This PC (2026-11-21)

- Windows 11 Pro. Admin prompts are at the default setting.
- Two screens: 2560 × 1440 at 150% (the main one) and 1920 × 1080.
- The owner's Claude Code session does **not** run with admin rights.
- No command called `body` exists on the PATH. Git and Git Bash are installed.
- .NET SDKs 8.0.416 and 10.0.400 are installed.
- The screens turn off after 5 minutes. The PC never sleeps and never locks by itself.
- Windows' built-in text reader is installed for British and American English, among others.
- The owner's existing scheduled tasks run below normal priority, without admin rights, from
  scripts inside the repo folder. An admin task must not point at a folder that any program can
  write to.
- Processor: a laptop processor with 8 cores and 16 threads. Graphics: AMD, built into the
  processor, which can borrow from main memory. No NVIDIA card (2026-11-21).
- DisplayLink USB display adapters are installed, so at least one screen may be driven over USB
  (C-12).

## B-4 — The owner's other repos (2026-11-21)

- No repo takes desktop screenshots, sends input, listens for global keys, or uses named pipes.
- The only always-on Windows background program is a dashboard in another of the owner's projects
  (the twins above). It talks over a local web address with tested request guards.
- Habits that differ between repos, so they are settled for this repo at Gate 2:
  - file size: 300 lines in one repo, 400 or 800 in another, and "length alone is never a reason to
    split" in the .NET one;
  - commits: in one repo the developer does not commit or push.
- Habits that agree: new logic gets unit tests in the same change; READMEs are updated in the same
  change; logs never carry secrets.

## B-5 — .NET versions

- Microsoft's support for .NET 8 ended on 2026-11-10. .NET 10 is supported until 2028-11-10.
- The owner's own .NET repo already targets .NET 10.

## B-6 — The ears (2026-11-21)

- **Claude cannot hear** (B-1). Something on this PC must turn sound into words first.
- **No repo of the owner takes sound in or transcribes.** A search of the project folders for
  sound capture and Whisper found only a third-party library inside a Python virtual environment.
- **Whisper has run on this PC,** through an existing Claude Code skill's transcription step, on
  the owner's own recordings, with its small `base` model.
- **Sound devices.** Two microphones are active: the webcam's and the laptop's own. Headsets used
  before include Bluetooth earbuds, which switch to a hands-free mode in calls, and USB headsets.
  So the ears must follow a change of device, and echo matters when the webcam microphone is used
  with speakers.
- **Windows 11 build 26200** can take the sound of one app at a time.
- **The parts and their licences, all MIT:** the speech engine whisper.cpp; its .NET binding
  Whisper.net (1.9.1, with a Vulkan runtime for graphics chips and one for the processor); the
  Whisper models, from OpenAI; the Silero speech detector; NAudio (3.3.0) for taking sound in, if
  the developer uses it. MIT allows bundling in a paid product, with the copyright notices
  shipped.
- **Model sizes** (the files whisper.cpp uses): large-v3-turbo compressed (q5_0) 574 MB;
  large-v3-turbo full 1.62 GB; small compressed (q5_1) 190 MB; base 148 MB.
- **Graphics.** The Vulkan runtime runs on AMD, NVIDIA and Intel graphics, through the driver
  Windows already has. This PC's built-in graphics can borrow from its main memory.

# Part C — Build checks

The developer makes each check during the build, at the backlog item that names it. The result,
and any choice it forces, is recorded in `04b-build-decisions.md`.

- **C-1 — Aim.** A point that Claude names in a look must land on its target on both screens: the
  2560-wide one at 150% and the 1920-wide one at 100%.
  - Find the largest shrink at which Claude still reads ordinary menu text in a `window` look.
  - Check the stated token cost of a picture against what Claude Code really charges.
- **C-2 — Order.** Does a `body` call and a picture view placed in one response run in order? If
  not, the skill takes them in separate steps.
- **C-3 — The freeze.** Does a hook carried by a skill fire before every tool call in the IDE
  extension, and can it refuse the call? If not, use a hook in the user settings that goes by the
  saved state of the host. Record which sessions it then freezes.
- **C-4 — The listener under load.** With the PC busy and the watcher taking pictures at its
  fastest, Esc three times must stop the hands every time in 1,000 tries, and Windows must not
  remove the listener. One miss means the seam of D-27 is used.
- **C-5 — Waking after a usage-limit pause.** After Claude Code has waited for the limit to
  reset, does it carry on, and does a new `away wait` wake it?
- **C-6 — A long wait.** Does a background command that ends hours later still wake Claude in the
  IDE extension? Does the slow tick of the loop feature fire as the safety net?
- **C-7 — Screens off.** Can a look be taken while the screens are powered down? If not, the host
  keeps them awake during runs as well as during away sessions.
- **C-8 — The text reader.** Its speed and accuracy on small text on this PC. If it is too slow
  to label clicks while watching, the labels are worked out at study time.
- **C-9 — Dropping sent input while Stopped.** Check what else on this PC sends input, such as a
  password manager filling a box, and record what stops working while Stopped.
- **C-10 — Allow rules.** `body` runs without a prompt from both shells of Claude Code.
- **C-11 — The keys.** Ctrl+Alt+Y, N, P and R must not clash with the keyboard layout of the
  owner or with shortcuts of the apps the owner uses. Change the defaults if they do.
- **C-12 — Pictures of difficult windows.** Admin windows, browsers, video, and screens driven by
  DisplayLink over USB. A black or stale picture must be detected and not handed to Claude as if
  it were good.
- **C-13 — The ears keep up.** On this PC, with the PC busy, over a 30-minute sample of two people
  talking: every line is written within 5 seconds of the end of its speech (R-35), nothing is
  `missed`, and ordinary speech comes out right. Record the model setup picks, and the speed on
  the graphics chip against the processor.
- **C-14 — Echo.** With the webcam microphone and speakers, no `them` line comes back as `me`.
  With a headset, nothing of the owner's side is lost.
- **C-15 — Changing device.** A USB headset plugged in and out, and Bluetooth earbuds switching to
  their hands-free mode in a call: the ears follow within a few seconds (E50).
- **C-16 — Which app.** Calls in Teams, Zoom, WhatsApp and a browser each come out with the right
  `app`, and `mic-on` and `mic-off` match the call.
- **C-17 — No sound on disk.** During and after an hour of hearing, no sound has been written
  anywhere: not in temporary folders, logs, crash files or the working folder (INV-19).
- **C-18 — A clean PC.** On a Windows account or a virtual machine that has never had it, with
  only Claude Code present: the installer sets up everything; nothing in it names this PC, its
  screens or the owner; uninstall leaves only the notebook and, if kept, the recordings.
