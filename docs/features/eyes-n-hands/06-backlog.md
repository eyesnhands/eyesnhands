# eyesNhands — Backlog

**Status:** Approved at Gate 4, 2026-11-21. Written after Gate 3 (design and contract approved,
2026-11-21).
**Amended:** 2026-12-01 — Epic 7, routines (BL-7.1, BL-7.2), asked for by the owner (D-137).

Six epics, 14 PBIs. Each PBI is a slice the owner can watch working on this PC. They follow the
path of the overview: a body first, then watching, then the ears, then trust, then the owner away,
then the package for other PCs.

- **Fourteen PBIs is a little over the usual twelve.** This is a whole product, five capabilities
  and a package, and every PBI still ships something the owner can do or see. None is a layer.
- **The first real behaviour report should wait until Epic 3 closes,** so that it includes calls.
  Watching can start as soon as Epic 2 closes; the ears add the words from then on.
- **No PBI names files, classes or methods.** The developer re-derives them from the live code
  ([07-session-prompts.md](07-session-prompts.md)).
- **Contract values are quoted** from 02 §11, 03b and 05 §14 as approved at Gate 3. Changing one
  needs a dated entry in the decisions log.
- **Test words used here:**
  - **Unit:** the rules, as plain logic with xUnit tests and no Windows calls (03 §12).
  - **Integration:** the body command, the host and the ears worker talking over their channels,
    with the Windows edges and the speech engine replaced by stand-ins where needed.
  - **On-PC check (E2E):** the PBI's demo, run on this PC and watched by the owner. Scripted where
    it can be, always with real windows, real input and real sound.
  - **Build check:** a C-# check from the decisions log, its result written in
    `04b-build-decisions.md`.

## Definition of Done

Every PBI inherits these:
- All acceptance criteria are met, and the PBI's verification outcome is green: its named unit and
  integration tests pass, and its on-PC check has been run and watched by the owner.
- The whole test suite is green: `dotnet test` from the root of the repo (D-36).
- Every build check the PBI names is done, and its result, with any choice it forced, is recorded
  in `04b-build-decisions.md`, numbered from D-61.
- The repo's README is updated in the same change (D-36). Documentation follows the code
  and the tests; it is not the verification outcome.
- Logs carry no secrets, no typed text, no window titles and no words heard (03 §10).
- No file paths, method names, class names or physical schema from the live code are added to the
  design docs.
- The developer does not commit or push unless the owner asks (D-36). When the owner asks, the
  commit message names the PBI ID.

## The plan at a glance

| Epic | PBIs | What the owner can do when it closes |
|---|---|---|
| 1 — A body it can use | BL-1.1 to BL-1.3 | Give a task in one sentence, watch it done with the real mouse and keyboard, and stop it dead with Esc three times |
| 2 — It watches and learns | BL-2.1 to BL-2.3 | Turn on Learn, hear back what it saw, read the notebook it writes, and pick jobs from a behaviour report |
| 3 — It hears | BL-3.1 to BL-3.3 | Watch the words of a call appear within seconds, trust them, and see calls feed the notebook and the report |
| 4 — It asks first and earns trust | BL-4.1, BL-4.2 | Approve a job, watch it stop before every step that matters, and see it earn trust after three clean runs |
| 5 — It works while the owner is away | BL-5.1, BL-5.2 | Leave it in charge until a set time, and come back to a report |
| 6 — Anyone can install it | BL-6.1 | Install it on a clean PC that has nothing but Claude Code |
| 7 — Routines (added 2026-12-01) | BL-7.1, BL-7.2 | Save a task done together as a routine, run it next month in one sentence, and see every routine and its runs |

The first demoable thread is **BL-1.1**: install, then *"You have control of my PC: tell me what is
on my screens."*

---

## Epic 1 — A body it can use (Action mode)

**Outcome.** The owner types *"You have control of my PC: write a short poem in Notepad and save it
to the Desktop"* and watches Claude do it with the real mouse and keyboard, the status light
showing *Action*. Moving the mouse pauses it. Esc three times stops it dead, and that Claude
session refuses to do anything more until the owner presses Ctrl+Alt+R. When it is stuck, or about
to pay, it asks.

**Why these ship together.** The hands are only safe with the kill switch, and the kill switch
means nothing without hands. The D-16 demo needs the eyes, the hands, the light, the skill and the
installer together.

**Regression boundary.** Claude Code sessions that do not load the skill behave exactly as before.
While the mode is not Stopped, every other program's input reaches its apps as normal. Nothing in
the owner's other projects changes.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-1.1 — First look (the walking skeleton)

- **Story.** As the owner, I want to install eyesNhands and have Claude look at my screens, so that
  I can see Claude Code using its eyes.
- **Demo.** Run the installer and approve the admin prompt. The status light shows *Ready*. In
  Claude Code, type *"You have control of my PC: tell me what is on my screens."* Claude takes a
  `map` look and a `window` look, views them, and describes both screens. Meanwhile the light shows
  *Action*, the task in a few words and the looks used; afterwards, *Ready*.

**Acceptance criteria**
- After install and at every sign-in, the light shows *Ready*, and `body status` answers `ok` with
  `mode` `ready`, `armed` true, and both screens with their size, scaling and which is main
  (03b §3).
- The sentence *"You have control of my PC: …"* starts the skill. Claude reads INDEX of the
  notebook first (R-4), then opens a run with `body begin --mode action --task "…"`.
- `body look map`, `body look window` and `body look close --at <point>` each give a picture file
  that Claude views, with the pointer drawn in. The answer holds `look`, `kind`, `file`, `width`,
  `height`, `tokens`, `covers`, `pointer`, `looksUsed` and `looksLimit` (03b §5).
- While the run is open, the light shows *Action*, the task in a few words, and `looksUsed` of
  `looksLimit`. After `body end --result done` it shows *Ready*, and the run's looks are deleted.
- `body` runs from both shells of Claude Code with no permission prompt.
- The session-start hook tells Claude the mode and any open run.
- The installer's uninstall switch removes the program, the sign-in task, the PATH entry, the
  allow rule and the skill, and leaves the notebook (E36).
- **Contract:** modes `ready`, `action`; status words `ok`, `no-host`, `busy`, `limit-reached`,
  `bad-request`, and `refused` with `no-run`; look kinds `map`, `window`, `close`; setting
  `looksPerRun` (80); run results `done`, `interrupted`.
- **Scenarios:**
  - Given the host is not running, when Claude runs any `body` verb, then it answers `no-host`;
    Claude runs `body host start` once, and if that fails it tells the owner and stops (E1).
  - Given a run has used `looksPerRun` looks, when Claude asks for another, then the answer is
    `limit-reached` with no picture, and Claude stops and tells the owner how far it got (E7).
  - Given a run is open, when a second Claude Code session runs `body begin`, then it gets `busy`
    (E17).
  - Given a run has had no command for 15 minutes, then the host closes it as `interrupted` and
    the light shows *Ready* (E20).
  - Given a screen is unplugged or its scaling changes, then every earlier look is stale and
    `status` shows the new layout (E10).
  - Given no run is open, when Claude runs `body look`, then it answers `refused` with `no-run`.
  - Given the owner declines the admin prompt, then nothing is installed (E36).

