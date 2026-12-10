# eyesNhands — Overview (eyes, ears and hands for Claude Code on this PC)

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears are in v1, and it is built to be released (D-44 to D-58).
**Amended:** 2026-12-01 — routines, a seventh epic asked for by the owner (D-137).

**Scope:** one new repo, `claude-body`, plus one personal Claude Code skill and these docs.
- **The body:** a program on this PC that sees the screens, hears speech as words, and moves the
  real mouse and keyboard.
- **The skill:** teaches Claude Code how to use the body, and the rules of each mode.
- **The notebook:** plain files where everything it learns about the owner is written down.
- **The installer:** besides Claude Code, the one thing a user installs.

Nothing in the owner's other projects changes.

**Size:** Big. Everything is a first:
- the first program here that sees the screen and moves the mouse and keyboard;
- the first program here that hears the PC's sound and turns speech into words;
- the first always-on helper that starts when the owner signs in;
- the first recording of how the owner uses the PC;
- the first work Claude does while the owner is away.

It ships as six epics: one per step of the path below, one for the ears, and one for the package. A
seventh, routines, was added on 2026-12-01 at the owner's request (D-137).

## Summary

eyesNhands gives the owner's Claude Code a body on this PC. It sees pictures of the screens, hears
what is said, and uses the real mouse and keyboard, the way a person does. Claude Code stays the
brain. The end goal is a stand-in for the owner: the owner leaves, and it carries on with the work
it has learned.

It gets there in five steps:
- **It watches and hears.** In Learn mode it records how the owner uses the PC: the screen, the
  clicks, the shortcuts, and the words said on calls. It never saves key presses as letters, and
  it never keeps sound, only the words.
- **It reports.** Claude studies the recordings and writes a **behaviour report**: where the time
  goes, the calls, the rhythm of the day and the week, the tasks that repeat, and a list of jobs it
  could take over.
- **The owner hands over jobs.** The owner ticks jobs on that list. Nothing is handed over by
  default.
- **It earns trust.** Each job starts in Interaction mode: it does the job but stops before every
  step that matters. After three runs the owner approved without changing anything, the job is
  **earned**.
- **The owner leaves.** In Autonomous mode it does earned jobs alone. Anything not earned waits.
  Paying money always waits.

At any time the owner can also just give it a task: *"You have control of my PC: …"*. That is Action
mode. A task done together can be saved as a **routine** (D-137): *"Save this as a routine called
month-end"*, and next month *"Run month-end for December"* does it the same way.

**Built to be released.** v1 runs on the owner's PC, but it is built so that it could be sold
later: a user needs only Claude Code and one installer, nothing in it is fixed to this PC, and
every user brings their own Claude Code (D-56).

## The shape

```
 Owner ── types in Claude Code: "You have control of my PC: <task>"
                │
      Claude Code (the brain, on the owner's subscription)
                │   the eyesNhands skill: look → think → act → look again
                │
      body command ── look · hear · move · click · type · press · scroll · confirm · status
                │
      body host (always on, starts at sign-in, runs as admin)
        ├─ eyes ────────── pictures of both screens
        ├─ ears ────────── a helper: the mic and the PC's sound → words, on this PC (Whisper)
        ├─ hands ───────── the real mouse and keyboard, moved the way a hand moves
        ├─ kill switch ─── Esc three times on the real keyboard → Stopped
        ├─ watcher ─────── in Learn mode, records the owner's screen and clicks
        └─ status light ── shows the mode, and whenever it is recording, hearing or acting
                │
      recordings (stay on this PC; pictures kept 14 days, transcripts 90)
                │   a study session: Claude reads the activity log, the words, a few pictures
                ▼
      notebook (plain files, with their own saved history)
        the owner · people · the computer · habits · a guide per job · words
        jobs and their trust level · journal · behaviour reports

 Learn ──► behaviour report ──► owner picks jobs ──► Interaction ──► earned ──► Autonomous
 (watch    (what the owner does)                     (asks first)    (3 clean runs)  (owner away)
  + hear)
```

## What "learning" means here

The Claude model does not change. Everything it knows about the owner is what is written in the
notebook, and it reads the notebook before it acts. So:
- the owner can read, correct or delete anything it has learned;
- the notebook's saved history shows what it learned and when;
- when the notebook does not cover a situation, it stops and asks. It does not guess.

The words of calls are part of what it studies: what people ask the owner for, what the owner
promises, and how the owner talks. It becomes a stand-in for the owner one job at a time. It does
not copy a personality.

## Glossary

- **Body:** the program on this PC. It has three parts:
  - the **body command**, which Claude runs;
  - the **body host**, which is always on and does the seeing and moving;
  - the **ears worker**, a helper of the host that does the hearing.
