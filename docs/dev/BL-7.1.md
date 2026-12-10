# BL-7.1 and BL-7.2 — routines (developer note)

D-137 (the owner's request, 2026-12-01); build decisions D-138 to D-142.

## The rules (Body.Core)

- `Routines.cs` — `RoutineRules`:
  - `ReadGuide(text, folder)` → `GuideHeader(Title, Description, Blanks, Problem)`. Only the block
    between the first two `---` lines is read (`title`, `description`, `blanks`; values may be quoted).
    No title: the first `# ` line after the header, else the folder name.
  - `ParseBlanks` — `name (hint); name (hint)`, split on `;` outside brackets; names
    `^[a-z][a-z0-9-]{0,31}$` (lower-cased), at most 8, no repeats; `none`/`-`/empty = no blanks. Any
    bad item makes the whole line a `Problem` and the list empty (never half a list).
  - `ParseFill("month=Dec 2026; client=Northwind")` → `Dictionary<string,string>` in the order given;
    values trimmed, one line, ≤ 100 characters.
  - `CheckFill(routine, guide, filled)` → null or the `bad-request` message (a header problem first,
    then an unknown blank, then the missing ones with their hints).
  - `LightWords` (`month-end · Dec 2026`), `Describe` (`month=Dec 2026, client=Northwind`), `ToJson`,
    `AskWords` (U11's *Copy the words for Claude*).
  - Records `RoutineBlank`, `GuideHeader`, `RoutineRun`, `RoutineView` (what U11 shows).
- `RunState.Filled` — the blanks of the open run (saved with the host state, so a restart's
  `interrupted` record keeps them too).
- `Engine.DoBegin` — takes `--fill` (needs `--job`; parsed before the lock). Inside the lock, after
  `CanBegin` and **before** `CheckBeginExtra` (which may consult the away session), `FillProblem`
  checks the blanks against the guide; a job with no guide or a bad name is left to the usual checks.
  The answer adds `filled`. `status`'s `run` adds `filled` (null for a task).
- `EngineTrust.CheckBeginExtraImpl` — the refusal of `--mode action --job` is gone.
  `LooksLimitForImpl` applies an agreement's looks only when the mode is not `action`.
- `Engine.RecordRunLocked` — `filled` in the record when there are blanks.
  `EngineWiring.AddRunRecordExtrasImpl` — `endAnswer`/`clean` only for job runs that are not
  `action`.
- `Engine.EndRunLocked` — a job's `LastRun` is set only when it already has a trust record (D-140);
  routines never get one from running.
- `EngineJobs` — `GuideOf`, `FillProblem`, `RunRecords` (each run line parsed once), `RunsByJob`
  (count and newest `ended`), `Later`. `JobList` adds `title`, `description`, `blanks`, `runs`,
  `problem`, and takes `lastRun` as the later of the trust record's and the run records'.
  `Routines()` is the read-only view for U11, runs newest first.
- `EngineTrust.JobRuns` — the clean column is `—` when the record has no `clean`; ` · for
  month=Dec 2026` ends the line when the run had blanks.
- `Light.LightRules.For` — a job's run shows `LightWords(job, filled)`.

## The host (Body.Host)

- `Ui/RoutinesWindow.cs` — U11: a `SplitContainer` (a `ListView` of title / last run / runs, and a
  read-only `TextBox` with the detail), three buttons and a line for what was done. Sizes go through
  `LogicalToDeviceUnits` (the main screen here is 150 %); the splitter and columns are set in
  `OnLoad`, once the window has its real size. `Activated` reloads from `engine.Routines()`, keeping
  the selection. Excluded from capture (`WDA_EXCLUDEFROMCAPTURE`). Not guarded by the listener
  (D-141): each button checks `LastClickWasReal` first. *Edit the steps* and *Open its folder* start
  `explorer.exe "<path>"`, which opens the file or folder in the owner's own (not elevated) Explorer.
- `Ui/HostUi.ShowRoutines(engine)` — one window, brought back if minimised.
- `Program.MenuEntries` — *Routines* replaces *Jobs and trust*; `RoutinesWindowOpener` is set in
  `Main` next to the words window's. The old notice (`ShowJobs`) is gone; `JobsAndTrust()` stays
  for its test.

## Setup (Body.Setup)

- `Notebook.Folders` — `owner/rhythm` for `owner/routines`.
- `Notebook.MoveRoutinesPage` — when `owner/routines` exists and `owner/rhythm` does not: move it,
  rewrite `^kind: routine` (that header line only, keeping `\r\n`) in each moved `.md`, and fix
  `owner/routines/` paths in INDEX. `SaveMove` adds the moved paths and INDEX **one at a time**
  (a path git never knew must not stop the others) and commits with its own line; nothing else is
  staged, so the owner's unsaved edits stay unsaved (D-88).

## The skill

- `skill/eyesnhands/routines.md` (new): saving (the guide's shape, tools, facts, INDEX, history),
  running (`--fill`, waits for the owner with `confirm --kind other` or chat, the watchdog), changing,
  listing, putting away (`jobs/.retired/<name>`, never deleted), handing over.
- `SKILL.md` (triggers and the begin line), `notebook.md` (jobs and routines; kind `rhythm`),
  `study.md` (`owner/rhythm`; guides start with the header), `report.md` (*Rhythm*), `jobs.md`,
  `interaction.md`, `away.md` (`--fill` in those modes).

## Tests

- Unit (`tests/Body.Core.Tests/RoutinesTests.cs`): `RoutineRulesTests` (header, blanks, `--fill`,
  `CheckFill`, light and ask words) and `EngineRoutineTests` (the Action run end to end, blanks
  refused, a header problem, trust unchanged with the usual look limit, the U11 view).
  `TrustTests.A_task_in_interaction_has_no_end_question_and_a_job_in_action_is_a_routine` replaces
  the test that an Action run of a job was refused.
- Integration: `RoutinesThroughCommandTests` (the real command), and
  `SetupTests.The_old_routines_page_becomes_rhythm_with_its_facts_and_one_line_of_history`.
- U11 was checked by rendering it off-screen from an engine on stand-ins (a throwaway harness, not
  kept): the list, the detail and the buttons at 150 %.

## Version

`Directory.Build.props` → 1.1.0. The skill's version line and the host's `status` must agree; a 1.0.0
host answers `--fill` with `begin does not take --fill`.