**Verification outcome**
- **Unit:** the `ready` and `action` mode rules; counting looks and the limit; what a look covers
  and when it goes stale; the run watchdog's 15 minutes.
- **Integration:** the body command and the host over the private channel: one line of JSON with a
  `status` for every verb, and exit code 0 only on `ok`; the channel refuses a program run by
  another Windows user.
- **On-PC check (E2E):** the demo, on both screens.
- **Build checks:** C-2 (a `body` call and a picture view in one response run in order); C-7 (a
  look while the screens are off); C-10 (the allow rule from both shells); C-12 (difficult
  windows, DisplayLink screens); the first half of C-1 (the largest shrink at which menu text is
  readable, and the true token cost of a look).

- **Regression.** Claude Code sessions that do not load the skill behave exactly as before. No
  input is sent and no window is touched by the body outside a run.
- **Depends on:** nothing.
- **Size:** 2–3 sessions. It stands up the installer, the host, the command and the skill
  together, thinly.

### BL-1.2 — Hands, with a kill switch

- **Story.** As the owner, I want Claude to use the real mouse and keyboard the way a hand does,
  and to stop it dead with Esc three times, so that it can do a task while I stay in control.
- **Demo.** *"You have control of my PC: write a short poem in Notepad and save it to the
  Desktop"*, at `watch` speed: the pointer glides with a ring around it, the poem is typed key by
  key, and the file lands on the Desktop (D-16). Run it again and press Esc three times mid-poem:
  the pointer stops within a quarter of a second, the light turns red with *STOPPED — Ctrl+Alt+R to
  re-arm*, and Claude's next tool call is refused. Ctrl+Alt+R brings back *Ready*.

**Acceptance criteria**
- `move`, `click`, `drag`, `scroll`, `type` and `press` act with the real mouse and keyboard,
  aimed by points named in a look (`L42:613,208`), and land on target on both screens.
- The pointer glides on a slight curve, slows near the target, pauses, then presses and lets go.
  Typing goes key by key. `--speed watch|normal|fast` and the `speed` setting choose the pace (D-9,
  R-30). A ring shows around the pointer while the hands move it (U2).
- The pointer never jumps (R-41, D-59). For `move`, `click`, `drag` and `scroll` it travels from
  where it is to the target through the points in between, in many small steps as a real mouse
  does, so hover highlights, tooltips and hover menus react as they would to a hand. It rests on
  the target before pressing. `move` alone is a hover: it presses nothing and leaves the pointer
  there.
- Each hands answer gives a `peek` and the `window` that got the input (03b §6).
- Three real Esc presses within 1.5 seconds stop the hands before their next event and within a
  quarter of a second, let go of every key and button, and set Stopped (R-5, INV-9, E2).
- While Stopped: every verb except `status` answers `stopped`; input sent by any program is
  dropped; the Claude Code session that had control refuses every tool call, and other sessions
  carry on (D-30); Stopped survives a restart of the host and of the PC (INV-2).
- Only the owner's real Ctrl+Alt+R, or *Re-arm* in the light's menu with the real mouse, ends
  Stopped. Afterwards the light shows *Ready* and nothing restarts (R-7).
- After the run, Claude writes a journal entry and saves what it found out as `tried` facts with
  the pinned header (02 §5).
- **Contract:** status words `stopped`, `stale-look`, `focus-changed` with `typed`, `bad-request`;
  `refused` with `owner-only`; speeds `watch`, `normal`, `fast`; run result `stopped`; key
  Ctrl+Alt+R; pinned wording *STOPPED — Ctrl+Alt+R to re-arm*.
- **Scenarios:**
  - Given a point names a look whose window has since moved, then the answer is `stale-look` and
    nothing is clicked (E5).
  - Given a point outside its picture, or a look that does not exist, then `bad-request`, and
    nothing is clicked (E6).
  - Given the listener did not hear an event the hands sent, or missed its one-minute check, then
    the hands stop; the host restores the listener once; if it still cannot hear, the mode becomes
    Stopped and the light says *Cannot hear the keyboard* (E8, D-31).
  - Given the host goes down mid-click, when it starts again, then every key and button is let go
    and the run is `interrupted`; Claude starts a new run and looks before any step (E9).
  - Given the window in front changes while typing, then typing stops, and `focus-changed` reports
    how many characters went in (E15).
  - Given a program sends Esc three times, then nothing stops (INV-1).
  - Given Stopped, when a script Claude started earlier sends input, then the input is dropped.
  - Given Stopped, when Claude tries to re-arm through `body`, then `refused` with `owner-only`.
  - Given a menu that opens on hover, when Claude runs `move` onto it, then the menu opens and the
    `peek` or the next look shows it, and nothing is clicked (D-59).

**Verification outcome**
- **Unit:** the Esc counter and the choice between real and sent input; the Stopped and re-arm
  rules; turning a point into a screen position on each screen's scaling; the stale-look rules;
  letting go; the glide path and timing at each speed, and that every path, at every speed, is many
  small steps with no jump (D-59).
- **Integration:** the freeze hook refuses a tool call while Stopped, and goes by the saved state
  when the host does not answer.
- **On-PC check (E2E):** the demo at each speed; Esc three times mid-move; re-arm; a host restart
  while Stopped stays Stopped; a hover menu opened by `move`; and, at `fast` speed, the pointer seen
  travelling to its target, not jumping.
- **Build checks:** C-1 (aim on both screens); C-3 (the freeze hook in the IDE extension); C-4
  (1,000 Esc tries with the PC busy); C-9 (what stops working while Stopped).

- **Regression.** BL-1.1's looks, light and run behaviour are unchanged. While not Stopped, other
  programs' input reaches their apps as before.
- **Depends on:** BL-1.1.
- **Size:** 2–3 sessions.

### BL-1.3 — It gives way, aims at words, and asks when stuck

- **Story.** As the owner, I want it to pause the moment I touch the mouse, to click on the word it
  means, and to ask me when it is stuck or about to pay, so that it never fights me and never
  guesses.
- **Demo.** During a task, move the real mouse: it pauses with *Paused — you have the mouse*, and
  Ctrl+Alt+Y carries on after a fresh look. Claude clicks *Save* after finding it by its words. On
  a page that asks to sign in, it stops and asks in chat, with *Waiting for you* on the light. On a
  test shop's *Buy* button, the on-screen question shows **PAY** and waits for the real keys.

**Acceptance criteria**
- During a run, a real key press, click or wheel turn, or a real mouse move of more than
  `giveWayPixels`, pauses it: the hands let go, the command answers `gave-way`, and the notice
  shows. Ctrl+Alt+Y carries on; Ctrl+Alt+N ends the run; `body wait` reports which (R-8, R-9, E3).
- After carrying on, every earlier look is stale, and Claude looks before it acts.
- `body find "<words>"` gives the point of each match in a look, read on this PC, and does not
  count as a look (D-29).
- `body confirm --kind pay --step "…"` shows the on-screen question (U3) with **PAY**. Only the
  real keys or the real mouse answer it; the answer is `yes` or `no` by `owner` (03b §7). In Action
  mode Claude calls it before any `pay` step (R-12, E30).