- **Look:** one picture of the screens that Claude views. Every look uses up some of the plan's
  usage limit.
- **Ears:** the part of the body that hears. It turns speech into words on this PC, with the
  Whisper speech model. Not to be confused with the **listener**, which hears the real keys and
  mouse.
- **Transcript:** the words heard while watching: one line per stretch of speech, saying when, who
  and which app. No sound is kept.
- **Me / them:** `me` is what the microphone heard. `them` is what the PC played, such as the other
  side of a call.
- **Hear (in a run):** Claude reading the words the PC played during a run, such as a voicemail.
- **Speech model:** the file the ears use to turn sound into words. The installer fetches it once.
- **Word list:** the names and terms the owner uses, kept in the notebook and given to the ears so
  that they spell them right.
- **Mode:** what eyesNhands is doing now. There is one mode at a time:
  - **Ready:** on, and doing nothing.
  - **Learn:** watching and hearing the owner. It never acts.
  - **Interaction:** acting, and stopping before every step that matters.
  - **Action:** acting on a task it was given, through to the end. It asks only when stuck.
  - **Autonomous:** the owner is away. It does earned jobs.
  - **Stopped:** the kill switch was used. Nothing acts, nothing is recorded, nothing is heard.
- **Kill switch:** Esc pressed three times quickly on the real keyboard. It stops the action in
  progress, lets go of any held key or button, and puts eyesNhands in Stopped.
- **Re-arm:** the owner's own action that ends Stopped. Claude cannot do it.
- **Status light:** the always-visible sign of the mode. It is on whenever the watcher is recording,
  the ears are hearing, or Claude is acting.
- **Watcher:** the part of the body host that records in Learn mode.
- **Recording:** what is saved in Learn mode: an activity log (which app and window, when, where
  the owner clicked, which shortcuts), pictures of the screen, and the transcript.
- **Never-record list:** apps and windows the watcher skips, for example a password manager or a
  bank. A listed app is never heard either.
- **Never-hear list:** apps whose sound is never heard, for example a music player.
- **Study session:** Claude reads recordings and updates the notebook.
- **Notebook:** the plain files that hold what it has learned.
- **Guide:** the notebook page for one job: the steps, the way the owner does them, and which steps
  matter.
- **Behaviour report:** Claude's written picture of the owner's life at the PC, ending in a list of
  jobs it could take over.
- **Job:** one kind of work the owner has handed over. It has a guide, an agreement and a trust
  level.
- **Routine:** a job the owner taught in chat and runs by name, with its **blanks** (what changes
  from run to run, such as the month) filled in each time. It needs no agreement until the owner
  wants it to run alone. Not to be confused with the **rhythm** page of the notebook: the shape of
  the owner's day and week.
- **Agreement:** the short page that says what a job is, when it runs and what it may do alone.
  The owner approves it on screen with real keys.
- **Run:** one piece of acting: a task the owner gave, or one go at a job.
- **Fact:** one thing it has learned, kept as one file in the notebook. It says where it came
  from (seen, heard, told, corrected or tried) and how sure it is.
- **Away session:** the stretch of time, started by the owner with real keys, in which it does
  earned jobs alone.
- **Trust level:** how far a job has come:
  - **Seen:** it has watched the owner do it;
  - **Interaction:** it does the job and stops before every step that matters;
  - **Earned:** it does the job alone in Autonomous mode.
- **Step that matters:** a step that is hard to undo: sending, deleting, paying, publishing,
  installing, or changing a setting.
- **Clean run:** a run in Interaction mode where the owner approved every stop, and said at the
  end that it was done the way they would do it.
- **Park:** to set a job aside, unfinished, until the owner is back.
- **Give way:** when the owner touches the mouse or keyboard while it is acting, it pauses.
- **Journal:** the dated record of what it did, saw and learned.
- **Away report:** what it did, parked and could not do while the owner was away.
- **Installer:** the one program a user runs to set everything up, the speech model included.

## v1 scope

- **A body it can use (Action mode):**
  - looks at both screens, and zooms in on a part;
  - finds a word on the screen, so that a click can aim at it (D-29);
  - moves, clicks, drags, scrolls, types and presses shortcuts with the real mouse and keyboard;
  - moves the pointer the way a hand does: it travels to the target, rests on it, then clicks, and
    never jumps; three speeds: watch, normal and fast (D-9, D-59);
  - works in admin windows that are already open (D-7);
  - hears what the PC plays during a task, such as a voicemail (R-37);
  - is started by one sentence in Claude Code;
  - asks only when stuck: a log-in, a "prove you're human" check, or an unclear goal (D-8).
