# eyesNhands — Developer Briefs

**Status:** Draft — 2026-11-21. Written after Gate 4 (backlog approved, 2026-11-21).

One brief per PBI of [06-backlog.md](06-backlog.md). A brief is the analyst handing a slice to the
developer: what to read, what must be true at the end, and what not to touch. It holds no file
paths and no code. The developer re-derives those from the live code at pickup.

Start at **BL-1.1** and go in order. Each epic closes with the owner's sign-off at its checkpoint
gate (06) before the next epic starts.

## Artefact coverage

Two rules this table must keep:
- **Every artefact is read by at least one PBI.** No row is empty.
- **Every PBI reads the overview and the backlog,** so those two rows are full.

| Artefact | 1.1 | 1.2 | 1.3 | 2.1 | 2.2 | 2.3 | 3.1 | 3.2 | 3.3 | 4.1 | 4.2 | 5.1 | 5.2 | 6.1 | 7.1 | 7.2 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| [00-overview.md](00-overview.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [06-backlog.md](06-backlog.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [01-functional-spec.md](01-functional-spec.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [01b-exception-catalogue.md](01b-exception-catalogue.md) | ✓ | ✓ | ✓ | ✓ | ✓ |  | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |  |
| [02-data-model.md](02-data-model.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [03-architecture.md](03-architecture.md) | ✓ | ✓ | ✓ | ✓ | ✓ |  | ✓ | ✓ | ✓ | ✓ |  | ✓ | ✓ | ✓ |  | ✓ |
| [03c-background-jobs.md](03c-background-jobs.md) | ✓ | ✓ |  | ✓ |  |  | ✓ | ✓ |  |  |  | ✓ | ✓ | ✓ | ✓ |  |
| [03b-command-contract.md](03b-command-contract.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [05-ui-design.md](05-ui-design.md) | ✓ | ✓ | ✓ | ✓ |  |  | ✓ | ✓ |  | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| [04-decisions-log.md](04-decisions-log.md) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |

---

## BL-1.1 — First look (the walking skeleton)

**Outcome.** The owner installs eyesNhands and Claude looks at both screens and describes them.
**Demo.** Run the installer and approve the admin prompt. The status light shows *Ready*. In
Claude Code, type *"You have control of my PC: tell me what is on my screens."* Claude takes a
`map` look and a `window` look, views them, and describes both screens. Meanwhile the light shows
*Action*, the task in a few words and the looks used; afterwards, *Ready*.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-1.1 and Epic 1; the Definition of Done)
3. `01-functional-spec.md` (§2 install and uninstall; §3 modes; §4 Action mode; §5 looks)
4. `01b-exception-catalogue.md` (E1, E7, E10, E17, E20, E36)
5. `02-data-model.md` (§1 where things live; §4 the notebook and INDEX; §10 INV-12, INV-15, INV-16)
6. `03-architecture.md` (§1–§4 the parts, roles, one action end to end, points; §9 security; §10 logging; §11 install; §12 code layout rules)
7. `03c-background-jobs.md` (Job 4 the trimmer, for clearing looks; Job 6 the run watchdog; Job 7 the sign-in task)
8. `03b-command-contract.md` (§0 conventions; §1 status words; §2 verbs; §3 `status` and `host`; §4 `begin` and `end`; §5 `look`; §10 settings)
9. `05-ui-design.md` (§1; U1 the status light, *Ready* and *Action*; U8 the menu)
10. `04-decisions-log.md` (D-2, D-5, D-27, D-28, D-35, D-36; the twins for the sign-in task, the log, the console tool and the tests; C-1, C-2, C-7, C-10, C-12)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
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

**PBI boundary.** No hands, no kill switch and no freeze hook yet (BL-1.2); no `find` or `confirm`
(BL-1.3); no watching (Epic 2); no ears (Epic 3). The installer here is the developer's: it need
not yet meet BL-6.1 (a clean PC, notices, the speech model). The repo holds only
these docs today; this PBI creates the solution, following D-35 and D-36. Nothing in the owner's
other projects is touched.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-1.2 — Hands, with a kill switch

**Outcome.** Claude uses the real mouse and keyboard the way a hand does, and Esc three times stops
it dead.
**Demo.** *"You have control of my PC: write a short poem in Notepad and save it to the Desktop"*,
at `watch` speed: the pointer glides with a ring around it, the poem is typed key by key, and the
file lands on the Desktop (D-16). Run it again and press Esc three times mid-poem: the pointer stops
within a quarter of a second, the light turns red with *STOPPED — Ctrl+Alt+R to re-arm*, and
Claude's next tool call is refused. Ctrl+Alt+R brings back *Ready*.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-1.2 and Epic 1; the Definition of Done)
3. `01-functional-spec.md` (§4 Action mode, the Notepad steps; §6 the kill switch; R-2 to R-7, R-30, R-41)
4. `01b-exception-catalogue.md` (E2, E5, E6, E8, E9, E15)
5. `02-data-model.md` (§5 a fact, for `tried` facts; §10 INV-1, INV-2, INV-3, INV-9)
6. `03-architecture.md` (§3 one action; §4 points; §5 the hands; §6 the listener, the kill switch and the freeze; §7 locks; §8 failure handling)
7. `03c-background-jobs.md` (Job 1 the listener)
8. `03b-command-contract.md` (§1 status words; §6 the hands)
9. `05-ui-design.md` (§2 the keys; U1 *STOPPED*; U2 the ring; U7 the Stopped and re-armed notices)
10. `04-decisions-log.md` (D-4, D-9, D-18, D-30, D-31, D-59; C-1, C-3, C-4, C-9)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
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

**PBI boundary.** No giving way, `wait`, `find`, `confirm` or `notify` (BL-1.3). No watching or
ears. Do not change the contract of `look`, `status`, `begin` or `end` from BL-1.1. The listener
and the kill switch stay free of picture work (the seam of D-27).

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-1.3 — It gives way, aims at words, and asks when stuck

**Outcome.** It pauses when the owner touches the mouse, clicks on words it finds, and asks when
stuck or about to pay.
**Demo.** During a task, move the real mouse: it pauses with *Paused — you have the mouse*, and
Ctrl+Alt+Y carries on after a fresh look. Claude clicks *Save* after finding it by its words. On a
page that asks to sign in, it stops and asks in chat, with *Waiting for you* on the light. On a test
shop's *Buy* button, the on-screen question shows **PAY** and waits for the real keys.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-1.3 and Epic 1; the Definition of Done)
3. `01-functional-spec.md` (§4 how it behaves; §7 giving way; R-8, R-9, R-12 to R-14, R-28, R-31)
4. `01b-exception-catalogue.md` (E3, E4, E11 to E14, E16, E19, E30 to E33)
5. `02-data-model.md` (§10 INV-1, INV-10, INV-18)
6. `03-architecture.md` (§6 real or sent input; §7 locks and promises; §8 failure handling)
7. `03b-command-contract.md` (§1 status words; §5 `find`; §7 `confirm`, `wait`, `notify`)
8. `05-ui-design.md` (§2 the keys; U3 the on-screen question; U7 the giving-way and waiting notices)
9. `04-decisions-log.md` (D-7, D-8, D-22, D-23, D-29, D-37, D-38; C-8, C-11)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the give-way decision; carrying on and ending; the answer rules of `confirm` in Action
  mode.
- **Integration:** `confirm` ignores sent input and waits; `wait` returns `resumed` true or false.
- **On-PC check (E2E):** the demo; Task Manager, run as admin, is clicked; the lock screen gives
  `blocked`.
- **Build checks:** C-8 (the text reader on small text); C-11 (Ctrl+Alt+Y, N and R do not clash).
- **Regression.** BL-1.2's hands and kill switch are unchanged: Esc three times still stops within
  a quarter of a second while a question shows or a run is paused.

**PBI boundary.** `confirm` answers only as in Action mode here; Interaction and Autonomous answers
come in BL-4.1 and BL-5.1. No agreements, jobs or trust. No watching or ears.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-2.1 — Watching

**Outcome.** Learn mode records how the owner uses the PC, with a pause key and a never-record
list, and Claude can tell back what it saw.
**Demo.** Say *"start learning"*: the light shows *Learn — watching* with a red dot. Work for ten
minutes. Open the password manager: nothing is recorded but one `skipped` line. Press Ctrl+Alt+P:
*Learn — paused*; press it again. Then ask *"what did you see me do?"*: Claude opens a study session
and tells the last ten minutes back from the timeline, in plain words.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-2.1 and Epic 2; the Definition of Done)
3. `01-functional-spec.md` (§9 Learn mode, the watching parts; R-15 to R-18)
4. `01b-exception-catalogue.md` (E21, E22, E23)
5. `02-data-model.md` (§1 where things live; §3 the two layers; §9 the activity log, pictures and timeline; §10 INV-4, INV-5, INV-6, INV-16, INV-20; §12 risks)
6. `03-architecture.md` (§2 the private store; §7 locks; §8 the watcher row; §9 security; §10 logging; §12 code layout rules)
7. `03c-background-jobs.md` (Job 2 the watcher; Job 4 the trimmer)
8. `03b-command-contract.md` (§8 `learn` and `study begin`/`end`; §10 settings)
9. `05-ui-design.md` (U1 the Learn states; U7 the watching notices; U8 the menu items for watching)
10. `04-decisions-log.md` (D-11, D-19, D-20, D-21, D-26; C-4, C-8, C-11)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** what the watcher keeps and drops (the list, typing as counts, AltGr as typing, sent
  input); the picture cadence and the no-change rule; the trimmer's rules; building the timeline.
- **Integration:** Claude Code's user cannot read the private store; `study begin` hands over the
  timeline file.
- **On-PC check (E2E):** the demo; a restart keeps watching on, and paused stays paused.
- **Build checks:** C-4 again, with the watcher at its fastest; C-8 for labelling clicks while
  watching; C-11 for Ctrl+Alt+P.
- **Regression.** Epic 1's demos run the same with watching on, and Esc three times still stops
  within a quarter of a second.

**PBI boundary.** `study detail` and `study picture`, facts and the notebook pages come in BL-2.2.
No ears: leave room for them in the recordings, but add no transcript (BL-3.1). The pause key here
pauses watching only; BL-3.1 makes it pause hearing too.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-2.2 — Study sessions write the notebook

**Outcome.** *"Study what you have seen"* produces notebook facts that say where they came from and
how sure they are.
**Demo.** After a day of watching, say *"study today"*. Claude reads the timeline, asks for the full
log of two stretches and a handful of pictures within the limit, writes facts, ends with questions,
and saves the notebook's history with one line. Open the notebook: facts with the pinned header,
INDEX listing them, and the history showing the session. Edit one fact by hand; the next session
treats it as `told`.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-2.2 and Epic 2; the Definition of Done)
3. `01-functional-spec.md` (§10 study sessions; R-19 to R-22)
4. `01b-exception-catalogue.md` (E24, E25, E26, E35, E37)
5. `02-data-model.md` (§3 how the owner is recorded; §4 the notebook; §5 a fact; §6 a guide; §10 INV-13, INV-14, INV-17)
6. `03-architecture.md` (§9 what reaches Anthropic)
7. `03b-command-contract.md` (§8 `study`)
8. `04-decisions-log.md` (D-15, D-24, D-39 to D-43)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** counting pictures and the limit; shrinking study pictures; slicing the log for a
  stretch.
- **Integration:** the `study` verbs and their answers; one study session or run at a time.
- **On-PC check (E2E):** the demo, then the notebook read by the owner: headers, sureness, sources,
  INDEX and history.
- **Regression.** Watching (BL-2.1) is unchanged during and after a study session.

**PBI boundary.** No behaviour report and no job picking (BL-2.3). No transcript words in `study`;
the word counts and the `heard`, `person` and `talking` names come in BL-3.3. Do not change what
the watcher records.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-2.3 — The behaviour report, and picking jobs

**Outcome.** A written picture of how the owner uses the PC, ending in jobs the owner can pick.
**Demo.** Say *"show me what you have learned about how I use my PC."* Claude brings the notebook up
to date and shows the report in the pinned order, ending with jobs to pick. Say *"take the
second"*: the job appears in `body job list` with trust `seen`, and its guide is in the notebook.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-2.3 and Epic 2; the Definition of Done)
3. `01-functional-spec.md` (§11 the behaviour report and handing over, steps 1 and 2)
4. `02-data-model.md` (§6 a guide; §8 trust, the `seen` level)
5. `03b-command-contract.md` (§8 `job list` and `job drop`)
6. `04-decisions-log.md` (D-14)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** `job list` answers from the trust record; `job drop`.
- **Integration:** the `job list` and `job drop` contract.
- **On-PC check (E2E):** the demo, on a sample set of recordings made for the test, then on the
  owner's own once enough days have been watched.
- **Regression.** Study sessions and the notebook (BL-2.2) are unchanged.

**PBI boundary.** No `job agree`, agreements, Interaction runs or trust beyond `seen` (Epic 4). The
*Calls* part stays a placeholder until BL-3.3.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-3.1 — It hears and writes the words

**Outcome.** Speech on the PC becomes words on this PC, live, with no sound kept; Claude can hear
what the PC plays during a task.
**Demo.** Run the installer again: it fetches the speech model, checks it, times it, and says which
model it picked (U10). Turn on Learn and start a test call, or play a video with speech and talk
over it. The light shows *hearing* and the app. Open *Show the words* from the light's menu: lines
appear within a few seconds, `me` for the owner and `them` for the PC, each with its app. Then type
*"You have control of my PC: play the voicemail in my Downloads folder and tell me what it says."*
Claude plays it, uses `hear`, and quotes it.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-3.1 and Epic 3; the Definition of Done)
3. `01-functional-spec.md` (§2 setting up the ears; §4 hearing in a task; §9 the hearing steps; R-32, R-34, R-35, R-37)
4. `01b-exception-catalogue.md` (E46, E53, E56, E57, E58)
5. `02-data-model.md` (§1 where things live; §9 the transcript and the `mic-on`, `mic-off`, `missed` kinds; §10 INV-2, INV-5, INV-6, INV-12, INV-16, INV-19, INV-21; §11 the ears names)
6. `03-architecture.md` (§1 and §2 the ears worker and the engine interface; §5b the ears; §7 locks; §8 failure handling; §9 security; §10 logging; §11 install; §12 code layout rules)
7. `03c-background-jobs.md` (Job 3 the ears worker; the shared rules)
8. `03b-command-contract.md` (§1 `no-ears`; §3 `ears` and `mic`; §5b `hear`; §10 the ears settings)
9. `05-ui-design.md` (U1 *hearing*; U7 the ears notices; U8 *Ears on / off* and *Show the words*; U9 the words window; U10 setup)
10. `04-decisions-log.md` (D-44 to D-51, D-55; B-6; C-4, C-13, C-16, C-17)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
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

**PBI boundary.** Echo, device changes, two apps at once, the never-hear list, `earsMic` `always`,
the falling-behind limit, worker restarts, *Save this day* and stepping through days all come in
BL-3.2. Transcript words in `study`, the word list and the report's *Calls* part come in BL-3.3. The
speech engine sits behind its interface (D-49); the host keeps every rule, and the ears worker keeps
none.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-3.2 — It hears the right things, reliably

**Outcome.** The transcript can be trusted: no echo, any headset, listed apps skipped, gaps marked.
**Demo.** A call on the webcam microphone with speakers: nothing of the other side comes back as
`me`. Mid-call, plug in a USB headset, then switch to Bluetooth earbuds: the words keep coming. Play
music in a music player during the call: none of it is written. End the ears worker from Task
Manager: it comes back, and a `missed` line marks the gap. In the words window, step back a day and
save it to a file.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-3.2 and Epic 3; the Definition of Done)
3. `01-functional-spec.md` (§9 keeping things private; R-33, R-34, R-36, R-39)
4. `01b-exception-catalogue.md` (E47 to E54)
5. `02-data-model.md` (§9 the transcript; §12 risks)
6. `03-architecture.md` (§5b echo, keeping up and devices; §8 the ears rows)
7. `03c-background-jobs.md` (Job 3 the ears worker; Job 4 the trimmer)
8. `03b-command-contract.md` (§8 `learn ears`, `learn never-hear`, `learn forget`; §10 settings)
9. `05-ui-design.md` (U7 the ears notices; U9 stepping through days and *Save this day*)
10. `04-decisions-log.md` (D-47, D-54, D-55; B-6 sound devices; C-14, C-15, C-16)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** dropping echo copies; the never-hear decisions; the 5-minute limit and `missed` lines;
  keeping transcripts, and pictures first at the disk limit; counting failures in an hour.