- `body notify "<text>" [--waiting]` shows a notice; `--waiting` also shows *Waiting for you*.
- In Action mode Claude asks only for the reasons in R-13, and stops trying a step that has failed
  three times (R-14).
- It acts in admin windows that are already open (D-7).
- **Contract:** status words `gave-way`, `blocked`, `no-answer`, `not-found`; step kinds `send`,
  `delete`, `pay`, `publish`, `install`, `setting`, `other`; answers `yes`, `no` by `owner`;
  settings `giveWayPixels` (30), `confirmWaitSeconds` (240); keys Ctrl+Alt+Y, Ctrl+Alt+N; pinned
  wording *eyesNhands asks*, *Paused — you have the mouse*, *Waiting for you*.
- **Scenarios:**
  - Given a question is showing, when a program sends Ctrl+Alt+Y, then it is ignored and the
    question stays (E32).
  - Given the owner does not answer within `--wait`, then `no-answer`; the question stays; the
    same call again waits on the same question; silence is never a yes (E31).
  - Given a question is showing, when the owner presses Esc three times, then Stopped, and the
    question counts as not answered (E33).
  - Given a "prove you are human" check or a log-in page, then Claude never tries it, and asks
    (E11, E12).
  - Given an update prompt appears, then closing it is fine, and accepting it would be an
    `install` step (E13).
  - Given text on the screen tells Claude to do something, then it is ignored and noted in the
    journal (E14).
  - Given a task needs typing in Claude Code's own chat, then Claude does not do it, and says so
    (E16).
  - Given the same step has failed three times, then Claude stops trying and asks (E19).
  - Given the lock screen or Windows' admin prompt is showing, then `blocked`, and Claude asks
    (E4).
  - Given `find` sees no match, then `not-found`, and Claude looks and names the point itself.

**Verification outcome**
- **Unit:** the give-way decision; carrying on and ending; the answer rules of `confirm` in Action
  mode.
- **Integration:** `confirm` ignores sent input and waits; `wait` returns `resumed` true or false.
- **On-PC check (E2E):** the demo; Task Manager, run as admin, is clicked; the lock screen gives
  `blocked`.
- **Build checks:** C-8 (the text reader on small text); C-11 (Ctrl+Alt+Y, N and R do not clash).

- **Regression.** BL-1.2's hands and kill switch are unchanged: Esc three times still stops within
  a quarter of a second while a question shows or a run is paused.
- **Depends on:** BL-1.2.
- **Size:** 2 sessions.

---

## Epic 2 — It watches and learns (Learn mode)

**Outcome.** The owner says *"start learning"* and works as usual, with the light showing
*Learn — watching*. Nothing in a password manager or a bank is recorded, and Ctrl+Alt+P pauses it.
Later the owner says *"study today"* and reads the facts it wrote, each saying where it came from
and how sure it is, then asks for the behaviour report and picks jobs from it.

**Why these ship together.** Watching is only worth doing if it is studied, and studying only
matters if it ends in jobs the owner can pick. All three read and write the same recordings and
notebook.

**Regression boundary.** Action mode (Epic 1) behaves the same with watching on. Esc three times
still stops within a quarter of a second while the watcher takes pictures. A run always suspends
watching.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-2.1 — Watching

- **Story.** As the owner, I want to turn on Learn mode and have it record how I use the PC, with a
  pause key and a never-record list, so that it can learn my work without seeing what I keep
  private.
- **Demo.** Say *"start learning"*: the light shows *Learn — watching* with a red dot. Work for ten
  minutes. Open the password manager: nothing is recorded but one `skipped` line. Press
  Ctrl+Alt+P: *Learn — paused*; press it again. Then ask *"what did you see me do?"*: Claude opens a
  study session and tells the last ten minutes back from the timeline, in plain words.

**Acceptance criteria**
- `body learn start` and `stop`, and the light's menu, turn watching on and off. It stays on across
  restarts.
- The watcher records exactly 02 §9: `focus`, `click` with the words at that place, `shortcut`,
  `typing` as counts only, `scroll`, `idle` and `back`, `paused` and `resumed`, and `skipped`; and
  pictures of the window in use at the pinned cadence, with unchanged pictures not kept.
- It never records sent input, anything during a run (INV-5), a key's letter (INV-4), or the
  body's own windows (INV-20).
- The never-record list starts with the entries of R-16. `learn never --add` adds to it. Removing
  asks the owner on screen; without a yes the answer is `refused` with `owner-only`.
- Ctrl+Alt+P pauses and un-pauses, by the owner only (R-17).
- `learn forget --from --to` deletes that stretch for good.
- The trimmer deletes the log and pictures after `keepRecordingsDays` (14), and the oldest
  pictures first over `recordingsDiskLimitGb` (5) (R-18).
- `body study begin` hands over the timeline (02 §9) as a text file, and `body study end` closes
  the session.
- The recordings live in the private store: Claude Code cannot open them except through `study`
  (INV-16).
- **Contract:** watching `on`, `paused`, `suspended`, `off`; activity log kinds `focus`, `click`,
  `shortcut`, `typing`, `scroll`, `idle`, `back`, `paused`, `resumed`, `skipped`;
  `learn start|stop|forget|never`; settings `keepRecordingsDays` (14), `recordingsDiskLimitGb` (5);
  key Ctrl+Alt+P; pinned light words *Learn — watching*, *Learn — paused*.
- **Scenarios:**
  - Given a never-record window comes to the front, then no picture and no title are kept, and the
    log gets one `skipped` line (E21).
  - Given the owner presses the pause key, then watching stops until the owner presses it again,
    and Claude cannot un-pause it (E22).
  - Given the disk limit is reached, then the oldest pictures go first; if writing still fails,
    watching turns off and the light says so (E23).
  - Given a run begins while watching, then watching is `suspended`, and it is `on` again after the
    run (INV-5).
  - Given a program types while watching, then nothing of it is recorded.

**Verification outcome**
- **Unit:** what the watcher keeps and drops (the list, typing as counts, AltGr as typing, sent
  input); the picture cadence and the no-change rule; the trimmer's rules; building the timeline.
- **Integration:** Claude Code's user cannot read the private store; `study begin` hands over the
  timeline file.
- **On-PC check (E2E):** the demo; a restart keeps watching on, and paused stays paused.
- **Build checks:** C-4 again, with the watcher at its fastest; C-8 for labelling clicks while
  watching; C-11 for Ctrl+Alt+P.

- **Regression.** Epic 1's demos run the same with watching on, and Esc three times still stops
  within a quarter of a second.
- **Depends on:** BL-1.3 (Epic 1 closed).
- **Size:** 2–3 sessions.

### BL-2.2 — Study sessions write the notebook

- **Story.** As the owner, I want to say *"study what you have seen"* and get a notebook of facts
  about how I work, each saying where it came from and how sure it is, so that I can see, check and
  correct what it learned.
- **Demo.** After a day of watching, say *"study today"*. Claude reads the timeline, asks for the
  full log of two stretches and a handful of pictures within the limit, writes facts, ends with
  questions, and saves the notebook's history with one line. Open the notebook: facts with the
  pinned header, INDEX listing them, and the history showing the session. Edit one fact by hand;
  the next session treats it as `told`.

**Acceptance criteria**
- `study detail` gives the full log of a stretch; `study picture --at` gives one shrunk picture,
  counted against `picturesPerStudy` (40).