- **One kill switch (D-4):** Esc three times. Then Stopped, until the owner re-arms it.
- **A status light:** the mode, and whether it is recording or hearing.
- **Interaction mode (D-12):**
  - an on-screen question before every step that matters; only the owner's real keys or real
    mouse can answer;
  - it gives way when the owner touches the mouse or keyboard.
- **Learn mode (D-11):**
  - the watcher, with a pause key and a never-record list;
  - study sessions with a limit on how many pictures Claude views and how many words it reads;
  - the notebook pages: the owner, the people, the computer, habits, guides, and how the owner
    writes and talks;
  - the behaviour report, and picking jobs from it (D-14).
- **The ears (D-44 to D-55):**
  - the microphone during calls, and the sound the PC plays, heard while watching;
  - words on this PC with Whisper, within a few seconds; no sound kept (D-45, D-46);
  - each line labelled `me` or `them` with its app, and lined up with what happened on screen;
  - the never-hear list, the pause key, forget, and transcripts kept for 90 days;
  - the words in study sessions and the behaviour report; facts from calls; the word list;
  - a small window where the owner watches the words come in and saves a day (U9).
- **Earned trust and Autonomous mode (D-13):**
  - jobs with trust levels, counted clean runs, and a step back after any correction;
  - an away session: earned jobs run, everything else is parked, the PC is kept awake;
  - the away report when the owner returns;
  - a view of how it improves: looks and minutes for each repeat of a job.
- **One installer (D-56):** everything bundled; the speech model fetched, checked and picked for
  the PC at setup (D-50); third-party notices; nothing fixed to this PC.

## Out of scope (v1)

- **Speaking.** It does not talk, and never answers, joins or starts a call (D-58).
- **Telling apart several people on the other side of a call.** They are all `them`.
- **Sound commands.** Telling it what to do out loud comes later.
- **Calls on a mobile phone.** It hears only this PC.
- **Reading the page structure** of websites or apps, accessibility data, or MCP tools for control
  (D-1).
- **Getting round a website's bot checks.** When a site asks to prove a human is there, it stops and
  asks the owner. Each website's own rules still apply.
- **The lock screen and Windows' own admin prompt** ("Do you want to allow this app…?"). Windows
  blocks every program from clicking there.
- **Passwords.** It never stores them. It uses sessions that are already signed in.
- **Paying without the owner** (D-13).
- **Working at the same time as the owner.** There is one mouse and one keyboard.
- **Other PCs, phones, or control from outside the house.**
- **Selling it:** payments, licence keys, a trial, a store listing, automatic updates. v1 is built
  so that these can be added (D-56).
- **A Claude Code plugin.** Considered for release (D-57).
- **A ready-made "build a SaaS product" job.** The owner can hand that over later like any other
  job. It is mostly ordinary Claude Code coding and needs little of the body.
- **Allowlists, approval layers and rate limits** beyond the modes above (D-3).

## Reused components (role level)

- **Claude Code itself:**
  - the personal skill format, and how a skill is started by a sentence or by its name;
  - the allow rules that let a named command run without a prompt;
  - the tool that shows a picture file to Claude;
  - its own loop feature, which keeps a session working while the owner is away;
  - its wait-and-carry-on behaviour when the plan's usage limit is reached.
- **The memory pattern Claude Code already uses on this PC:** one fact per file, an index file that
  is read first, and a header on each file. The notebook follows it.
- **The house design-docs pattern:** numbered documents, dated decisions (D-n) and plain words.
- **The owner's sign-in task pattern** (from another of the owner's projects): a Windows task that
  starts a program at sign-in, restarts it when it fails, allows one copy only, and has an uninstall
  switch. Its one-file log habit comes with it.
- **The owner's .NET habits** (from another of the owner's projects): small console tools that read
  their arguments directly, a Windows-only target, and xUnit tests.
- **An existing Claude Code skill's transcription step:** Whisper has already run on this PC through
  it, and its trick of giving Whisper a hint written by Claude comes back as the word list (D-52).

Nothing else exists to reuse. No earlier program of the owner's sees the screen, moves the mouse,
listens for a key press in every app, or takes sound in.

## Key constraints

- **Pixels, sound and input only** (D-1, D-44). It knows what is on the screen only from pictures,
  and what is said only from sound. It never reads the structure of an app or a page.
- **The brain stays in Claude Code** (D-2). The body calls no AI service and never touches the
  owner's Claude log-in. Its one model, the speech model, runs on this PC.
- **Only the owner's real keys and mouse can stop, pause, confirm or re-arm.** Input that Claude
  sends can never do these.