- **Integration:** the worker restarts, and the three-in-an-hour rule; `forget` removes lines.
- **On-PC check (E2E):** the demo, with the owner's own headsets.
- **Build checks:** C-14 (echo); C-15 (changing device); C-16 (the right `app`, every app).
- **Regression.** BL-3.1's lines, the light and `hear` are unchanged. Learn without the ears is
  unchanged.

**PBI boundary.** No study, notebook or report changes (BL-3.3). Do not change the transcript line
fields or the `hear` contract from BL-3.1. The echo rule is what is tested; whether Windows' own
echo removal helps is the developer's choice.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-3.3 — It learns from what it hears

**Outcome.** Calls feed study sessions, the notebook and the behaviour report, and names come out
spelled right.
**Demo.** After a day with a few calls, say *"study today"*. The timeline shows each call. Claude
reads the words of two calls together with what happened on screen after them, writes `heard` facts
and `people` and `talking` pages, and updates `words`. On the next call, a name from the list comes
out spelled right. Ask for the behaviour report: it has its *Calls* part, and a job such as *the
follow-up email after a supplier call* is on the list.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-3.3 and Epic 3; the Definition of Done)
3. `01-functional-spec.md` (§10 study sessions with words; §11 the *Calls* part; R-19 to R-22, R-38, R-40)
4. `01b-exception-catalogue.md` (E55, E59)
5. `02-data-model.md` (§3 what it can hear; §4 `people`, `talking`, `words`; §5 `heard`, `person`, `talking`; §9 the timeline and the merged example)
6. `03-architecture.md` (§5b the word list)
7. `03b-command-contract.md` (§8 `study` with words; `learn words`)
8. `04-decisions-log.md` (D-52, D-53, D-54; the transcription-step twin)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** merging lines into the log; counting words and the limit; the call lines of the
  timeline; reading the word list.