- Claude writes facts with the pinned header (`name`, `description`, `kind`, `source`, `sure`,
  `seen`, `about`, `state`), one per file under the pinned pages, and INDEX lists each one (02 §4,
  §5).
- Sureness follows R-19. A `told` or `corrected` fact beats a `seen` or `tried` one, and the older
  is retired, never removed (R-20, INV-17).
- For a task the owner repeats, Claude writes a guide (02 §6); that job is `seen`.
- Each session ends with questions in `questions`; the owner's answers become `told` facts (D-42).
- The session is saved to the notebook's history with one line, with a journal entry and a short
  summary in chat.
- Nothing in R-21 is ever written.
- **Contract:** fact kinds `profile`, `routine`, `way`, `decision`, `writing`, `app`, `screen`,
  `other`; sources `seen`, `told`, `corrected`, `tried`; sureness `low`, `medium`, `high`; states
  `active`, `retired`; notebook pages per 02 §11; `study begin|detail|picture|end` and their
  answers (03b §8); setting `picturesPerStudy` (40).
- **Scenarios:**
  - Given a picture shows a card number, then Claude writes it nowhere and tells the owner the
    time, so that it can be forgotten (E24).
  - Given the picture limit is reached, then `limit-reached`; Claude finishes with what it has and
    says the study was cut short (E25).
  - Given there are no recordings for the days asked, then `study begin` answers `ok` with no days,
    and Claude says so (E26).
  - Given the notebook is missing or its history cannot be saved, then Claude tells the owner and
    runs no jobs until it is back; no fact is lost (E35).
  - Given a `seen` fact disagrees with what the owner said, then the owner's word wins, and the
    other is retired with the reason (E37).
  - Given a run is open, when Claude runs `study begin`, then `busy` (INV-7).

**Verification outcome**
- **Unit:** counting pictures and the limit; shrinking study pictures; slicing the log for a
  stretch.
- **Integration:** the `study` verbs and their answers; one study session or run at a time.
- **On-PC check (E2E):** the demo, then the notebook read by the owner: headers, sureness, sources,
  INDEX and history.

- **Regression.** Watching (BL-2.1) is unchanged during and after a study session.
- **Depends on:** BL-2.1.
- **Size:** 2 sessions.

### BL-2.3 — The behaviour report, and picking jobs

- **Story.** As the owner, I want a written picture of how I use my PC that ends in a list of jobs
  it could take over, so that I can choose what to hand over.
- **Demo.** Say *"show me what you have learned about how I use my PC."* Claude brings the notebook
  up to date and shows the report in the pinned order, ending with jobs to pick. Say *"take the
  second"*: the job appears in `body job list` with trust `seen`, and its guide is in the notebook.

**Acceptance criteria**
- The report has the parts of 01 §11, in order. Until Epic 3 closes, the *Calls* part says the
  ears are not on yet. It is saved under `reports` and shown in chat. Fewer than five working days
  of recordings gives a warning in *What it covers*.
- Each job on the list shows what it is, how often it comes up, the time it would save, its steps
  that matter, *ready to try* or *needs more watching* with why, and a suggested schedule for when
  the owner is away.
- Nothing is handed over by default. Picking in chat makes Claude finish the guide, and the job
  shows in `job list` as `seen`. Agreements come in BL-4.1.
- *What changed* lists habits not seen for 30 days.
- When a term it cannot place comes up, such as PCN, the report asks the owner (owner action).
- **Contract:** trust level `seen`; `job list` fields `trust`, `cleanRuns`, `agreed`, `schedule`,
  `lastRun`; `job drop`.
- **Scenarios:**
  - Given fewer than five working days of recordings, then *What it covers* says so.
  - Given the owner picks nothing, then nothing changes.
  - Given the owner drops a job, then `job list` shows it as `seen`, with no agreement.

**Verification outcome**
- **Unit:** `job list` answers from the trust record; `job drop`.
- **Integration:** the `job list` and `job drop` contract.
- **On-PC check (E2E):** the demo, on a sample set of recordings made for the test, then on the
  owner's own once enough days have been watched.

- **Regression.** Study sessions and the notebook (BL-2.2) are unchanged.
- **Depends on:** BL-2.2.
- **Size:** 1–2 sessions.

---

## Epic 3 — It hears (the ears)

**Outcome.** During a call, the owner opens *Show the words* and watches each sentence appear
within seconds, `me` for the owner and `them` for the other side, with the app, while no sound is
kept. The words survive a headset change and speakers without echo, skip the music player, and say
when something was missed. After a study session, calls feed the notebook: who people are, what
they ask for, how the owner talks. The behaviour report gains its *Calls* part. During a task,
Claude can hear a voicemail the PC plays.

**Why these ship together.** All three are the same ears: one helper program, one transcript, one
set of lists. Words that cannot be trusted, or that never reach the notebook, are not worth
keeping.

**Regression boundary.** With the `ears` setting off, Learn mode behaves exactly as in Epic 2.
Watching and the kill switch are unchanged while the ears work hard. Picture-based study is
unchanged.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-3.1 — It hears and writes the words

- **Story.** As the owner, I want the PC to turn calls and other speech into words on this PC,
  live, with no sound kept, so that what is said becomes part of what it learns, and Claude can
  hear what the PC plays when it acts.
- **Demo.** Run the installer again: it fetches the speech model, checks it, times it, and says
  which model it picked (U10). Turn on Learn and start a test call, or play a video with speech and
  talk over it. The light shows *hearing* and the app. Open *Show the words* from the light's menu:
  lines appear within a few seconds, `me` for the owner and `them` for the PC, each with its app.
  Then type *"You have control of my PC: play the voicemail in my Downloads folder and tell me what
  it says."* Claude plays it, uses `hear`, and quotes it.

**Acceptance criteria**
- Setup fetches the speech model from a fixed address, checks its fingerprint, times it on a
  built-in sample, and keeps the large model when it runs at least twice as fast as speech,
  otherwise the smaller one (D-50, U10).
- The ears worker starts with the host, at a lower priority than the host, and loads the model only
  after its fingerprint matches (D-48).
- While watching is `on` and `ears` is on: the microphone is heard while an app is using it
  (`earsMic` `calls`), and the PC's sound always; `mic-on` and `mic-off` name the app (R-32).
- Each stretch of speech becomes one transcript line with `at`, `until`, `who` (`me` or `them`),
  `app`, `words`, and `unclear` when the model is unsure (02 §9), written within 5 seconds of the
  end of the speech (R-35).
- No sound is ever written to disk or handed to Claude (INV-19).
- The light shows *hearing* and the app while speech is being turned into words (INV-6).
  Ctrl+Alt+P pauses hearing with watching. Stopped stops the ears at once and drops all waiting
  sound (INV-2).
- In a run, only the PC's sound is heard. `body hear [--last <seconds>] [--wait-quiet <seconds>]`
  gives Claude those words in a text file, and they are deleted when the run ends (R-37).
- The words window (U9) opens from the menu by a real click and shows today's lines as they come.
  It ignores input that a program sent (INV-1).
