# Jobs — handing over, earning trust, stepping back (01 §11–§12)

A routine the owner saved in chat ([routines.md](routines.md)) is a job too: the same folder, the same
`body job` calls. Running it when the owner asks needs no handing over; handing it over is only for
running it alone while the owner is away.

## Handing over (R-23)

Only when the owner picks a job (from the behaviour report, [report.md](report.md)) and then approves
its agreement with their real keys.

1. Finish the guide: `jobs/<job>/guide.md` (02 §6).
2. Write the agreement, `jobs/<job>/agreement.md`, in exactly this shape — short enough for one screen:

   ```
   # Inbox triage

   **What it is:** Sort the morning email: archive newsletters, flag anything from a customer, draft replies.
   **When:** Every 30 minutes while you are away
   **Alone it may:**
   - send: replies about delivery times
   **Always parks:** refunds, complaints, anything about money
   **Limits:** 40 looks and 10 minutes a run
   ```

   - *Alone it may* lists, one per line, the kinds of step it may take alone once earned, each with
     what is covered. **Paying is never in an agreement** (INV-10); the body refuses one that has it.
   - *When* is the schedule for away sessions: *every 30 minutes*, *once, at 14:00*, *weekdays at 09:00*.
3. `body job agree <job>` — the agreement shows on screen (*Hand over this job?*) and waits for the
   owner's real keys. `answer: yes` → the job is at `interaction` with `cleanRuns` 0. `answer: no` →
   nothing changes. `no-answer` → ask the owner to look at the screen, then run it again.
4. Save the history with one line.

## Earning trust (R-24)

- A job runs only in Interaction mode until it is earned ([interaction.md](interaction.md)).
- A run is clean when every stop got the owner's yes and the end question got a yes.
- After three clean runs in a row the body asks the owner whether it may do the job alone; their yes
  makes it `earned`. A "not yet" changes nothing; it is asked again after the next clean run.
- **You never decide trust.** Writing "earned" in the notebook changes nothing (INV-11).

## Stepping back (R-25)

A job goes back to `interaction` with a count of 0 when:

- the owner answers no at a stop or at the end question (the body does this itself);
- **the owner corrects a run afterwards** — including a run from an away session (D-25, E29): save the
  correction as a `corrected` fact, then `body job reset <job> --why "<what the owner corrected>"`;
- the agreement changes by even one character: the body notices; an Autonomous begin answers
  `refused` with `agreement-changed`. Run `body job agree <job>` so the owner can approve the new page
  (E27).

## "How are you getting on?" (D-15)

1. `body job list` — each job's `title`, `blanks`, `trust`, `cleanRuns`, `agreed`, `schedule`,
   `lastRun` and `runs` (runs of every mode, routines asked for in chat included).
2. For each job, `body job runs <job>` — a text file of every run: date, mode, looks, minutes, stops,
   result, clean. Keep `jobs/<job>/progress.md` in step with it.
3. Show the owner, in plain words: the jobs and their trust, and whether the looks and minutes are
   falling run by run (a job it is getting better at takes fewer of both). The notebook's history shows
   what it learned and when.

`body job drop <job>`: the owner no longer wants it done — back to `seen`, with no agreement.