- **Integration:** `study` with words; `learn words`.
- **On-PC check (E2E):** the demo, on a sample day of recordings and transcripts made for the test,
  then on a real call for the word list.
- **Regression.** Picture-based study (BL-2.2) and the report's other parts (BL-2.3) are unchanged.

**PBI boundary.** Do not change how the ears hear or what they keep (BL-3.1, BL-3.2). No changes to
jobs or trust. The sample day is made for the test; never commit the owner's own recordings or
transcripts.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-4.1 — Handing over a job, and running it with stops

**Outcome.** The owner approves a job's agreement on screen, and the job runs stopping before every
step that matters.
**Demo.** Pick *inbox triage* from the report. The agreement card (U4) shows; approve it with
Ctrl+Alt+Y. Say *"do the inbox triage"*: it works on a test mailbox, and before each reply is sent
the question card (U3) shows **SEND** with the words of the step. Answer yes to one and no to
another: it skips that step, asks in chat what to do instead, and saves a `corrected` fact. At the
end: *Did it do this the way you would?*

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-4.1 and Epic 4; the Definition of Done)
3. `01-functional-spec.md` (§8 Interaction mode; §11 handing over, steps 2 to 4; §12 steps 1 to 3; R-10, R-11, R-23, R-24)
4. `01b-exception-catalogue.md` (E28, E33, E34)
5. `02-data-model.md` (§7 an agreement; §8 runs and stops; §10 INV-11)
6. `03-architecture.md` (§7 locks and promises; §8 the `confirm` and `end` rows)
7. `03b-command-contract.md` (§4 `begin` and `end`; §7 `confirm`; §8 `job agree`)
8. `05-ui-design.md` (U3 the on-screen question; U4 approving an agreement; U5 the end of a run)
9. `04-decisions-log.md` (D-12, D-32, D-33)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the clean-run rules; the agreement's fingerprint; `confirm` in Interaction mode.
- **Integration:** `job agree`, `confirm` and `end`, and their answers.
- **On-PC check (E2E):** the demo, on a test mailbox, then on the owner's own.
- **Regression.** Action mode is unchanged, and `pay` is still asked about in every mode.

