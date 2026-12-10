# Autonomous mode — the owner is away (01 §13)

The owner leaves; **earned** jobs run on time; everything else — money included — waits.

## Starting

*"I am going out until 16:00."*

1. `body away start --until 16:00` (add `--looks <n>` only if the owner names a limit; the default is
   `looksPerAway`, 400). The away card shows the earned jobs and their schedules, the jobs that will
   wait, and the look limit. Only the owner's real keys start it (R-26).
   - `answer: no` → nothing starts. Say so.
   - `answer: yes` → note the `away` id, the jobs and `until`.
2. **Run `body away wait` in the background** (the shell tool's background option) and **end your
   turn**: tell the owner, in one line, that you are waiting. The body is the clock: when a job is due
   the wait ends, and its ending wakes you. You spend nothing while you wait.
3. Set the safety net: a slow loop, every 30 minutes, that runs `body status` and picks up a due job
   if a wake was missed (Claude Code's loop feature, `/loop 30m`).

## When `away wait` ends

- `due: <job>` → do the job:
  1. INDEX, the facts that bear on it, `jobs/<job>/guide.md` (R-4).
  2. `body begin --mode autonomous --job <job>`, with `--fill "<blank>=<value>"` when its guide has
     blanks, filled as each blank's hint says (*the month before today*); a blank you cannot fill
     that way is a reason to park. Refused `not-earned`, `agreement-changed` or
     `no-away-session`: do not run it; note why for the report (E27: the owner approves the new
     agreement when back).
  3. Look first, then follow the guide. **Before every step that matters, still call**
     `body confirm --kind <kind> --step "<what>"`: the body answers at once —
     - `yes` by `agreement`: the agreement lets the job do this alone; take the step;
     - `park` by `rule`: paying, or a kind the agreement does not cover (E30, E45). **Do not take it.**
  4. **Park** the run — `body end --result parked --note "<one line: why>"` — when:
     - `confirm` answered `park`;
     - the notebook does not cover the situation (R-27, E34): never guess;
     - a log-in, a "prove you are human" check, or `blocked` (E11, E12, E4);
     - the run's look limit (`limit-reached`, E7);
     - a call rings and its window is in the way (E60): never answer it.
  5. Otherwise `body end --result done`. An Autonomous run never changes the job's trust.
  6. The notebook as after any run ([notebook.md](notebook.md)), then **`body away wait` in the
     background again** and end your turn.
- `ended: <why>` → the session is over: write the away report (below). The `ended` values: `until`
  (the time came), `owner-back`, `limit` (the session's look limit), `stopped` (Esc three times),
  `blocked` (Windows locked or signed out), `no-claude` (nobody asked for a due job for 15 minutes).
- `stopped` → the owner pressed Esc three times: say so, and do nothing else.

One run at a time (E38): a job that comes due during a run waits its turn. After a pause for the usage
limit, carry on: start `body away wait` again; a job missed several times runs once (E44). A run left
idle 15 minutes has been closed as `interrupted` (E18): begin a new run, and look before any step —
never repeat a step that matters without first seeing whether it already happened.

## Coming back

- The owner touched the mouse or keyboard: the body asks *Are you back?* on screen. Ctrl+Alt+N ends
  the session (`owner-back`); Ctrl+Alt+Y — or five minutes with no more touching — carries on (R-9).
- The owner says in chat that they are back: `body away stop`.

## The away report

`body away report` gives a file of the facts: the runs and their results, the parked steps and why,
the jobs that waited, the looks and minutes. Write `reports/<yyyy-mm-dd> away report.md` from it, in
plain words: what was done, what was parked and why (each needs the owner), what waited, the looks and
minutes used. Add it to INDEX, save the history with one line, and show it in chat. If the session
ended while Claude Code was closed (`no-claude`), the session-start note says so: write the report
then.

## Corrections afterwards

If the owner corrects anything an earned job did while they were away, save the correction as a
`corrected` fact and run `body job reset <job> --why "<the correction>"`: the job goes back to
Interaction mode (D-25, E29).
