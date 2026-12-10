# eyesNhands — Build Decisions

**Status:** Living — started 2026-11-26 with BL-1.1.

Decisions the developer made during the build, numbered from D-61, and the results of the build
checks (C-#) of [04-decisions-log.md](04-decisions-log.md) Part C. Plain words, at role level: the
code-level notes are in the repo's `docs/dev/`, and nothing here changes a pinned name unless it says
so and points at its dated entry in 04.

## Decisions

- **D-61 — One setup program, from the first item** (BL-1.1, 2026-11-26). The developer's installer is
  already a small program, not a script, because it must change the owner's Claude Code settings file
  without disturbing anything else in it (hundreds of allow rules, with Windows paths in them). It
  keeps a copy of the original beside it, adds only its two allow rules and its one hook, and takes
  away exactly those on uninstall. BL-6.1 grows it into the one installer.
- **D-62 — The settings page can be read by Claude but changed only by the owner** (BL-1.1). It lives
  beside the host's public state, where the owner's programs can read but only the host can write.
  The light's menu opens it with the host's rights. So Claude cannot raise its own look limit or
  empty the never-record list: these stay locks, not promises (03 §7).
- **D-63 — Where things live** (BL-1.1). The private store and the public mirror are per user, under
  the machine's program data, so another person on the same PC has their own. The private store can
  be read by administrators and the system only; Claude Code, which runs without admin rights, cannot
  open it (INV-16). The working folder is in the owner's local app data. The notebook is a folder in
  the owner's user folder, with a local git history and no remote (INV-14).
- **D-64 — The channel's guard** (BL-1.1, D-28). Only the owner's account may open it, network logons
  are refused outright, and its integrity level is set to that of ordinary programs, so the owner's
  non-admin command can reach the admin host while a sandboxed program (a browser's) cannot.
- **D-65 — The body is never in a picture** (BL-1.1, INV-20). Every window of the body (the light, the
  notices, later the ring, the cards and the words window) is left out of every screen picture by
  Windows itself. The owner sees them; looks and recordings do not.
- **D-66 — The lock screen counts as blocked** (BL-1.1, E4). Since Windows 10 the lock screen runs on
  the ordinary desktop, so "is the input desktop ours?" is not enough. The host also asks Windows
  whether the session is locked, and treats the lock screen and Windows' own admin prompt in front as
  blocked. Found on this PC on 2026-11-26: the owner had locked it, and the first look showed the
  lock screen's picture.
- **D-67 — A black picture is said to be black** (BL-1.1, C-12). A look that comes out (nearly) pure
  black is taken again; a window look then falls back to the window's own rendering; if it is still
  black the answer carries `blank` true and a message, so Claude never reads it as the screen. This
  adds one field to the `look` answer: a contract addition, dated in 04 ("Changes after Gate 4",
  2026-11-26) for the owner's approval at the Epic 1 checkpoint.
- **D-68 — No host costs no waiting** (BL-1.1, E1). When no host has the channel open, the command
  answers `no-host` at once instead of waiting for a connection. The hooks rely on this so that a
  stopped host never slows Claude Code down.
- **D-69 — Which Claude Code session has control** (BL-1.1, for D-30 in BL-1.2). Only hook input
  carries Claude Code's session id. The hook before each tool call tells the host when a session
  runs the body command; the sessions that drive the body during a run are the ones the freeze
  applies to. Other sessions carry on.
- **D-70 — "Quit" lasts until the next sign-in** (BL-1.1, U8). The sign-in task checks every minute,
  so quitting from the menu leaves a marker that keeps the host down until the owner signs in again
  or runs `body host start`.
- **D-71 — The run keeps the screens awake** (BL-1.1, C-7). While a run is open the host asks Windows
  to keep the PC and its screens on. This settles C-7 whichever way the test goes.

- **D-72 — No verb re-arms** (BL-1.2, R-7). `rearm` and its likely spellings are verbs that always
  answer `refused` with `owner-only`, even while Stopped, so the scenario "Claude tries to re-arm
  through `body`" has a clear answer. Only the owner's real Ctrl+Alt+R or a real click on *Re-arm*
  in the light's menu re-arms.
- **D-73 — Hooks run with no shell** (BL-1.2, C-3). Both hooks name the body command by its full path,
  with their arguments listed apart (Claude Code's "exec form"), so neither the shell's quoting nor the
  PATH a session started with can switch the freeze off. Setup writes the path into the skill when it
  installs it.
- **D-74 — How the listener is checked** (BL-1.2, D-31, E8). Every event the hands send carries a tag
  and a number; the oldest one not heard within 0.6 s is a stall. The hands then stop, the listener is
  installed again once, and if it hears again the action answers `stale-look` (look, then go on); if
  not, Stopped with *Cannot hear the keyboard*. The minute check counts a miss only when Windows saw
  new input that the listener did not, twice running: unlocking the PC or answering Windows' own admin
  prompt happens on a screen no listener can hear, and is one burst, never two. Nothing is checked
  while the PC is locked, and a run that begins on the lock screen skips its probe (its first action
  answers `blocked`).
- **D-75 — The paces** (BL-1.2, R-30). Starting values: a move across 2 560 pixels takes about 1 s,
  0.33 s or 0.15 s; the pause before pressing is 0.5 s, 0.15 s or 0.06 s; typing goes at about 8, 20
  or 60 keys a second. The pointer moves on a slight curve with a hand's timing (slow at both ends),
  and no single step is longer than 24, 48 or 90 pixels — so even at `fast` it travels, never jumps
  (D-59). To be tuned on this PC at the on-PC check.
- **D-76 — The body's own controls take real clicks only** (BL-1.2, INV-1). The light lets clicks pass
  through to the window under it, except its small handle. The listener swallows a click on the
  handle: a real one opens the menu, a sent one is dropped. Menu entries act only when the click that
  chose them was real.
- **D-77 — Typing** (BL-1.2, D-9). Each character is typed with the key that makes it on the keyboard
  layout of the window in front (with Shift or AltGr), and as a character event when the layout has no
  such key; a line break is Enter. So it works on any layout without knowing it in advance (D-56).

- **D-78 — Giving way is decided inside the listener** (BL-1.3, R-8). During a run that is not paused
  and has no question showing, any real key, click or wheel turn gives way at once, and real mouse
  movement does once it carries the pointer more than `giveWayPixels` in one burst (a burst ends after
  0.4 s still), so a bumped desk does not. The flag is set in the hook itself, so the hands stop before
  their next event. Touching the mouse to answer a question never gives way.
- **D-79 — Waiting has an end** (BL-1.3, R-9). `wait` returns `no-answer` after `confirmWaitSeconds`
  with the run still paused, so one call never outlasts a Claude Code tool call; Claude waits again or
  ends its turn. When the owner ends a paused run with Ctrl+Alt+N, the run is recorded `parked` with
  the note "the owner ended it after taking over".
- **D-80 — One question at a time** (BL-1.3, E31). The same kind and the same words make the same
  question: asking again waits on it. A different question takes its place, and the first counts as
  not answered. Every question is kept on the run's record with its answer, who gave it and when.
- **D-81 — `find` reads at true size** (BL-1.3, D-29). It reads a fresh picture of the look's area at
  true size with Windows' own text recognition (the languages of the owner's profile), in tiles where
  the area is wider than Windows reads at once, and names each match as a point in the look. Small text
  reads far better than it would in the shrunk look. A look whose window moved is stale for `find` too.

- **D-82 — How the recordings are kept** (BL-2.1, 02 §9). One folder per day in the private store:
  the activity log as one line of JSON per event, the pictures as JPEG shrunk to fit 1 920 × 1 200,
  and (from BL-3.1) the transcript. A picture is kept only when a small grey thumbnail of it differs
  from the last kept one, so a screen that did not change costs nothing.
- **D-83 — When the watcher counts typing** (BL-2.1, INV-4). Every key that is not a shortcut counts
  as typing, Enter and Backspace included; a shortcut is a key with Ctrl, Alt or Win held, or a
  function key. AltGr (which Windows reports as Ctrl+Alt) is typing. A key held down counts once.
  Bursts end after 2 s still; idle is 5 minutes with no real input.
- **D-84 — No recording on the lock screen** (BL-2.1). While the PC is locked the watcher rests: the
  owner is not at the PC, and the lock screen is not a window of theirs.
- **D-85 — The words at a click** (BL-2.1, D-29). The watcher reads a small strip around each click
  (420 × 64 pixels) with the text reader, off the listener's thread, and keeps the line under the
  pointer (at most 60 characters). If C-8 shows this is too slow, the labels move to study time.
- **D-86 — A study session covers the days since the last one** (BL-2.1, 01 §10). Without dates,
  `study begin` covers the days after the last study session, up to today, within the days still kept.
  A study session left open when the host restarts is closed.

- **D-87 — Which picture `study picture` gives** (BL-2.2). The kept picture nearest the time asked,
  preferring the one at or just before it (it shows what was on the screen at that moment), within ten
  minutes. None near: `not-found`, and nothing is counted. It is shrunk as a window look is (at most
  1 280 wide and about 1 100 tokens).
- **D-88 — The owner's hand edits are found by the notebook's history** (BL-2.2, 02 §4). Before a
  study session the skill asks the notebook's history what changed since the last save: those changes
  are the owner's, so the facts they touch become `told`, and are saved first with one line of their
  own.
- **D-89 — A study verb with no study session open** (BL-2.2) answers `refused` with `no-run` and a
  message saying no study session is open: the nearest pinned reason, so no new name is needed.

- **D-90 — What makes a job `seen`** (BL-2.3, 02 §8). A job is a folder of the notebook with a guide;
  the guide alone makes it `seen`. Its trust, clean runs, agreement date, schedule and last run live
  in the host's record in the private store. `job list` lists both together, so a job the owner
  picked shows at once; and what Claude writes in the notebook never changes the record (INV-11).

- **D-91 — The ears worker's channel** (BL-3.1, D-48). The host starts the worker and talks to it over
  the worker's own standard input and output: one line of JSON each way. Only the host holds that
  channel, so nothing else can tell the ears what to hear or read what they heard. The worker runs
  below normal priority, and anything it prints to its error stream is thrown away (it could hold
  words).
- **D-92 — How speech is found** (BL-3.1, E53). Each stream has a small energy detector that follows
  the background level: a stretch starts on sound well above it, ends after 0.6 s of quiet or at 25 s,
  and anything under 0.4 s is dropped. Whisper's own no-speech threshold, and a filter for the marks
  it writes for music and noise, catch the rest. The Silero detector of B-6 is left out for now: the
  simple one did well on the sample; to look at again with real calls at C-13.
- **D-93 — Which app said it** (BL-3.1, R-33). The PC's sound is taken app by app with Windows' own
  per-app capture (one stream for each app playing sound, its child processes included), so each line
  names its app. The microphone follows Windows' default device, so a headset plugged in mid-call is
  followed (E50). Windows converts everything to 16 kHz mono before the worker sees it.
- **D-94 — The model setup picked** (BL-3.1, D-50) is noted beside the models in the install folder:
  its name, file, fingerprint and measured speed. The host checks the fingerprint before every load;
  a model that does not match is never loaded (E46).
- **D-95 — `unclear`** (BL-3.1, 02 §9). A line is marked `unclear` when the model's average confidence
  in its words is under 0.55.
- **D-96 — *hearing* on the light** (BL-3.1, INV-6) shows from the first sound of a stretch until 3 s
  after the last, with the app, in Learn mode; in a run the light says *hearing*.

- **D-97 — The echo rule** (BL-3.2, R-33, E51). A `me` line is held for up to 2.5 s, so that the
  `them` line it may repeat can arrive first. A `me` line that overlaps a `them` line in time (give or
  take 2 s) and shares at least 60 % of its words, in order, is an echo copy and is dropped. Windows'
  own echo removal is not used: the rule is what is tested, and it needs no particular microphone.
- **D-98 — A sound device that goes away** (BL-3.2, E50). The microphone follows Windows' default
  device by itself; any stream whose device disappears (a headset unplugged, Bluetooth earbuds
  switching to their call mode) is opened again every second for half a minute. The worker reports the
  gap; more than 3 seconds gets a `missed` line.
- **D-99 — Falling behind** (BL-3.2, R-34, E48). The host tells the worker its limit, 5 minutes of
  waiting speech. Past it the worker drops the oldest stretch and says how much; the host writes the
  `missed` line and shows the notice at most once an hour.
- **D-100 — `mixed`** (BL-3.2, E52). Apps are heard one by one, so two apps talking at once each keep
  their own name. An app that Windows will not let the ears hear on its own is heard together with the
  rest of the PC's sound, and those lines say `mixed`.

- **D-101 — What counts as a call in the timeline** (BL-3.3, 02 §9). The words of one app with no
  gap longer than two minutes are one call, or one stretch of other speech; its line gives the app,
  how long, and how many words `me` and `them` said. It sits in the timeline in time order among the
  window stretches.
- **D-102 — The words limit, line by line** (BL-3.3, R-40). `study detail` hands out the words of a
  stretch in time order, a whole line at a time, until the next line would pass the limit; the rest
  are left out and the answer says so. Once nothing is left, logs come with no words at all (E59).
- **D-103 — The word list** (BL-3.3, R-38). `learn words --set` reads the owner's page, keeps the names
  (the note after a dash, headings and list marks are dropped), stores them in the private store, and
  hands the ears the new hint at once; the worker gets it again whenever it starts. Checked on this PC
  (2026-11-26) with a synthetic sentence: without the list the small model wrote *Fabricam* and
  *Kontosso Logistics*; with it, *Fabrikam* and *Contosologistix*, as listed.

- **D-104 — The agreement page has a fixed shape** (BL-4.1, 02 §7). A title line, then *What it is*,
  *When*, *Alone it may* (one kind per line, with what it covers), *Always parks* and *Limits*. The
  host reads it to show the card (U4) and, later, to answer for the job in an away session. A page that
  lets the job pay is refused outright (INV-10). Its fingerprint is SHA-256 of the page with line
  endings made the same, so a changed line ending is not a changed agreement but any other character
  is.
- **D-105 — Which runs count** (BL-4.1, R-24). Only an Interaction run of a job that ends `done` gets
  the end question; one that ends `parked` or `failed` is not clean, with no question. A run the host
  lost by going down leaves the count as it was; a run ended by the kill switch is not clean.
- **D-106 — The promotion question is part of `end`** (BL-4.2, R-24). After a clean run that brings
  the count to three or more, `end` asks *Let it do "<job>" alone while you are away?* before it
  answers, and reports `promoted`. *Not yet* changes nothing; the next clean run asks again.
- **D-107 — An Autonomous begin's refusals, in order** (BL-4.2, INV-8): `agreement-changed`, then
  `not-earned`, then `no-away-session` — the first is the one Claude can act on (`job agree`).
- **D-108 — A changed agreement is noticed whenever its job is listed or begun** (BL-4.2, R-25): the
  job steps back to `interaction` with 0 and keeps the old fingerprint until the owner approves the new
  page on screen.

- **D-109 — Schedules** (BL-5.1, 02 §7). The host reads a job's schedule from its agreement's *When*:
  every N minutes or hours, once at a time, once at the start, daily or on weekdays at a time. A *When*
  it cannot read leaves the job waiting, and the away card says so.
- **D-110 — The away clock** (BL-5.1, Job 5). It hands out one due job at a time, the one whose time
  came first. Due times count from the job's last run, so a job missed several times while Claude
  Code waited for its usage limit runs once (E44).
- **D-111 — Two look limits in an away session** (BL-5.1, E42). Every look of an Autonomous run counts
  against the run's own limit and against the session's. When the session's is reached, the run in
  progress is parked and the session ends as `limit`.
- **D-112 — `away stop` ends the session as `owner-back`** (BL-5.1): Claude calls it when the owner
  says in chat that they are back. The run in progress, if any, is parked.
- **D-113 — *Are you back?*** (BL-5.2, E39). The card shows *Carry on* (Ctrl+Alt+Y) on the left and
  *I am back* (Ctrl+Alt+N) on the right, like every other card; the keys are as pinned. During a run
  it also pauses the run. Five minutes with no more real input carries on by itself.
- **D-114 — Which endings are `blocked`** (BL-5.2, E40, E43). Windows locking, signing out or shutting
  down ends the session as `blocked`, with any run parked. The host going down and starting again on
  its own is not an ending: the session carries on if its time has not come.
- **D-115 — `no-claude`** (BL-5.2, E41): 15 minutes after `away wait` handed out a due job with no run
  begun. Ended sessions are kept (the last 20) for `away report`; one whose report was never asked for
  is told to Claude by the session-start note.

- **D-116 — One folder, self-contained** (BL-6.1, D-56). The command, the host, the ears worker and the
  setup program are published for 64-bit Windows with their own .NET, into one folder where they share
  it, so a PC needs nothing but Claude Code. Only the 64-bit Windows builds of the speech engine are
  carried (for the processor, and for graphics chips through Vulkan); the engine's packages also bring
  Linux, macOS and other Windows builds, which are left out.
- **D-117 — The installer is one file: a small launcher with the body on its end** (BL-6.1). The
  launcher carries its own .NET, trimmed, in one file; it unpacks the body into a temporary folder,
  runs the setup program from there and cleans up. 81 MB in all (the launcher 10.5, the body 70.6
  zipped). Not a Windows Installer package: that needs build tools this PC does not have, and the
  setup window (U10) is the body's own.
- **D-118 — Two checks stop the build** (BL-6.1, C-18, B-6). Nothing in it may name the PC it is built
  on, its screens or its user; and every file must be the body's own, part of .NET, or named in the
  third-party notices. The second check found two .NET libraries the speech engine's binding uses
  (Microsoft.Extensions.AI.Abstractions and System.Numerics.Tensors, both MIT); they are in the
  notices. **A correction to B-6:** the part of the Windows SDK that the text reader uses is under
  Microsoft's Windows SDK licence, which allows it to be shipped with a program, not under MIT. The
  notices say so.
- **D-119 — The setup window follows the admin part, and the owner's files wait for the body** (BL-6.1,
  U10, E36). The admin part reports line by line; the skill, the hooks, the allow rules, the PATH
  entry and the notebook are set up only once the body is in place. *Cancel* before that changes
  nothing (*Cancelled. Nothing was installed.*). During the ears it stops them, keeps what was
  already fetched, and finishes with *The eyes and hands are ready. The ears were not set up; run this
  installer again to fetch the speech model.*
- **D-120 — How an update replaces the body** (BL-6.1, 03 §11). The sign-in task is paused, the host
  and the ears worker are stopped, the install folder is made to hold exactly the new body except the
  speech models, and the task is started again (also after a failure, once the body was in place).
  A file in use — a `body` command a Claude Code session is still running — is renamed and replaced,
  and the old copy goes when it is free or at the next restart of Windows. The host's store is never
  touched, so Stopped, trust, recordings and settings stay.
- **D-121 — Uninstall from Settings too** (BL-6.1, E36). The installer adds eyesNhands to Settings >
  Apps. Uninstall from there runs the setup program inside the install folder, so the folder is
  deleted once that program has ended. Only the body's own PATH entry is taken away (an early version
  rewrote the rest of the PATH and dropped an empty entry; found on this PC and fixed). A Claude Code
  settings file that the install created, and that is empty again, is deleted.