**PBI boundary.** No promotion to `earned`, no stepping back and no `job reset` or `job runs`
(BL-4.2). No Autonomous answers to `confirm` (BL-5.1).

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-4.2 — Earning trust, and stepping back

**Outcome.** Three clean runs earn a job; any correction or a changed agreement sends it back.
**Demo.** Three clean runs of inbox triage in a row. After the third: *Let it do "Inbox triage"
alone while you are away?* Ctrl+Alt+Y: `job list` shows `earned`. Change one character of the
agreement: the job is back at `interaction` with 0. Ask *"how are you getting on?"*: Claude shows
the jobs, their trust, and looks and minutes falling run by run.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-4.2 and Epic 4; the Definition of Done)
3. `01-functional-spec.md` (§12 earning trust and seeing how it learns; R-24, R-25)
4. `01b-exception-catalogue.md` (E27)
5. `02-data-model.md` (§7 the fingerprint; §8 the trust state diagram)
6. `03b-command-contract.md` (§1 the `refused` reasons; §4 the `end` answers; §8 `job reset` and `job runs`)
7. `05-ui-design.md` (U5 the promotion question; U8 jobs and trust)
8. `04-decisions-log.md` (D-13, D-25, D-32)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the promotion and step-back rules; comparing fingerprints.
- **Integration:** `job reset` and `job runs`; the `refused` reasons.
- **On-PC check (E2E):** the demo.
- **Regression.** BL-4.1 is unchanged.