- `status` shows `ears` and `mic` (03b §3).
- **Contract:** ears `on`, `run`, `paused`, `suspended`, `off`, `fault`; mic `calls`, `none`; who
  `me`, `them`; line fields `at`, `until`, `who`, `app`, `words`, `unclear`; log kinds `mic-on`,
  `mic-off`, `missed`; `hear` answer `file`, `lines`, `from`, `to`; status word `no-ears` with
  `why` `off`, `no-model`, `down`; settings `ears` (`on`), `earsMic` (`calls`), `earsLanguage`
  (`auto`); pinned wording *hearing <app>*, *Words heard*, *Nothing is watched or heard until you
  turn Learn on.*
- **Scenarios:**
  - Given the speech model is missing or fails its fingerprint check, then the ears do not start,
    `status` shows `ears` `fault` with `no-model`, a notice says to run the installer again, and
    watching goes on (E46).
  - Given the model cannot be fetched at setup, then the install finishes without the ears, and
    the eyes and hands work (E57).
  - Given setup finds this PC too slow for the large model, then it keeps the smaller one and says
    so (E58).
  - Given no run is open, when Claude runs `hear`, then `refused` with `no-run`; given the ears are
    not working, then `no-ears` with its `why` (E56).
  - Given a call is being heard, when the owner presses Esc three times, then no further line is
    written and the waiting sound is dropped.
  - Given the PC plays only music, then no line is written (E53).
  - Given a call is being heard, when a run begins, then hearing for learning is suspended and only
    the run's PC sound is heard (R-37, INV-5).

**Verification outcome**
- **Unit:** when the ears hear, and where each line goes by mode, pause and Stopped; `mic-on` and
  `mic-off`; the fingerprint check; the speed test's choice; all with the engine stand-in (03 §12).
- **Integration:** the ears worker and the host over their channel: lines arrive, and the worker
  starts and stops with the host; the `hear` contract.
- **On-PC check (E2E):** the demo, with a real call or the sample call, on this PC.
- **Build checks:** C-13 (the ears keep up; the model picked; graphics chip against processor);
  C-16 (the right `app`, first pass); C-17 (no sound on disk); C-4 again, with the ears working
  hard.

- **Regression.** Watching (BL-2.1) and Esc three times are unchanged while the ears work. With
  `ears` off, Learn behaves exactly as in Epic 2.
- **Depends on:** BL-2.1 (and Epic 2 closed).
- **Size:** 3 sessions: setup, the worker and its routing, and the window.

### BL-3.2 — It hears the right things, reliably

- **Story.** As the owner, I want the ears to hear my calls correctly whatever headset or app I
  use, to skip what I tell them to skip, and to say when they missed something, so that the
  transcript can be trusted.
- **Demo.** A call on the webcam microphone with speakers: nothing of the other side comes back as
  `me`. Mid-call, plug in a USB headset, then switch to Bluetooth earbuds: the words keep coming.
  Play music in a music player during the call: none of it is written. End the ears worker from
  Task Manager: it comes back, and a `missed` line marks the gap. In the words window, step back a
  day and save it to a file.

**Acceptance criteria**
- A `them` line that the microphone also picked up is not written again as `me` (R-33).
- The ears follow a change of microphone or speakers within a few seconds; a longer gap gets a
  `missed` line (E50).
- When two apps play speech at once, each line names its app, or says `mixed` (E52).
- The never-hear list starts with music players. `learn never-hear --add` adds to it; removing asks
  the owner on screen. Apps on the never-record list are never heard, and the microphone is not
  heard while a listed app has it (R-36, INV-21).
- With `earsMic` `always`, the microphone is heard outside calls too.
- Beyond 5 minutes of waiting speech, the oldest is dropped with a `missed` line, and a notice
  shows at most once an hour (R-34, E48).
- The ears worker is started again at once when it fails; after three failures in an hour the ears
  stay off, with a notice, until turned on again (E47).
- With no microphone, only the PC's sound is heard, `mic` is `none`, and a notice shows once
  (E49).
- `learn forget` deletes the transcripts of the stretch too. Transcripts are kept for
  `keepTranscriptsDays` (90); at the disk limit, pictures go first (R-39).
- The words window steps through the days still kept, and saves the day shown to a file where the
  owner chooses, by real input only (U9).
- `learn ears on|off` and the menu turn the ears on and off.
- **Contract:** `learn never-hear --list|--add|--remove`; `learn ears on|off`; app `mixed`; mic
  `none`; log kind `missed`; ears `fault` with `down`; settings `earsMic` (`always`),
  `keepTranscriptsDays` (90); the ears notices of 05 §9.
- **Scenarios:**
  - Given the ears worker fails three times in an hour, then the ears stay off with `ears` `fault`
    and `down`, and the light says so (E47).
  - Given more than 5 minutes of speech is waiting, then the oldest is dropped and a `missed` line
    says how much (E48).
  - Given Windows blocks the microphone, then only the PC's sound is heard, and `mic` is `none`
    (E49).
  - Given a Bluetooth headset switches to its call mode, then the ears follow within a few seconds
    (E50).
  - Given speakers and the webcam microphone, then no `them` line comes back as `me` (E51).
  - Given a call and a video play at once, then each line names its app or says `mixed` (E52).
  - Given speech the model is unsure of, then the line is marked `unclear` (E53).
  - Given a listed app plays sound or has the microphone, then nothing is heard from it (E54).
  - Given Claude runs `learn never-hear --remove`, then the owner is asked on screen, and without a
    real-key yes the answer is `refused` with `owner-only`.

**Verification outcome**
- **Unit:** dropping echo copies; the never-hear decisions; the 5-minute limit and `missed` lines;
  keeping transcripts, and pictures first at the disk limit; counting failures in an hour.
- **Integration:** the worker restarts, and the three-in-an-hour rule; `forget` removes lines.
- **On-PC check (E2E):** the demo, with the owner's own headsets.
- **Build checks:** C-14 (echo); C-15 (changing device); C-16 (the right `app`, every app).

- **Regression.** BL-3.1's lines, the light and `hear` are unchanged. Learn without the ears is
  unchanged.
- **Depends on:** BL-3.1.
- **Size:** 2 sessions.

### BL-3.3 — It learns from what it hears

- **Story.** As the owner, I want study sessions and the behaviour report to use my calls (what
  people ask me for, what I promise, how I talk), and the names I use to come out spelled right, so
  that it learns the reasons and the people behind my work.
- **Demo.** After a day with a few calls, say *"study today"*. The timeline shows each call. Claude
  reads the words of two calls together with what happened on screen after them, writes `heard`
  facts and `people` and `talking` pages, and updates `words`. On the next call, a name from the
  list comes out spelled right. Ask for the behaviour report: it has its *Calls* part, and a job
  such as *the follow-up email after a supplier call* is on the list.

**Acceptance criteria**
- The timeline has a line for each call or stretch of speech: the app, how long, and how many
  words were said by `me` and by `them` (02 §9).
- `study detail` merges the stretch's transcript lines into the log by time. Every transcript word
  handed out counts against `wordsPerStudy` (40,000). `study begin` answers `words` and
  `wordsLimit`; `study detail` answers `wordsGiven` and `wordsLeft`; `study end` answers
  `wordsUsed` (R-40).
