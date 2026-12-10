# Routines — saved tasks the owner calls by name (D-137)

A routine is a task the owner does again and again, saved so that next time one sentence does it:
*"Run month-end for December."* It lives in the notebook as a job:

```
jobs/<name>/
  guide.md      the routine: its header (title, description, blanks), then the steps
  tools/        the scripts that made it quick, with the blanks as parameters
  progress.md   one line per run
```

The body lists it (`body job list`), records each run against it, and the owner sees it in the
light's menu under *Routines*: its steps, its blanks and its runs.

## Saving one

*"Save this as a routine called month-end"*, *"remember how to do this"* — usually right after doing
the task together.

1. **The name** is the owner's, as a folder name: lowercase letters, digits and dashes (`month-end`).
   If `jobs/<name>/` already exists, this is a change (below), not a new routine; if unsure, ask.
2. **The blanks** are what changes from one run to the next: usually a month, a date or a client.
   Everything else is fixed in the steps.
3. **The guide**, `jobs/<name>/guide.md`, in this shape:

   ```
   ---
   name: month-end
   title: Month-end timesheet and invoice
   description: Fill the timesheet app for the month, make the Northwind invoice in the invoicing app, save its PDF, draft the email to Accounts
   blanks: month (the month to do, such as Dec 2026)
   ---
   # Month-end timesheet and invoice

   **What it is for:** one paragraph.
   **Waits for you:** every point where the owner acts or decides: a log-in, a memorable word, a review, Send.

   ## Steps
   1. The timesheet app — what to do, the way the owner does it, with <month> where the blank goes.
      (See computer/apps/timesheet-app-reading-history.md.)
   2. …

   ## Steps that matter
   - setting: the timesheet app's entries for <month>
   - send: never; the owner sends the email

   ## Tools
   - tools/outlook-draft.ps1 -Month "<month>" — prepares the email in Outlook; never sends

   ## Lessons
   - 2026-12-01: the first run, and what to avoid next time.
   ```

   - The body reads only the header between the `---` lines: `title`, `description` (one line) and
     `blanks` — each `name (what goes in it)`, parted by `;`. Leave `blanks` out when nothing
     changes between runs.
   - Write the steps as they were really done, with the tricks that worked and the mistakes to avoid.
4. **Tools.** Copy every script that made a step quick into `jobs/<name>/tools/`. Your scratchpad is
   wiped, so a script left there is lost. Turn each blank into a parameter instead of a fixed value,
   and say at the top of each script, in one line, what it does and what it never does (*never
   sends*). Never put a password, a memorable word, a token or a one-time code in a tool (INV-13):
   the owner gives those each time. Keep PowerShell tools plain ASCII: Windows PowerShell reads a
   file saved without a byte-order mark in the old code page, where part of a "—" becomes a closing
   quote and breaks the script. Check each one parses before saving it.
5. **Facts.** What is true beyond this routine (where a button is, which folder a dialog opens in)
   stays a `tried` fact under `computer/apps/`, and the guide points at it. A fact that only described
   this routine is retired, with a pointer to the guide (INV-17).
6. **INDEX** gets a line for the guide (and for each new fact). Then the history:
   `git add -A && git commit -q -m "Routine <name> saved"`.
7. `body job list` lists it with its `title` and `blanks`, and no `problem`. A `problem` names what is
   wrong with the header: fix it.
8. **Tell the owner**, in a few lines: its name, what it does, its blanks, where it waits for them,
   and how to call it — *"Run month-end for January"*. It is also in the light's menu, *Routines*.

## Running one

*"Run month-end for December"*, *"do the month-end"* — or any task a routine already covers.

1. `body job list` → the routine. Then INDEX, its guide and the facts the guide points at (R-4: a job
   starts from its guide).
2. **Fill the blanks** from the owner's words: *"for December"* → `month=Dec 2026`. When a blank is not
   given and cannot be read from what the owner said, ask. Never guess a month or a client.
3. **Open the run as the routine**:

   `body status && body begin --mode action --job month-end --fill "month=Dec 2026" && body look map`

   - `--fill` takes `name=value` pairs parted by `;`. Every blank must be filled, and nothing else:
     a `bad-request` names what is missing or unknown.
   - The light shows *Action — month-end · Dec 2026*. `begin` also gives the routine's `trust`.
   - *"…and check with me"*: `--mode interaction` with the same `--job` and `--fill`
     ([interaction.md](interaction.md)).
4. **Do the steps** as [action.md](action.md) says, with the routine's tools. Eyes first still holds:
   look before acting on the screen.
5. **Waits for you** — at each point the guide names:
   - the owner acts at the PC (a log-in, a memorable word, a review):
     `body confirm --kind other --step "<what to do, then Yes>"`. The card waits for their real
     keys, and their typing meanwhile is not taking over.
   - the owner decides in words (say, the hours split): ask in chat, run
     `body notify "Waiting for you — see Claude Code" --waiting`, and end your turn. A run left 15
     minutes without a command is closed as `interrupted`; when the owner answers, begin again with
     the same `--job` and `--fill`, and look before any step (never repeat a step that matters
     without first seeing whether it already happened).
6. A step the guide leaves to the owner (Send) is left to the owner. A `pay` step always asks (R-12).
7. `body end --result done` — or `parked` / `failed` with `--note`. An Action run of a routine never
   changes its trust.
8. **The notebook** ([notebook.md](notebook.md)): the journal entry; a line in `jobs/<name>/progress.md`
   (the date, the blanks, looks, minutes, result); anything that changed or went wrong goes into the
   steps or *Lessons*, and a tool that needed a fix is fixed. Then the history.
9. **Tell the owner** what was done, with the looks and minutes, and what is left for them (a review,
   Send).

## Changing one

*"Change month-end: CC Sam in Accounts from now on."* Edit the guide (and the tool that does that step), add a
dated line under *Lessons* (*the owner said …*), and save the history:
`git add -A && git commit -q -m "Routine <name> changed: <what>"`. If the routine has been handed over
and the change touches its agreement, the owner approves the new agreement ([jobs.md](jobs.md)).

## Listing, and putting one away

- *"What routines do I have?"* → `body job list`: for each, its `title`, `blanks`, `runs`, `lastRun`
  and `trust`, in plain words.
- *"Forget the month-end routine"* → never delete it: move its folder to `jobs/.retired/<name>` (the
  body no longer lists it), update INDEX, and save the history. If it had been handed over, also
  `body job drop <name>`.

## Handing one over

A routine is a job, so it can be handed over to run alone while the owner is away
([jobs.md](jobs.md)): an agreement, `body job agree`, three clean Interaction runs. Its blanks must
then be ones you can fill without asking: say how in each hint (*the month before today*). A routine
that waits for the owner — a memorable word, a review — can never run alone; tell the owner so rather
than writing an agreement for it.