**PBI boundary.** No away sessions (Epic 5). An Autonomous begin only needs to refuse correctly
here; running Autonomous jobs comes in BL-5.1.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-5.1 — Leave it in charge

**Outcome.** The owner leaves, earned jobs run on time, and everything else, money included, waits.
**Demo.** Say *"I am going out until 16:00."* The away card (U6) lists the earned jobs, their
schedules, the jobs that will wait and the look limit; Ctrl+Alt+Y. Claude runs `away wait` in the
background and ends its turn; the light shows *Autonomous — waiting for the next job*. At the due
time it wakes, does inbox triage alone, parks a refund email its agreement does not cover and a
purchase, and waits again. At 16:00 the session ends and the away report is shown.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-5.1 and Epic 5; the Definition of Done)
3. `01-functional-spec.md` (§13 Autonomous mode; R-26, R-27, R-29)
4. `01b-exception-catalogue.md` (E7, E30, E34, E38, E42, E45, E60)
5. `02-data-model.md` (§8 away sessions; §10 INV-8, INV-10)
6. `03-architecture.md` (§7 locks; §8 the `away wait` row)
7. `03c-background-jobs.md` (Job 5 the away clock; Job 8 the waiting command)
8. `03b-command-contract.md` (§7 `confirm` in Autonomous; §9 `away`)
9. `05-ui-design.md` (U1 *Autonomous*; U6 going away)
10. `04-decisions-log.md` (D-13, D-34, D-37, D-51; B-1; C-6)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the away clock and the choice of due job; `confirm` by agreement; ending at the time
  and at the limit.