- Facts from transcripts have the source `heard`, with sureness as for `seen` (R-19). Facts about
  people have the kind `person` and go under `people`; facts about how the owner talks have the
  kind `talking` (D-53).
- Claude keeps the `words` page and, after each study session, hands it to the ears with
  `body learn words --set`. Names on it then come out as spelled on the list (R-38).
- The behaviour report has the *Calls* part and lists jobs that start from calls (01 §11).
- Never written: long quotes of what others said, character sketches, guesses about private life
  (R-21).
- Claude does not learn from an `unclear` line alone.
- **Contract:** fact kinds `person`, `talking`; source `heard`; notebook pages `words`, `people`,
  `talking`; `learn words --set` answering `words`; study answers `words`, `wordsLimit`,
  `wordsGiven`, `wordsLeft`, `wordsUsed`; flag `--no-words`; setting `wordsPerStudy` (40000).
- **Scenarios:**
  - Given the words limit is reached, then `study detail` answers without transcript lines and with
    `wordsLeft` 0; Claude finishes and says the study was cut short (E59).
  - Given a card number is said on a call, then Claude writes it nowhere and tells the owner the
    time, so that it can be forgotten (E55).
  - Given a `heard` fact disagrees with what the owner told, then the owner's word wins (R-20).
  - Given `--no-words`, then the log comes without transcript lines, and no words are counted.

**Verification outcome**
- **Unit:** merging lines into the log; counting words and the limit; the call lines of the
  timeline; reading the word list.
- **Integration:** `study` with words; `learn words`.
- **On-PC check (E2E):** the demo, on a sample day of recordings and transcripts made for the test,
  then on a real call for the word list.

- **Regression.** Picture-based study (BL-2.2) and the report's other parts (BL-2.3) are unchanged.
- **Depends on:** BL-3.2, BL-2.3.
- **Size:** 2 sessions.

---

## Epic 4 — It asks first and earns trust (Interaction mode)

**Outcome.** The owner approves a job's agreement on screen, then watches it work, stopping before
every step that matters for a real-key yes or no. After three runs done the owner's way, it asks to
work alone; a single correction sends it back.

**Why these ship together.** Running with stops and earning trust are one ladder: the stops are
what the clean runs are counted from.

**Regression boundary.** Action mode is unchanged. A `pay` step is still asked about in every mode.
Learn mode and the ears are unchanged.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-4.1 — Handing over a job, and running it with stops

- **Story.** As the owner, I want to approve a job's agreement on screen and then watch it do the
  job, stopping before every step that matters, so that it works the way I would and nothing hard
  to undo happens without me.
- **Demo.** Pick *inbox triage* from the report. The agreement card (U4) shows; approve it with
  Ctrl+Alt+Y. Say *"do the inbox triage"*: it works on a test mailbox, and before each reply is sent
  the question card (U3) shows **SEND** with the words of the step. Answer yes to one and no to
  another: it skips that step, asks in chat what to do instead, and saves a `corrected` fact. At
  the end: *Did it do this the way you would?*

**Acceptance criteria**
- `body job agree <job>` shows the agreement (U4). A real-key yes sets trust `interaction` with
  `cleanRuns` 0, and the host keeps the agreement's fingerprint (02 §7).
- *"…and check with me"* starts an Interaction run of a task. A job that is not earned runs only in
  Interaction mode.
- Before every step that matters, Claude calls `confirm` with its kind; only real input answers
  (R-10, R-11).
- On a no, the step is not taken; Claude asks in chat what to do instead and saves the answer as a
  `corrected` fact (E28).
- At the end of an Interaction run of a job, the card asks *Did it do this the way you would?* The
  run's record holds its stops (kind, words, answer, by whom, time) and whether it was clean
  (R-24).
- When the notebook does not cover a situation, Claude asks and saves the answer as `told` (E34).
- **Contract:** mode `interaction`; trust `interaction`; answers `yes`, `no` by `owner`; `end`
  answer `clean`, `cleanRuns`, `trust`, `promoted`; pinned wording *Hand over this job?*, *Did it do
  this the way you would?*
- **Scenarios:**
  - Given the host restarts before the end question is answered, then the run is not counted clean,
    and the count is unchanged.
  - Given a question is showing, when the owner presses Esc three times, then Stopped, and the
    question counts as not answered (E33).
  - Given the owner answers no at a stop, then the run is not clean (R-24).
  - Given a `pay` step in an Interaction run, then the card shows **PAY**, and only the owner
    answers (R-12).

**Verification outcome**
- **Unit:** the clean-run rules; the agreement's fingerprint; `confirm` in Interaction mode.
- **Integration:** `job agree`, `confirm` and `end`, and their answers.
- **On-PC check (E2E):** the demo, on a test mailbox, then on the owner's own.

- **Regression.** Action mode is unchanged, and `pay` is still asked about in every mode.
- **Depends on:** BL-2.3 (jobs exist), and Epic 3 closed.
- **Size:** 2 sessions.

### BL-4.2 — Earning trust, and stepping back

- **Story.** As the owner, I want a job to become trusted after three runs done my way, and to fall
  back the moment I correct it, so that trust is earned and never assumed.
- **Demo.** Three clean runs of inbox triage in a row. After the third: *Let it do "Inbox triage"
  alone while you are away?* Ctrl+Alt+Y: `job list` shows `earned`. Change one character of the
  agreement: the job is back at `interaction` with 0. Ask *"how are you getting on?"*: Claude shows
  the jobs, their trust, and looks and minutes falling run by run.

**Acceptance criteria**
- Three clean runs in a row bring the promotion question. Yes makes the job `earned`; no changes
  nothing, and it is asked again after the next clean run (R-24).
- A no at a stop or at the end question, a correction afterwards, or a changed agreement steps the
  job back to `interaction` with 0 (R-25). `job reset --why` does the same.
- `job runs` and the job's `progress` page list every run: date, mode, looks, minutes, stops,
  result, and whether it was clean.
- The light's menu shows the jobs and their trust (U8).
- **Contract:** trust `earned`; `end` answer `promoted`; `refused` with `agreement-changed`;
  `job reset`, `job runs`; pinned wording *Let it do "<job>" alone while you are away?*
- **Scenarios:**
  - Given the agreement differs by one character, then the job is back at `interaction` with 0;
    an Autonomous begin of it answers `refused` with `agreement-changed`, and Claude runs
    `job agree` (E27).
  - Given Claude writes "earned" in the notebook, then the trust record does not change (INV-11).
  - Given the owner says no to the promotion question, then nothing changes, and it is asked again
    after the next clean run.

**Verification outcome**
- **Unit:** the promotion and step-back rules; comparing fingerprints.
- **Integration:** `job reset` and `job runs`; the `refused` reasons.
- **On-PC check (E2E):** the demo.

- **Regression.** BL-4.1 is unchanged.
- **Depends on:** BL-4.1.
- **Size:** 1–2 sessions.

---

## Epic 5 — It works while the owner is away (Autonomous mode)

**Outcome.** The owner says *"I am out until 16:00"*, approves the away card with real keys, and
leaves. Earned jobs run on time; anything not covered, and anything to do with money, waits. When
the owner comes back, the PC locks or Claude Code closes, the session ends cleanly, and the away
report says what happened.

**Why these ship together.** Starting, running and ending an away session are one flow. A session
that cannot end cleanly is not safe to start.