- **D-122 — A PC whose graphics chip fails the speech engine** (BL-6.1, E58). If the speed test fails
  outright on the graphics chip, it runs again on the processor alone. Setup records that, and the
  ears worker then keeps to the processor. A PC without a graphics chip the engine can use needs no
  such step: the engine falls back to the processor by itself, and the speed test times that.
- **D-123 — The version check** (BL-6.1, 03 §11). The installer writes its version into the skill.
  When `body status` gives a different `host`, the skill tells the owner in one line that running the
  newest installer again puts them right, and carries on.
- **D-124 — What setup reads about the PC is shown, not kept** (BL-6.1). The setup window shows the
  screens and their scaling, the keyboard layout, the language and the text reader's languages, so a
  clean PC's own values can be seen. Nothing of it is stored; the host reads it all again at every
  start.

- **D-125 — The skill's header must be valid YAML** (BL-6.1, found by C-3). The description had been one
  unquoted line holding ": " ("You have control of my PC: …"). Claude Code could not read the header and
  ignored all of it: the triggers and the freeze hook. It is now a folded block, and a test reads the
  header — as written and as installed — with a YAML parser.
- **D-126 — The installer allows the skill itself** (BL-6.1, C-3). Claude Code asks before it loads a
  skill that carries a hook; the installer adds `Skill(eyesnhands)` beside `Bash(body *)` and
  `PowerShell(body *)`, and uninstall takes it away with them.