- **Integration:** `away start`, `wait`, `stop` and `report`.
- **On-PC check (E2E):** the demo.
- **Build check:** C-6 (a wait of hours still wakes Claude in the IDE extension, and the
  safety-net tick fires).
- **Regression.** Interaction and Action modes are unchanged; an Autonomous run never raises trust.

**PBI boundary.** Coming back (*Are you back?*), Windows locking, Claude Code closing, host
restarts mid-session and usage-limit pauses come in BL-5.2. Nothing starts Claude Code from the
task scheduler (D-34).

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-5.2 — Coming back, and when things go wrong

**Outcome.** An away session ends cleanly however it ends, and the owner is told what happened.
**Demo.** During an away session, touch the mouse: *Are you back?*; Ctrl+Alt+N ends the session and
the report shows. Start again and lock Windows: the session ends as `blocked`, and the report says
when. Start again and close Claude Code: after 15 minutes the session ends as `no-claude`, and the
report is written the next time Claude Code is open. Correct a run of an earned job afterwards: the
job steps back to `interaction`.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-5.2 and Epic 5; the Definition of Done)
3. `01-functional-spec.md` (§7 the away-session difference; §13 ending and the away report)
4. `01b-exception-catalogue.md` (E18, E29, E39, E40, E41, E43, E44)
5. `02-data-model.md` (§8 the away session record, and why it ended)
6. `03-architecture.md` (§8 failure handling)
7. `03c-background-jobs.md` (Job 5 the away clock; Job 6 the run watchdog; Job 8 the waiting command)
8. `03b-command-contract.md` (§9 the `ended` values)
9. `05-ui-design.md` (U6 *Are you back?*; U7 the away-session notice)
10. `04-decisions-log.md` (D-25, D-34; B-1; C-5)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the ending rules; running a missed job once; the five-minute carry-on.
- **Integration:** `away wait` returns each `ended` value.
- **On-PC check (E2E):** the demo.
- **Build check:** C-5 (after a usage-limit pause, Claude carries on, and a new `away wait` wakes
  it).