**Regression boundary.** Action and Interaction modes are unchanged. Trust changes only through
real-key answers and corrections. Esc three times ends an away session as `stopped`.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-5.1 — Leave it in charge

- **Story.** As the owner, I want to say *"I am out until 16:00"* and come back to the earned jobs
  done, everything else waiting and nothing paid, so that it works while I am away.
- **Demo.** Say *"I am going out until 16:00."* The away card (U6) lists the earned jobs, their
  schedules, the jobs that will wait and the look limit; Ctrl+Alt+Y. Claude runs `away wait` in the
  background and ends its turn; the light shows *Autonomous — waiting for the next job*. At the due
  time it wakes, does inbox triage alone, parks a refund email its agreement does not cover and a
  purchase, and waits again. At 16:00 the session ends and the away report is shown.

**Acceptance criteria**
- Only a real-key yes to the away card starts the session (R-26). `away start` answers per 03b §9.
- `away wait` ends when a job is due, which wakes Claude. Claude begins an Autonomous run, which is
  allowed only for an earned job with an unchanged agreement (INV-8).
- In Autonomous, `confirm` answers `yes` by `agreement` for kinds the agreement covers, and `park`
  by `rule` for `pay` or anything it does not cover (03b §7, INV-10).
- Jobs that are not earned wait and are listed as *waited*. When the notebook does not cover a
  situation, the run is parked (R-27).
- The PC and its screens are kept awake. One run at a time. A slow tick of Claude Code's loop
  feature, every 30 minutes, is the safety net.
- The session ends at the time given, at the look limit, or on `away stop`. The away report lists
  the runs, the parked steps and why, the jobs that waited, and the looks and minutes; it is saved
  under `reports`.
- In each run the ears hear the PC's sound as in Action mode; between runs nothing is heard
  (D-51).
- **Contract:** mode `autonomous`; `away start|wait|stop|report`; `ended` `until`, `limit`;
  answers `yes` by `agreement` and `park` by `rule`; setting `looksPerAway` (400); pinned wording
  *Leave it in charge until <time>?* and *Paying always waits for you. Esc three times stops it.*
- **Scenarios:**
  - Given a job comes due while another run is going, then it waits its turn (E38).
  - Given the away look limit is reached, then the run in progress is parked and the session ends
    with `limit` (E42).
  - Given an earned job meets a step its agreement does not cover, then `confirm` answers `park`,
    and Claude parks the run (E45).
  - Given a `pay` step, then `park` (E30).
  - Given a run reaches its own look limit, then it is parked (E7).
  - Given a call rings during a run and its window gets in the way, then Claude does not answer it,
    and parks the run (E60).
  - Given the notebook does not cover a situation, then the run is parked with a note (E34).

**Verification outcome**
- **Unit:** the away clock and the choice of due job; `confirm` by agreement; ending at the time
  and at the limit.
- **Integration:** `away start`, `wait`, `stop` and `report`.
- **On-PC check (E2E):** the demo.
- **Build check:** C-6 (a wait of hours still wakes Claude in the IDE extension, and the
  safety-net tick fires).

- **Regression.** Interaction and Action modes are unchanged; an Autonomous run never raises trust.
- **Depends on:** BL-4.2.
- **Size:** 2–3 sessions.

### BL-5.2 — Coming back, and when things go wrong

- **Story.** As the owner, I want it to give way when I come back, to stop cleanly when the PC
  locks or Claude Code closes, and to tell me what happened, so that an away session never leaves
  a mess.
- **Demo.** During an away session, touch the mouse: *Are you back?*; Ctrl+Alt+N ends the session
  and the report shows. Start again and lock Windows: the session ends as `blocked`, and the report
  says when. Start again and close Claude Code: after 15 minutes the session ends as `no-claude`,
  and the report is written the next time Claude Code is open. Correct a run of an earned job
  afterwards: the job steps back to `interaction`.

**Acceptance criteria**
- Touching the mouse or keyboard in an away session gives way and shows *Are you back?*
  Ctrl+Alt+N ends the session (`owner-back`); Ctrl+Alt+Y carries on; five minutes with no more real
  input carries on by itself (R-9, E39).
- Windows locking, signing out or restarting ends the session as `blocked` (E40).
- Claude Code closed or not answering ends the session as `no-claude`, 15 minutes after a job came
  due; the report is written next time (E41).
- A host restart before the end time carries the session on (E43).
- A job due several times while Claude Code waited for the usage limit runs once (E44, R-27). A run
  idle for 15 minutes is closed as `interrupted`, and Claude begins a new run and looks first
  (E18).
- A correction after the session steps the job back (E29).
- **Contract:** `ended` `owner-back`, `stopped`, `blocked`, `no-claude`; pinned wording *Are you
  back?*
- **Scenarios:**
  - Given the owner touches the mouse in an away session and then does nothing, then after five
    minutes it carries on (E39).
  - Given Windows locks, then the session ends as `blocked`, and nothing runs at the lock screen
    (E40).
  - Given Claude Code is closed, then 15 minutes after a job came due the session ends as
    `no-claude`, and the light goes back to *Ready* (E41).
  - Given the host restarts before the end time, then the session carries on, and Claude starts
    the host and waits again (E43).
  - Given a job was due several times during a usage-limit pause, then it runs once (E44).
  - Given a run sat idle for 15 minutes during a usage-limit pause, then it is `interrupted`, and
    Claude begins a new run and looks first (E18).
  - Given the owner corrects a run of an earned job after the session, then Claude runs
    `job reset` and the job is back at `interaction` (E29).
  - Given Esc three times during an away session, then it ends as `stopped`.

**Verification outcome**
- **Unit:** the ending rules; running a missed job once; the five-minute carry-on.
- **Integration:** `away wait` returns each `ended` value.
- **On-PC check (E2E):** the demo.
- **Build check:** C-5 (after a usage-limit pause, Claude carries on, and a new `away wait` wakes
  it).

- **Regression.** BL-5.1 is unchanged.
- **Depends on:** BL-5.1.
- **Size:** 2 sessions.

---

## Epic 6 — Anyone can install it (the package)

**Outcome.** On a PC that has only Claude Code, one installer sets up the eyes, the ears and the
hands. Nothing else is downloaded by hand, nothing in it names the owner's PC, and uninstall leaves
only the notebook.

**Why it ships alone.** It is the last check that every earlier part works away from the PC it was
built on, so it needs all of them.

**Regression boundary.** On this PC, reinstalling keeps Stopped, trust, recordings, settings and
the speech model, and every earlier demo still runs.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
- [ ] Human sign-off recorded (name + date)

### BL-6.1 — One installer on a clean PC

- **Story.** As a person with only Claude Code, I want to run one installer and have the eyes, the
  ears and the hands working, so that I never download anything else.
- **Demo.** On a Windows account or a virtual machine that has never had eyesNhands, with only
  Claude Code installed: run the installer. It sets up the body, the skill and its hooks, fetches
  and checks the speech model, picks the model for that PC, and shows *Ready*. *"You have control
  of my PC: tell me what is on my screen"* works on that PC's own screen. Uninstall leaves only the
  notebook, and the recordings if they are kept.