- **D-127 — `find` matches through the text reader's slips** (BL-1.3, C-8). When nothing matches word for
  word or inside a word, `find` tries the words of a line run together ("INV 20431" for "INV-20431"), and
  then, for a query with digits, reads O and D as 0 and l and I as 1 inside words that already hold a
  digit ("El,245.DO" for "£1,245.00"). Plain words are matched as before.

- **D-128 — The speed test times call-sized pieces** (BL-3.1, D-50; forced by C-13). A call reaches the
  engine as short stretches (in C-13's call, half of them were under 2.7 s), and each stretch costs the engine
  nearly the same however short it is. Timed whole, the 16-second sample promised the large model 4.3×
  on this PC; on 3-second pieces it gets 1.3×, and it fell behind in a real-paced call. Setup now times
  the sample cut into 3-second pieces, and the rule stays as it was: the large model at 2× or more, the
  small one at 1× or more, else the ears off.
- **D-129 — Flash attention, and each stretch heard on its own** (BL-3.1; forced by C-13). The engine
  turns on flash attention (the same words, about a third faster), falling back without it if the
  graphics driver cannot do it; and it no longer carries the last stretch's words into the next, which
  could be the other person's, and which cost time. Tried and not taken: shrinking the engine's audio
  window to the stretch — faster, but 11 % of the words came out wrong.

- **D-130 — The ears worker runs at normal priority, not lower** (BL-3.1; forced by C-13; *changes part
  of D-48, for the owner's approval*). With the PC busy, a lower priority let the worker go seconds at a
  time without the processor, and lines came up to 8 s late. D-48's reason stands untouched: the worker
  is still its own program, and the kill switch's listener runs above it, in the host. The worker uses
  next to nothing while it waits, and most of its work is on the graphics chip.

- **D-131 — Setup waits while Claude Code reads its files** (BL-6.1; found on the first real install).
  Claude Code reads its settings and skills again whenever their folder changes, and Windows will not
  replace a file that any program has open. So the first real install stopped at "Access to the path is
  denied": the skill had just landed, and Claude Code was reading its settings as setup replaced them.
  Setup now writes each of the owner's files whole beside it and moves it into place, trying again for
  up to half a minute while the file is in use, then failing with the file's name. It writes the skill
  over file by file instead of deleting its folder first (a folder something watches cannot be made again
  straight after it is deleted). If Claude Code's part still fails, the window follows the admin part to
  its end, shows how the ears ended, and says that running the installer again finishes it.
- **D-132 — The listener's self-check is a move to where the pointer already is** (BL-1.2, D-31; found
  on the first real run). The check sent a mouse move of no distance, which Windows drops before any
  listener sees it, so the very first run stopped itself as "cannot hear the keyboard" (the owner's own
  keys were heard all along). It now sends a move to the pointer's own place, which every listener
  hears and which moves nothing; a test checks it on the real desktop. The refusal Claude is given while
  Stopped now says why: the owner's Esc presses, or the body's own stop.
- **D-133 — A key's answer names the window the keys went to** (BL-1.2; found on a real run). The
  answer's `window` was read after the keys were sent, so Alt+F4 on a browser window was answered with
  the name of the window that came forward once the browser closed — the contract says it is the window
  that got the keys. `type` and `press` now name the window that was in front when the keys went in; a
  click still names the window in front after it, which is the one clicked.
- **D-134 — A drag can follow a path** (BL-1.2; the owner's request, see 04). A two-point drag
  could only glide on its own slight curve, so a drawing had to be cut into hundreds of short
  strokes, each a separate press and let-go with its own pauses (a horse's head took about 1,000
  strokes and 27 minutes). With three or more points the button is held down the whole way and the
  pointer runs straight from point to point in steps of 3, 5 or 8 pixels (watch, normal, fast), one
  step per 10, 8 or 4 ms, with no bend and no slowing. A two-point drag is unchanged.

- **D-135 — The light's menu no longer breaks on a click** (U8; found by the owner). The menu was
  thrown away the moment it closed, while Windows was still finishing the click that closed it, so
  picking *Quit* or *Settings* showed "Cannot access a disposed object". The menu is now thrown away
  only once the click is over, and each entry acts after the menu has closed.

- **D-136 — Eyes first: Claude works like a person at the PC** (the owner's direction, 2026-11-27;
  *changes R-4 and §4 of 01*). On a real task (find a project in the Claude app and print a paper
  from it), Claude read the notebook and searched the disk before its first look, as R-4 and its own
  habits led it to. A notebook page about another project sent it to the wrong window, and about ten
  calls went by before it saw the screens. The owner's direction: Claude has a brain of its own, so
  the skill gives it eyes, hands and the hard rules, and lets it work as a person given the task
  would (look, click the obvious thing, look again) without rationing its looks. Now a task starts
  with one call (`status`, `begin`, `look map`) and the picture is viewed before anything else. The
  notebook is read when Claude reaches something it may have noted before, or is stuck; a job still
  starts from its guide. The skill and 01 no longer ask for fewer looks; the limit of 80 stays as a
  safety net. The skill also names body.exe's full path, for a session that started before Windows
  put it on the PATH.

- **D-138 — How the body reads a routine's guide** (BL-7.1, D-137, 02 §6). Only the header, a block
  between two `---` lines at the top: `title`, `description` and `blanks`; any other line in it is
  left alone (the guide may carry `name:` for the owner's reading). `blanks` is one line, each blank
  a name and what goes in it in brackets, parted by semicolons outside the brackets:
  `month (the month to do, such as Dec 2026); client (Northwind or Contoso)`; `none`, or no line at all, is
  no blanks. A name is lowercase letters, digits and dashes, at most 32 characters; at most 8 blanks.
  A guide with no header still works as before: its title is its first `# ` line, or the folder's
  name. A header the body cannot read is not guessed at: `job list` shows the job with a `problem`
  saying what is wrong, and `begin` refuses the job with the same words until it is fixed.
- **D-139 — `--fill`, not `--with`** (BL-7.1). The blanks go in one option, `--fill "month=Dec
  2026; client=Northwind"`: `name=value` pairs parted by semicolons, each value one line of at most 100
  characters. `--with` was the first idea, but `click` already takes `--with ctrl`, and one word with
  two meanings in the same contract invites mistakes. Every blank the guide names must be filled and
  nothing else: a missing or unknown blank is a `bad-request` naming it, with the blank's hint, before
  anything else is checked, so a run never begins half-filled. `--fill` without `--job` is a
  `bad-request`. A semicolon cannot be part of a value; no routine so far needs one.
- **D-140 — A routine's run makes no trust record** (BL-7.1, INV-11). `lastRun` in `job list` used
  to come only from the trust record, which an Interaction run of a handed-over job updates. An
  Action run of a routine updates it only when the job already has a record; otherwise `job list`
  and the Routines window take the last run, and the count of runs, from the run records. So asking
  for a routine never creates a trust record, and a routine put away (its folder moved out of `jobs`)
  drops off the list unless it had been handed over. An Action run of a job also keeps no `clean` and
  no end answer (it has no end question), and `job runs` shows `—` in that column. The looks limit of
  an Action run is `looksPerRun`, even when the job has an agreement with a smaller one: the
  agreement's limits are for the runs it governs.
- **D-141 — The Routines window is read-only and not guarded** (BL-7.2, U11, INV-1, INV-20). The words
  window (U9) drops every sent click on its area, because the words must reach Claude only through
  `study` and `hear`. The Routines window shows nothing Claude cannot already read in the notebook
  and through `job list`, and a guarded area that stays open behind other windows would silently drop
  Claude's clicks there. So it is not guarded; instead its buttons act only when the press that
  chose them was the owner's own (the same check as the menu's entries). Like every window of the
  body it is never in a picture. Its buttons: *Copy the words for Claude* (puts *Run month-end for
  <month>* on the clipboard), *Edit the steps* and *Open its folder* — both opened through Explorer,
  so the file opens as the owner and not with the host's admin rights. There is no *Run* button:
  the body has no brain of its own, and starting Claude Code from the host is what away sessions are
  for.
- **D-142 — Moving `owner/routines` to `owner/rhythm`** (BL-7.1, D-137). Setup moves the folder when
  the old one exists and the new one does not, rewrites each moved fact's `kind: routine` header line
  to `kind: rhythm` (that line only), and fixes INDEX's paths. It saves the move in the notebook's
  history with one line of its own, adding only the moved paths and INDEX, so an edit of the owner's
  not yet saved stays unsaved and is still seen as theirs by the next study session (D-88). The
  version is now 1.1.0: the skill checks it against the host's, and a 1.0.0 host would refuse
  `--fill`.
- **D-143 — A call is heard through the whole PC's sound** (BL-3.2, R-32, E52, found 2026-12-05). Nine
  days of real Learn on this PC wrote words from videos and voice notes but not one line from any of
  the owner's Teams calls (about four hours) or a 12-minute WhatsApp call, though `mic-on` and
  `mic-off` named the app each time. Why: call apps play the other side as a "communications"
  stream, and Windows' per-app capture (D-93) hands those over as pure silence — measured with a
  player of our own: the same speech as an ordinary stream peaks at 0.92, as a communications stream
  at 0.000, with or without the microphone open, and in both of Windows' per-app modes (this app's
  tree, or everything but a tree). Nothing fails, so the E52 fallback never fired. The whole device's
  sound does carry it (peak 0.93). The rule: while learning, an app that **has the microphone and
  plays sound** is a call; the worker then hears the whole sound of the device that app plays on (or
  the default communications device) in place of the apps one by one, so each line is written once.
  The lines name the call's app, or say `mixed` while another app plays sound too; a new label is
  taken without opening again. An app that has the microphone but plays nothing (dictation in the
  IDE) is not a call, so a video during dictation keeps its own name. Never while a listed app plays
  sound or has the microphone, since the whole PC's sound would carry it (INV-21): the call then goes
  unheard, as before. A run is unchanged (it hears apps one by one; Claude takes no calls, R-31). The
  host log says when a call starts and ends being heard. Contract: `sources` gains `call`
  (`{"app":…,"label":…}` or null). Test aid: `--play-as-call <wav> <seconds>`; the real-sound
  integration test runs with `EYESNHANDS_SOUND_TESTS=1`, as it plays aloud.
- **D-144 — The microphone never opened** (BL-3.1, found 2026-12-05). The host log held "cannot hear
  the microphone on its own: InvalidOperationException" every time an app took the microphone, from
  the first day: the worker opened it with default-device routing (D-98) through NAudio's `Build()`,
  which that routing refuses ("Automatic stream routing is activated asynchronously — call
  BuildAsync()"). Now `BuildAsync()`, as the per-app streams already were; the error message now
  carries the exception's words. An integration test opens the microphone on any PC that has one.
  Version 1.1.1.

## Build checks

| Check | Item | Result |
|---|---|---|
| C-2 — a body call and a picture view in one response | BL-1.1 | **Holds** (2026-11-26). A shell command that wrote a picture only after 3 seconds, and a view of that picture, sent in one response: the view waited and showed the picture. The skill still views each picture after its answer, because the file's name comes from the answer. |
| C-7 — a look while the screens are off | BL-1.1 | **Holds** (2026-11-26). Looks taken after 14 minutes with no input, well past this PC's 5-minute screen timeout, came out right (the lock screen's picture on the main screen, black on the second, as Windows shows it). The host also keeps the screens on during runs (D-71). |
| C-10 — the allow rule from both shells | BL-1.1 | **Holds** (2026-11-26, in a fresh Claude Code 2.1.330 session started from the command line, the same program the IDE extension runs). With only `Bash(body *)` and `PowerShell(body *)` as rules, `body status` ran from both shells with no approval asked; in a control session without them, both were refused as needing approval. Found on the way: Claude Code ignores allow rules in a folder's own project settings until that folder is trusted — the installer writes them to the user settings, where this does not apply. Still to see once installed: the same in an IDE window. |
| C-12 — difficult windows, DisplayLink screens | BL-1.1 | **Holds** (2026-11-26, installed for real, run R-20261126-005). Black-picture detection, retry and the window fallback are built and tested on stand-ins (D-67). On this PC: the main screen (150 %) is the one on DisplayLink, and every look of it this day came out right — Outlook, Paint, the IDE. A browser playing a video, on each screen: the video's frame is in the picture, not black, and looks taken a second or two apart show the clock on the page moving on (fresh, not stale); `find` read the page's words. An admin window (Task Manager, running with admin rights): its picture came out right, and a click on it worked, as D-7 means. Not checked: video under copy protection (it needs one of the owner's paid services); D-67's detection is what covers it. |
| C-1 (first half) — readable shrink; true token cost | BL-1.1 | **Done, no change forced** (2026-11-26). Read blind — a maximised window at 150 %, 9-point Segoe UI, filled with made-up words, codes, dates and amounts no one had seen, shrunk as a window look is: at the look's own size (2.7× smaller, 1 280 × 535, 920 tokens) Claude read 225 of 225 cells exactly; at 3× also 225 of 225; at 4× 178 of 225 (79 %). So ordinary text stays readable down to about a third of its size, and the window look keeps a margin on both screens (a maximised window on the 100 % screen shrinks only 1.5×). The true cost, measured in a fresh Claude Code session: a 280 × 280 picture added about 105 tokens and the 1 280 × 535 look about 925, against the stated 100 and 920. |
| C-1 (aim) — a point lands on its target on both screens | BL-1.2 | **Holds** (2026-11-26, installed for real, run R-20261126-005). Unit-tested: a point maps to the centre of its picture pixel on the 150 % and the 100 % screen. On this PC: a full-screen window of 12 numbered red squares at places only it knew logged where every press landed; Claude named each square's middle from one ordinary window look and clicked it. Squares the size of a small toolbar button (20 × 20 at 100 %, 30 × 30 at 150 %): **12 of 12 on each screen**, at most 1.4 pixels from the middle on the 100 % screen and 2.2 on the 150 % one. Squares of 9 × 9 on the 150 % screen — 3 pixels across in the look: **12 of 12**, at most 3.2 pixels off. A close look is not needed even for very small targets. |
| C-3 — the freeze hook in the IDE extension | BL-1.2 | **Holds, after a fix** (2026-11-26, in fresh Claude Code 2.1.330 sessions started from the command line). First run: no freeze — Claude Code could not read the skill's header (an unquoted description holding ": ") and ignored all of it, the hook and the triggers with it (D-125). After the fix, once the skill loads, Claude Code adds its hook to the session, and with the saved state Stopped for that session the hook refused both a shell command and a file read with the Stopped words. Controls: not Stopped → both ran; Stopped for another session → both ran. A skill that carries a hook asks for permission before it loads, so the installer now allows it (D-126). Seen once installed, in the IDE extension (2026-11-26, the first real run): when the body stopped itself (D-132), the hook refused this session's every tool call, file reads included, until the owner re-armed with Ctrl+Alt+R. **With a real Esc × 3** (2026-11-26 15:19, run R-20261126-009 open in this IDE session): the run gave way at the first press, ended `stopped` at the third, and the hook refused Claude's next tool call — a file read — with the Esc wording (D-132); after the owner's Ctrl+Alt+R the session's tools ran again. Earlier the same afternoon, a Stopped with no run open froze no session, as designed (only the sessions using the body are frozen). The fallback (`--freeze-in-settings`) is not needed. |
| C-4 — the listener under load, 1 000 tries | BL-1.2 | **Pending the owner.** Only real Esc presses count, so it needs real presses (or a key-pressing device) on an unlocked PC with the watcher busy. The hook procedures do no slow work (D-74), which is what keeps Windows from removing them. |
| C-8 — the text reader on small text | BL-1.3 | **Done** (2026-11-26, on windows drawn the way Windows draws its own, 9-point Segoe UI, with the PC kept busy by C-13). A whole window takes **0.2–0.3 s** (1 920 × 1 080 at 100 %, 2 560 × 1 440 at 150 %). Plain words — menus, labels, names — are read exactly: 99.6 % at 100 %, 100 % at 150 %; 8-point status-bar text 100 %. Codes and amounts are the weak spot: at 100 % the reader drops hyphens and splits codes ("INV-20431" → "INV 20431"), and it reads "£1,245.00" as "El,245.DO". `find` now matches through both (D-127): it finds 42 % of the codes at 100 % (some lose a letter) and 100 % at 150 %, and 68 % / 94 % of the amounts. When `find` finds nothing, Claude aims from a close look, as the skill already says. |
| C-11 — Ctrl+Alt+Y, N and R do not clash | BL-1.3 | **Partly done** (2026-11-26). On both keyboard layouts installed here (UK, and UK English with the US keyboard) Ctrl+Alt+Y, N, P and R type nothing, and no program has claimed any of them as a shortcut for the whole PC (each could still be registered, then was let go). The keys are live only while a question shows, the run is paused, or (for R) Stopped; only then does the body keep them from the app in front, so an app's own use of them is lost just at those moments. The owner's IDE (2026-11-26): none of the four is bound by the owner or by any of its 37 extensions on Windows (one extension uses Ctrl+Alt+R on other systems, Shift+Alt+R here). Still for the owner: the four keys in Outlook, Teams and WhatsApp. Left to the owner on purpose — pressing unknown shortcuts in the owner's open emails could change one. |
| C-4 again, with the watcher at its fastest | BL-2.1 | **Pending the owner** (as C-4 above), with Learn on: the watcher works on its own thread, below the listener's priority, and nothing it does runs in the listener's hook. |
| C-8 for labelling clicks while watching | BL-2.1 | **Fast enough** (D-85 stands): a strip around a click is a small part of the 0.2–0.3 s a whole window takes, so clicks are labelled while watching. |
| C-11 for Ctrl+Alt+P | BL-2.1 | **Partly done** with C-11 above: types nothing on either layout here, and no program has claimed it. |
| C-13 — the ears keep up; the model picked; graphics chip against processor | BL-3.1 | **Holds, after three changes** (2026-11-26). The sample: a made-up call between two people in two of Windows' voices, each side fed as its own stream at the pace of real sound (an app's sound for one, the microphone for the other), about one turn in eight talking over the other; the PC kept busy with 12 of its 16 processor threads at full work. **Run 1** — the large model, as the first speed test picked, the worker below normal priority, an hour: it fell behind from the first minute; every one of 900 lines came later than 5 s (median 339 s), and 158 `missed` gaps dropped 581 s of speech. Why: a call reaches the engine as short stretches (median 2.7 s), each costing nearly the same however short; on such stretches the large model runs only 1.1–1.5× as fast as speech here, not the 4.3× the whole-sample test promised. Changes: the speed test now times call-sized pieces (D-128) — so setup picks the **small model** on this PC (large 1.3×, small 4.9×) — and the engine uses flash attention and hears each stretch on its own (D-129). **Run 2** — the small model, below normal priority, 30 minutes: median 1.2 s, but 17 of 526 lines were 5–8 s late, each after the worker had gone 6–10 s without the processor; no `missed`. Change: the worker runs at normal priority (D-130). **Run 3** — the same call, normal priority: **526 lines, median 0.8 s, 95th percentile 1.3 s, worst 2.0 s; no line later than 5 s; nothing `missed`**; word error rate 1.3 % (the app side) and 0.6 % (the microphone side). Graphics chip against processor, for the record: on the 16-second sample, large 4.3× against 0.68×, small 11.5× against 3.2×. Still for the owner: the same with real voices on a real call. |
| C-16 — the right `app`, first pass | BL-3.1 | **Pending real calls.** The per-app capture (D-93) and Windows' list of apps using the microphone are built; the worker's live report was checked on this PC (2026-11-26: nothing playing, microphone present). |
| C-17 — no sound on disk | BL-3.1 | **Holds** for an hour and a half of hearing (2026-11-26: C-13's three runs, the worker in its test mode hearing both sides of a call). A watch of the whole system drive saw 39,594 files written by everything on the PC while the worker heard; none held sound, and nothing with sound was written in the worker's folder. The worker also writes nothing at all to disk by design, checked end to end by an integration test. Still for the owner: an hour of real hearing (microphone and app sound), which needs Learn on. |
| C-4 again, with the ears working hard | BL-3.1 | **Pending the owner.** The ears are a separate program below normal priority; nothing of theirs runs in the host's listener. |
| C-14 — echo | BL-3.2 | **Pending a real call** with the webcam microphone and speakers. The rule (D-97) is unit-tested both ways round: the echo arriving before and after its `them` line. |
| C-15 — changing device | BL-3.2 | **Pending the owner's headsets.** Re-opening on device loss and the gap report are built (D-98). |
| C-16 — the right `app`, every app | BL-3.2 | **Pending real calls** in Teams, Zoom, WhatsApp and a browser. |
| C-6 — a long wait still wakes Claude; the safety-net tick | BL-5.1 | **Holds** (2026-11-26, in a Claude Code session in the IDE extension). A background command that ended two hours after it started (06:18 to 08:18) woke Claude 6 s later, after Claude's turn had ended; an earlier one of 70 minutes did the same. The loop feature's slow tick, set every 30 minutes, fired on time four times in those two hours (06:43, 07:13, 07:43, 08:13), each time with Claude idle — the safety net works. The body's side — `away wait` blocking until a job is due or the session ends, and every `ended` value — is covered by an integration test through the real command. |
| C-5 — after a usage-limit pause, a new `away wait` wakes Claude | BL-5.2 | **Pending the owner** (it needs a real usage-limit pause). The body's side: a job missed during the pause runs once (D-110), and a run left idle is closed as `interrupted` (E18). |
| C-9 — what stops working while Stopped | BL-1.2 | **Partly done** (2026-11-26). While Stopped every key and click sent by a program is dropped. On this PC no password manager, remote-control tool, macro tool or key remapper is installed. What could be touched: Windows' on-screen keyboard (it sends keys as a program does, so it stops working while Stopped), and the touch keyboard, emoji panel and voice typing (their host is running here), which type through Windows' text service and may not be touched. **A real Stopped (2026-11-26 14:49, the owner's Esc × 3):** a program's window with a text box in front, each way a program can put input in was tried. Dropped: keys sent as input (`SendKeys`, which most tools and the on-screen keyboard use) and keys by the older key call — nothing was typed. Not dropped, because they are not input at all: characters posted straight to a window, text set straight into a box (as some form fillers do), and the pointer put somewhere by the call that sets its position (it moves; it cannot click). A program's click on a button: dropped too. The control, the same checks once the owner re-armed (15:18): the keys typed and the click landed. So while Stopped no program can press a key or a button; one can still change a window's contents directly or move the pointer, as it always could. Still for the owner, by hand: the touch keyboard, the emoji panel and voice typing while Stopped. |
| C-18 — a clean PC | BL-6.1 | **Pending the owner** (it needs a Windows account or a virtual machine that has never had eyesNhands, and three admin prompts): the clean-PC check script (see the README) installs, updates and uninstalls there and checks each step. Done on this PC (2026-11-26): the build's scan finds nothing in the installer that names this PC, its screens or the owner; the installer file runs through its launcher (the owner's part into throwaway folders, install then uninstall, both exit 0, the PATH left exactly as it was); and the body's programs run from the unpacked folder on the .NET they carry — `body status`, a host answering `1.0.0` that read both screens at start, and the speed test on the graphics chip (Vulkan) and on the processor alone. **The admin part for real, on this PC** (2026-11-26, the owner approving the prompt): the first run put the body in place, fetched the large model, timed it on call-sized pieces (too slow here), fetched and kept the small one (3.9× as fast as speech, on the graphics chip) and started the host — but Claude Code's part stopped at "Access to the path is denied", because Claude Code was reading its settings as setup replaced them (D-131), and the window stopped following the rest. Fixed, and run again (the update path): done within seconds, the model kept, no file left locked, the settings given the three allow rules and the start hook with the owner's other 348 rules and settings untouched, the skill left as it was, the sign-in task running, and the host started again, answering `1.0.0` with both screens read. Still to do with the owner: the clean account or virtual machine, and the regression demos on this PC (BL-1.2, BL-2.1, BL-3.1). |

## Where the checkpoint gates stand (2026-11-26)

The gates in the backlog need the owner's sign-off; none is ticked here. For every epic, 1 to 6:

- **Built, with its named unit and integration tests:** every item. The whole suite is green: 361 unit
  and 94 integration tests from the repo root.
- **On-PC build checks done since the install:** C-1 (aim), C-12 (difficult windows, DisplayLink),
  C-3 (the freeze with a real Esc × 3) and C-9 (what a real Stopped drops), and C-11 for the IDE.
- **Not yet done:** the on-PC checks the owner runs and watches (each item's demo), and the build
  checks above that are pending the owner or an unlocked PC. eyesNhands is now installed on this PC
  for real (2026-11-26, the owner approving the admin prompt; see C-18 and D-131).
- **Contract docs:** one change since Gate 3, D-67 (the `look` answer's `blank` field), dated in 04 and
  waiting for the owner's approval at the Epic 1 checkpoint. No other verb, status word or name changed.
  *Added 2026-12-01:* D-137 (routines, asked for by the owner) changes `begin`, `job list`, `job runs`,
  two names and the menu's wording, all dated in 04; built as BL-7.1 and BL-7.2 (Epic 7) with 19 unit
  and 2 integration tests more (357 and 92 in all, green).
- **A design decision changed by a build check:** D-130 (the ears worker at normal priority, where D-48
  said lower), waiting for the owner's approval.
- **Human sign-off:** pending, for all six epics.