- **Regression.** BL-5.1 is unchanged.

**PBI boundary.** Do not change how earned jobs run or how `confirm` answers in Autonomous
(BL-5.1). No installer work (BL-6.1).

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-6.1 — One installer on a clean PC

**Outcome.** On a PC with only Claude Code, one installer sets up the eyes, the ears and the hands.
**Demo.** On a Windows account or a virtual machine that has never had eyesNhands, with only Claude
Code installed: run the installer. It sets up the body, the skill and its hooks, fetches and checks
the speech model, picks the model for that PC, and shows *Ready*. *"You have control of my PC: tell
me what is on my screen"* works on that PC's own screen. Uninstall leaves only the notebook, and
the recordings if they are kept.

Read these in order before doing anything:
1. `00-overview.md` (and its "Before release" list, which stays out of this PBI)
2. `06-backlog.md` (BL-6.1 and Epic 6; the Definition of Done)
3. `01-functional-spec.md` (§2 install, setup and uninstall)
4. `01b-exception-catalogue.md` (E36, E57, E58)
5. `02-data-model.md` (§1 where things live; §12 the uninstall risk)
6. `03-architecture.md` (§9 the speech model check; §11 one installer, install, update, uninstall, notices)
7. `03c-background-jobs.md` (Job 7 the sign-in task)
8. `03b-command-contract.md` (§3 `status` and the version)
9. `05-ui-design.md` (U10 setup and its outcomes)
10. `04-decisions-log.md` (D-50, D-56, D-57; B-3; B-6 the licences; C-18)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Integration:** install, update and uninstall, scripted on a clean Windows account or virtual
  machine.
- **On-PC check (E2E):** the demo, on the clean account.
- **Build check:** C-18 (a clean PC).
- **Regression.** On this PC, reinstalling keeps everything, and the demos of BL-1.2, BL-2.1 and
  BL-3.1 still run.

**PBI boundary.** Nothing from "Before release": no code signing, payments, licence keys, store
listing, automatic updates or plugin packaging (D-57). No new behaviour in the body, the ears or
the skill; only what it takes to install, update and uninstall them anywhere.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-7.1 — Save a routine, and run it by name