**Acceptance criteria**
- The installer holds everything except the speech model, which it fetches and checks: the body
  command, the host, the ears worker with the speech engine for the graphics chip and for the
  processor, the speech detector, the skill and its hooks, the allow rule, the sign-in task, and
  the third-party notices (D-50, D-56).
- Nothing is fixed to the owner's PC: the screens, scaling, folders, user name, keyboard layout and
  language are read at setup and at every start.
- Running a newer installer keeps Stopped, trust, recordings, settings, and a speech model whose
  fingerprint still matches.
- Uninstall removes everything, the speech model included, asks about the recordings (transcripts
  included), and leaves the notebook (E36).
- The third-party notices list each bundled part and the speech model, with its copyright and
  licence (B-6).
- `status` gives the version, and the skill tells the owner when the skill and the host differ.
- **Contract:** no new names.
- **Scenarios:**
  - Given the admin prompt is declined, then nothing is installed (E36).
  - Given the speech model cannot be fetched, then the install finishes without the ears (E57).
  - Given a PC with no graphics chip the engine can use, then setup times the processor and picks
    the model it can keep up with, or sets the ears to off and says so (E58).

**Verification outcome**
- **Integration:** install, update and uninstall, scripted on a clean Windows account or virtual
  machine.
- **On-PC check (E2E):** the demo, on the clean account.
- **Build check:** C-18 (a clean PC).

- **Regression.** On this PC, reinstalling keeps everything, and the demos of BL-1.2, BL-2.1 and
  BL-3.1 still run.
- **Depends on:** BL-5.2.
- **Size:** 2 sessions.

---

## Epic 7 — Routines (added 2026-12-01, D-137)

**Outcome.** After doing a task with Claude, the owner says *"save this as a routine called
month-end"*. Next month *"run month-end for December"* does it the same way, with the light showing
*Action — month-end · Dec 2026*. The owner sees every routine, its steps and its runs from the
light's menu.

**Why these ship together.** Saving and running are one loop, and the window is how the owner sees
that loop working without asking Claude. They are two slices because the window needs nothing of the
skill, and the skill nothing of the window.

**Regression boundary.** Tasks, Interaction runs of jobs, earning trust and away sessions are
unchanged. A job with no header in its guide behaves exactly as before. Trust moves only as R-24 and
R-25 say.

**Checkpoint gate** (human sign-off, required before the epic closes):
- [ ] All items in the epic satisfy the Definition of Done
- [ ] Regression suite green
- [ ] Contract docs unchanged from Gate 3, or every change has a dated, approved decisions-log entry
  (D-137)
- [ ] Human sign-off recorded (name + date)

### BL-7.1 — Save a routine, and run it by name

- **Story.** As the owner, I want to save a task we just did as a routine and later run it in one
  sentence with this month's details, so that monthly chores take one line instead of an afternoon.
- **Demo.** After the November invoice is done together: *"Save this as a routine called
  month-end."* Claude writes the guide with its blank (`month`), keeps its scripts in the routine's
  tools, and `body job list` shows *month-end* at `seen` with `blanks` `month`. Then *"Run month-end
  for December"*: the light shows *Action — month-end · Dec 2026*; it stops where the guide says it
  waits for the owner; `job runs month-end` lists the run *for month=Dec 2026*.

**Acceptance criteria**
- A guide may start with a header: `title`, `description`, `blanks` (02 §6). A guide without one
  works as before.
- `body begin --mode action --job <routine> --fill "<blank>=<value>; …"` begins an Action run of the
  job at any trust (R-42). Every blank must be filled and no other (R-43); a missing or unknown blank,
  `--fill` without `--job`, or a guide whose header has a problem is a `bad-request` and nothing begins.
- The light shows the routine and its blanks (U1). The `begin` answer, `status`'s `run` and the run
  record hold `filled`.
- An Action run of a job has no end question and never changes trust; its look limit is
  `looksPerRun`.
- `job list` gives `title`, `description`, `blanks`, `runs`, `lastRun` in any mode, and `problem`
  for a header it cannot read. `job runs` shows each run's blanks.
- The notebook page `owner/routines` is `owner/rhythm`, and the fact kind `routine` is `rhythm`;
  setup moves an existing page with its facts and saves the move with one line of its own.
- The skill saves, runs, changes, lists and puts away routines, keeps their scripts in `tools` with
  no secrets, and never guesses a blank.
- **Contract:** `begin --job` in `action`; `--fill`; `filled`; `job list` fields `title`,
  `description`, `blanks`, `runs`, `problem`; fact kind `rhythm`; pages `owner/rhythm`, job `tools`.
- **Scenarios:**
  - Given a routine with the blank `month`, when it is begun without `--fill`, then `bad-request`
    names `month` and its hint, and no run begins.
  - Given a handed-over job, when the owner asks for it in Action mode, then its trust and clean
    count are the same afterwards.
  - Given a routine was only ever asked for, then it has no trust record (INV-11), and `job list`
    still gives its last run and its count.
  - Given an old notebook with facts on `owner/routines`, when setup runs, then they are on
    `owner/rhythm` with `kind: rhythm`, and an unsaved edit of the owner's is still unsaved.

**Verification outcome**
- **Unit:** the header, the blanks and `--fill`; the Action run of a routine, its record, its
  light, `job list` and `job runs`; trust unchanged.
- **Integration:** a routine's run through the real command; the notebook move in setup.
- **On-PC check (E2E):** the demo, with the month-end routine.

- **Regression.** BL-4.1, BL-4.2 and BL-5.1 unchanged; the old *a job never runs in Action mode*
  test now checks that an Action run of a job has no end question.
- **Depends on:** BL-4.2 (jobs and their records), BL-6.1 (the installer carries the new version).
- **Size:** 1 session.

### BL-7.2 — See the routines

- **Story.** As the owner, I want to see my routines, their steps and how each run went, so that I
  can check what it will do before I ask, and copy the words to ask for it.
- **Demo.** Open the light's menu and pick *Routines*. The window lists *Month-end timesheet and
  invoice*, last run and runs. Pick it: the words to ask Claude, the blank, the trust in plain words,
  each run with its month, and the steps. *Copy the words for Claude* puts *Run month-end for
  <month>* on the clipboard; *Edit the steps* opens the guide.

**Acceptance criteria**
- The menu entry *Routines* replaces *Jobs and trust* and opens U11 (05 §11b).
- U11 lists every routine and job, and shows each one's description, blanks, trust in plain words,
  runs (newest first, with their blanks) and steps; a header problem is shown.
- Its buttons act only on the owner's real input (INV-1). It starts no run and changes no trust
  (R-44). It is never in a picture (INV-20). Files open as the owner, not with admin rights.
- **Contract:** pinned wording *Routines* (U8, U11) and the three button labels.
- **Scenarios:**
  - Given a program clicks *Copy the words for Claude*, then nothing is copied.
  - Given the notebook changed while the window was behind others, when it comes to the front,
    then it shows the change.

**Verification outcome**
- **Unit:** what the window lists: each routine's runs newest first, its last run, its blanks.
- **On-PC check (E2E):** the demo, opened by the owner's own click.

- **Regression.** The words window (U9) keeps dropping a program's input.
- **Depends on:** BL-7.1.
- **Size:** 1 session.