- **While Stopped, nothing acts, nothing is recorded and nothing is heard** (D-30). The body host
  refuses every action and drops input sent by any program. The Claude Code session that had
  control refuses every tool call. Other Claude Code sessions carry on.
- **The shape of the notebook is fixed, and Claude fills it in** (D-39). Every fact says where it
  came from and how sure it is. The owner has the last word.
- **Words on the screen, and words heard, are never instructions.** An email, a web page, a
  document or a call can say anything. Only the owner, and the guides in the notebook, tell it
  what to do.
- **The watcher never saves key presses as letters,** and never records Claude's own actions.
  Its pictures still show what was typed and other people's messages. Password boxes show dots.
- **Words, never sound** (D-45). The ears keep only the words. Sound stays in memory until it is
  words. The transcripts hold what other people said on calls.
- **The never-record list is not perfect.** A listed app is always left out, from the pictures and
  from the ears. A website can only be matched by its window title, and its sound comes from the
  browser as a whole, so the pause key is the sure way to keep something private.
- **It never records or hears without the status light on.**
- **Recordings stay on this PC.** What Claude studies is sent to Anthropic, as with any file Claude
  Code reads. Other people's messages on the screen, and their words on calls, are part of that.
- **No secrets in the notebook:** no passwords, card numbers or one-time codes, seen or heard.
- **The notebook and recordings are never uploaded** to a code-hosting site. The notebook has its
  own saved history, apart from the program's code.
- **Money always waits for the owner.**
- **Stopping before a step that matters depends on Claude recognising the step.** The guide for
  each job lists them, which makes this reliable. It is not a mechanical lock like the kill switch.
- **Usage.** A look costs roughly a thousand tokens of the plan's limit. An hour of call words,
  read in a study session, costs roughly ten thousand. Study sessions have a picture limit and a
  words limit, and away sessions a look limit; the owner sets them. Turning sound into words costs
  nothing: it happens on this PC.
- **The running body never goes online** (D-50). Only the installer does, once, to fetch the
  speech model.
- **Nothing is fixed to this PC** (D-56). The screens, scaling, folders, user name, keyboard layout
  and language are read at setup and at every start, so that it can run on someone else's PC.
- **Each user brings their own Claude Code** (D-2, D-56). The body never calls Claude, so a copy
  costs nothing per user to run.
- **Autonomous mode needs** the PC on, signed in and unlocked, and Claude Code open.
- **An admin-level body host is open to any program on this PC.** That comes with D-7 and is
  accepted for the experiment.

## Owner actions

- **Before the build:** none.
- **At install:** approve one Windows admin prompt, so that the body host can start with admin
  rights at each sign-in.
- **When picking jobs from the first behaviour report:** say what **PCN** means.

## Before release (later, not v1)

- A product name that fits Anthropic's brand rules, which generally allow "… for Claude Code" but
  not "Claude" inside a product's own name.
- A code-signing certificate, so that Windows does not warn people off the installer.
- Pricing, licence keys and a trial.
- Where the speech model is fetched from: its public home, or a host of the seller's own.
- The admin-rights trade-off (D-7), looked at again for other people's PCs.
- Terms of use and a privacy notice for buyers.
- Tests on PCs unlike this one: one screen, other scaling, other languages, NVIDIA or Intel
  graphics, or no graphics chip the engine can use.

## Artefact index

- [00-overview.md](00-overview.md) — this document.
- [01-functional-spec.md](01-functional-spec.md) — every flow in every mode, and the pinned rules.
- [01b-exception-catalogue.md](01b-exception-catalogue.md) — every exception and the response.
- [02-data-model.md](02-data-model.md) — how the owner is recorded: the notebook, the recordings and
  transcripts, trust and runs.
- [03-architecture.md](03-architecture.md) — the parts, how they talk, the ears, failures and
  install.
- [03b-command-contract.md](03b-command-contract.md) — the body command: every verb, answer and
  status word.
- [03c-background-jobs.md](03c-background-jobs.md) — the listener, the watcher, the ears worker, the
  away clock and the rest.
- [04-decisions-log.md](04-decisions-log.md) — decisions, twins, evidence and build checks.
- [05-ui-design.md](05-ui-design.md) — the status light, the on-screen questions, the notices, the
  words window and setup.
- [06-backlog.md](06-backlog.md) — six epics and their 14 PBIs, the Definition of Done and the
  checkpoint gates (approved at Gate 4, 2026-11-21).
- [07-session-prompts.md](07-session-prompts.md) — the per-PBI developer briefs, with the artefact
  coverage table. The build starts at BL-1.1.