**Outcome.** A task done with the owner is saved as a routine and run next time in one sentence,
with its blanks filled in (D-137).
**Demo.** After the November invoice is done together: *"Save this as a routine called month-end."*
`body job list` shows *month-end* at `seen` with `blanks` `month`. Then *"Run month-end for
December"*: the light shows *Action — month-end · Dec 2026*, and `job runs month-end` lists the run
*for month=Dec 2026*.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-7.1 and Epic 7; the Definition of Done)
3. `01-functional-spec.md` (§3 modes; §15 routines; R-23 to R-25, R-42, R-43)
4. `01b-exception-catalogue.md` (E20 the run watchdog; E35 the notebook missing)
5. `02-data-model.md` (§4 the notebook; §5 fact kinds; §6 a guide and its header; §8 the run record; §11 pinned names)
6. `03c-background-jobs.md` (Job 6 the run watchdog, for a routine that waits for the owner)
7. `03b-command-contract.md` (§4 `begin` with `--job` in Action mode and `--fill`; §3 `status`; §8 `job list` and `job runs`)
8. `05-ui-design.md` (U1 the light for a routine)
9. `04-decisions-log.md` (D-137; D-13, D-25 for what must not change)

**Acceptance criteria** (verbatim from the backlog)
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

**Verification outcome** (verbatim from the backlog)
- **Unit:** the header, the blanks and `--fill`; the Action run of a routine, its record, its
  light, `job list` and `job runs`; trust unchanged.
- **Integration:** a routine's run through the real command; the notebook move in setup.
- **On-PC check (E2E):** the demo, with the month-end routine.
- **Regression.** BL-4.1, BL-4.2 and BL-5.1 unchanged.

**PBI boundary.** No window (BL-7.2). No new way for a routine to run alone: handing one over is
the existing agreement and trust ladder.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.

---

## BL-7.2 — See the routines

**Outcome.** The owner sees every routine, its steps, its blanks, its trust and its runs from the
light's menu.
**Demo.** The light's menu, *Routines*: the window lists *Month-end timesheet and invoice*; picking
it shows the words to ask Claude, the blank, the trust in plain words, each run with its month, and
the steps. *Copy the words for Claude* puts *Run month-end for <month>* on the clipboard.

Read these in order before doing anything:
1. `00-overview.md`
2. `06-backlog.md` (BL-7.2 and Epic 7; the Definition of Done)
3. `01-functional-spec.md` (§15 routines; R-44)
4. `02-data-model.md` (§6 the guide's header; §8 runs; §10 INV-1, INV-11, INV-20)
5. `03-architecture.md` (the host's windows and the UI thread; §9 security, for opening files as the owner)
6. `03b-command-contract.md` (§8 `job list`, the same facts the window shows)
7. `05-ui-design.md` (§1; U8 the menu; U11 the Routines window; §14 pinned wording)
8. `04-decisions-log.md` (D-137)

**Acceptance criteria** (verbatim from the backlog)
- The menu entry *Routines* replaces *Jobs and trust* and opens U11 (05 §11b).
- U11 lists every routine and job, and shows each one's description, blanks, trust in plain words,
  runs (newest first, with their blanks) and steps; a header problem is shown.
- Its buttons act only on the owner's real input (INV-1). It starts no run and changes no trust
  (R-44). It is never in a picture (INV-20). Files open as the owner, not with admin rights.
- **Contract:** pinned wording *Routines* (U8, U11) and the three button labels.

**Verification outcome** (verbatim from the backlog)
- **Unit:** what the window lists: each routine's runs newest first, its last run, its blanks.
- **On-PC check (E2E):** the demo, opened by the owner's own click.
- **Regression.** The words window (U9) keeps dropping a program's input.

**PBI boundary.** No *Run* button: starting Claude Code from the host is for away sessions.

**Developer instructions.** You are the developer. (1) Analyze this PBI against the live codebase.
(2) Produce a **code-level design** for it — physical schema/migration, the roles/classes you'll
touch, the approach, and the edge cases — and surface anything risky for a quick check **before**
coding. (3) Implement. (4) Verify against the acceptance criteria and the defined tests.
Implementation paths are NOT in this brief and NOT in any design doc — re-derive them from the live
codebase; do not trust paths copied from anywhere.

**Documentation.** The README ships in the same change (Definition of Done), but it follows the
code and the tests; it is not the verification outcome.
