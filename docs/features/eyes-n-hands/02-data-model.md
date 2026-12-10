# eyesNhands — Data Requirements

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears (D-44 to D-55) and the package (D-56).
**Amended:** 2026-12-01 — routines (D-137): §4, §5, §6, §8, §11.

This document is conceptual. The physical shapes are the design of the developer at pickup: file
formats, the layout of the private store, and how the trust record is kept.

What it pins:
- the **meaning** of each record and its invariants (§10);
- the **names** that Claude, the owner and the host all see (§11): the pages of the notebook, the
  header on every fact, the kinds of event in the activity log, and the fields of a transcript
  line.

It also answers the question the owner asked on 2026-11-21: *how is the owner recorded, and who
decides how?* The short answer is in §3 and the decisions are D-39 to D-43.

## 1. Where things live

| Record | Lives in | Written by | Read by | Kept |
|---|---|---|---|---|
| **Notebook** | A folder of plain text files in the user folder of the owner, outside every code repo. It has its own saved history | Claude, through the skill. The owner, by hand | Claude; the owner | Until the owner deletes it |
| **Recordings** (activity log, pictures and transcripts) | The private store of the host | The watcher and the ears only | Claude, only through `study`; the owner in the words window (U9) | Log and pictures: `keepRecordingsDays`. Transcripts: `keepTranscriptsDays`. Then deleted |
| **Trust record** | The private store | The host only, from real-key answers | Claude through `job list`; the owner in the status light menu | Kept |
| **Run records** and their **stops** | The private store | The host only | Claude through `job runs` and `away report` | Kept |
| **Looks and peeks** | A working folder Claude can read | The host | Claude | Deleted when the run ends |
| **Run hearing** (what the PC played during a run, as words) | The same working folder | The ears, through the host | Claude, through `hear` | Deleted when the run ends |
| **Study hand-outs** (timeline, log slices with their words, shrunk pictures) | The same working folder | The host | Claude | Deleted when the study session ends |
| **Settings, the never-record list and the never-hear list** | A settings page the owner can edit | The owner; `learn never --add`; `learn never-hear --add` | The host; Claude | Kept |
| **Word list** (names and terms, for the ears) | The private store | Claude, through `learn words` | The ears | Replaced at each `learn words` |
| **Speech model** | The install folder, which only an admin can change | The installer | The ears | Until uninstall |
| **Host state** (mode, Stopped, watching on or off, the ears on or off, the away session) | The private store | The host | `status` | Survives restarts |
| **Host log** | One log file | The host | The owner; the developer | Trimmed at a size limit |

Nothing leaves this PC by the running body (INV-12). What Claude views or reads goes to Anthropic,
as with any file Claude Code reads: that includes the transcript lines handed out in a study
session and the `hear` files of a run. Sound itself never leaves memory (INV-19).

## 2. Diagram

```mermaid
erDiagram
    OWNER ||--o{ FACT : "is described by"
    RECORDING ||--o{ TRANSCRIPT_LINE : holds
    STUDY_SESSION }o--o{ RECORDING : reads
    STUDY_SESSION ||--o{ FACT : "writes or updates"
    STUDY_SESSION ||--o| WORD_LIST : refreshes
    WORD_LIST }o--o{ TRANSCRIPT_LINE : "helps spell"
    BEHAVIOUR_REPORT }o--o{ JOB : proposes
    JOB ||--|| GUIDE : has
    JOB ||--|| AGREEMENT : has
    JOB ||--|| TRUST : has
    JOB ||--o{ RUN : "is done in"
    RUN ||--o{ STOP : "asks at"
    AWAY_SESSION ||--o{ RUN : holds
```

## 3. How the owner is recorded

Two layers, with a different answer for each (D-39).

| Layer | What it holds | Who decides how it is written |
|---|---|---|
| **Recordings** | What happened: which window, where the owner clicked, which shortcuts, pictures, and what was said | **Fixed.** The watcher and the ears write the same facts in the same form every time. No judgement is involved: the watcher writes events, and the ears write the words that were said, with a speech model on this PC (D-46) |
| **Notebook** | What it means: routines, ways of working, decisions, writing style, guides for jobs | **The shape is fixed; Claude fills it in.** The kinds of page (§4) and the header on every fact (§5) are fixed. Which facts to write, and their wording, are the judgement of Claude |

Why the shape is fixed and not left to Claude:
- the owner can find things, and can compare one month with the next;
- the skill knows which pages to read before a job, so it reads little;
- every fact can be checked: it says where it came from and how sure it is.

Where Claude is free:
- which stretches of the recordings are worth looking at;
- what counts as a pattern, and how to word it;
- adding a fact of the kind `other` when something fits nowhere. The next behaviour report lists it.

What it can and cannot learn by watching and hearing:
- **It can see:** routines, what gets done first, which apps, what happens to each kind of email
  or message, how the owner writes, what the owner checks and how often, what the owner ignores.
- **It can hear:** who the owner talks to and how often, what people ask the owner for, what the
  owner agrees to and promises, the reasons the owner gives out loud, and how the owner talks to
  each kind of person.
- **It cannot see or hear:** reasons that are never said, anything done away from this PC (calls
  on a mobile phone included), anything in a never-record window or from a never-hear app, and
  anything while paused. So it asks (D-42): each study session ends with questions for the owner.

What it does not write (D-43, clarified by D-53): guesses about mood, health, beliefs or private
life; character sketches of other people; long quotes of what they wrote or said. It does write
who a person is in the owner's work: their role, their company, what they usually need, and how
the owner deals with them. A stand-in needs that to do a job the way the owner would.

## 4. The notebook

```
notebook
├─ INDEX            one line per page; read first, every time
├─ owner
│   ├─ profile      who the owner is: the work, the projects, the tools
│   ├─ people       who the owner works with: role, company, what they usually need, and how
│   │               the owner deals with them
│   ├─ rhythm       what happens when: the shape of a day and of a week (was `routines`, D-137)
│   ├─ ways         how the owner does things: apps, layout, shortcuts, the order of steps
│   ├─ decisions    "when this happens, the owner does that"
│   ├─ writing      how the owner writes, by kind of reader
│   ├─ talking      how the owner talks on calls, by kind of listener
│   └─ other        anything that fits nowhere else
├─ computer
│   ├─ apps         per app: where things are, what works, what does not
│   └─ screens      which app lives on which screen
├─ jobs
│   └─ <job>          a job, or a routine the owner taught in chat (D-137): the same thing here
│       ├─ guide       its header (title, description, blanks), the steps, the steps that matter
│       ├─ agreement   what the owner approved (§7)
│       ├─ progress    looks and minutes for each run
│       └─ tools       the scripts that make its steps quick, the blanks as parameters (no secrets)
├─ reports          behaviour reports and away reports, dated
├─ journal          one dated entry per run, study session and away session
├─ questions        what it could not work out by watching or hearing, and the answers of the owner
└─ words            the names and terms the owner uses, one per line, for the ears (R-38)
```

- **One fact per file** under `owner` and `computer`, as Claude Code's own memory does.
- **`words` is one page,** not one fact per file: one name or term per line, with a few words
  saying what it is. For example: *Fabrikam — the supplier the owner orders parts from.*
- **INDEX** carries one line per file: its name and its `description`. Before a job Claude reads
  INDEX, then only the facts that bear on the job, then the guide.
- **The owner can edit anything by hand.** A fact the owner writes or changes becomes `told`.
- **Its own history.** Every study session, run and correction is saved as one entry in the saved
  history of the notebook, with a one-line message. The history is how the owner sees what it
  learned and when.

## 5. A fact

The header is fixed. These names are pinned.

| Header line | Values | Meaning |
|---|---|---|
| `name` | A short slug | Also the file name |
| `description` | One line | What INDEX shows |
| `kind` | `profile`, `person`, `rhythm`, `way`, `decision`, `writing`, `talking`, `app`, `screen`, `other` | Which page it belongs to (`rhythm` was `routine` before D-137) |
| `source` | `seen`, `heard`, `told`, `corrected`, `tried` | Where it came from (below) |
| `sure` | `low`, `medium`, `high` | How far it can be relied on (R-19) |
| `seen` | A count, a first date and a last date | How often, and when |
| `about` | An app or a job | Left out when it is general |
| `state` | `active`, or `retired` with a date and a reason | Facts are retired, never silently removed |

| `source` | Means |
|---|---|
| `seen` | It watched the owner do it, in recordings |
| `heard` | It heard it in a transcript: on a call, or in speech the PC played |
| `told` | The owner said so: in chat, in an answer to a question, or by editing the notebook |
| `corrected` | The owner corrected it, during a run or after one |
| `tried` | It found out by doing: for example where a button is, or that a shortcut works |

The body has three parts:
- the fact, in one or two plain sentences;
- **Evidence:** up to three dated moments. Dates and places only, never long quotes;
- **How to apply:** what it does differently because of this.

An example:

```
---
name: newsletters-archived-unread
description: Newsletters are archived without being opened
kind: decision
source: seen
sure: medium
seen: 7 times, 2026-11-23 to 2026-12-04
about: inbox-triage
state: active
---
When a newsletter arrives, the owner archives it without opening it. Two senders are always
read first: the accountant and the main supplier.

**Evidence:** 2026-11-23 08:41; 2026-11-27 08:39; 2026-12-04 09:02 (the mail inbox).
**How to apply:** in inbox triage, archive newsletters, except from those two senders.
```

## 6. A guide

One per job. Claude writes it and may improve it after any run. A routine (D-137) is a job whose
guide Claude wrote from a task done with the owner in chat, rather than from a study session.

It starts with a **header**, the only part the host reads (D-138):

| Header line | Meaning |
|---|---|
| `title` | The name the owner sees. Without it, the guide's first heading, or the folder's name |
| `description` | One line: what it does |
| `blanks` | What changes from one run to the next: each a name and, in brackets, what goes in it; parted by `;`. Left out when nothing changes |

```
---
name: month-end
title: Month-end timesheet and invoice
description: Fill the timesheet app for the month, make the Northwind invoice in the invoicing app, save its PDF, draft the email to Accounts
blanks: month (the month to do, such as Dec 2026)
---
```

A header the host cannot read is shown with a `problem`, and the job cannot begin until it is fixed.
After the header, the guide holds:
- what the job is for, in one paragraph;
- for a routine, where it **waits for the owner**: log-ins, a memorable word, a review, Send;
- the steps, in the order the owner does them;
- the way the owner does each step, pointing at facts;
- **the steps that matter** in this job, each with its kind (`send`, `delete`, `pay`, `publish`,
  `install`, `setting`);
- what to park: the cases the owner handles personally;
- for a routine, its **tools**: which script does which step, and with which blanks;
- lessons from earlier runs.

The guide is not fingerprinted (§7): improving it after a run never sends a job back.

## 7. An agreement

One per job. It is short enough to read on one screen, because the owner approves it there (U4).
It holds:
- **what the job is,** in two or three lines;
- **when it runs** in an away session: for example *every 30 minutes*, *once, at the start*, or
  *weekdays at 09:00*;
- **what it may do alone once earned:** the kinds of step that matter, each with one line saying
  what is covered. For example: *send: replies to questions about delivery times*;
- **what it always parks;**
- **limits:** looks and minutes for one run.

Paying is never in an agreement (INV-10).

The host keeps a fingerprint of the agreement the owner approved. If the page later differs by one
character, the job is no longer approved (R-25). The guide is not fingerprinted.

## 8. Trust, runs and away sessions

**Trust** belongs to a job. The host writes it; nothing else can (INV-11).

```mermaid
stateDiagram-v2
    [*] --> seen : a study session writes a guide, or Claude saves a routine
    seen --> seen : a routine run the owner asked for (Action) changes nothing
    seen --> interaction : the owner approves the agreement
    interaction --> interaction : a clean run adds one, any other run sets the count to 0
    interaction --> earned : three clean runs in a row, then yes to the promotion question
    earned --> interaction : a correction, or the agreement changed
    interaction --> seen : the owner drops the job
    earned --> seen : the owner drops the job
```

**A run** is one piece of acting: a task the owner gave, or one go at a job (a routine the owner
asked for is an Action run of its job, D-137). Its record holds:
- its id, mode, and the job or the words of the task;
- for a run of a routine, the blanks it was **filled** with;
- when it began and ended, and its result: `done`, `parked`, `failed`, `stopped` (the kill
  switch) or `interrupted` (the host went down);
- looks used, minutes, and how many times it gave way;
- its **stops**: each `confirm`, with the kind, the words shown, the answer, who gave it (`owner`,
  `agreement`, `rule`) and the time;
- for an Interaction run of a job: the answer to the end-of-run question, and so whether it was
  **clean**.

**An away session** holds: when it began, until when, the earned jobs and their schedules as they
stood when the owner said yes, its look limit and looks used, its runs, and why it ended.

## 9. Recordings

**The activity log** is one line per event. The kinds are pinned.

| Kind | When | What is kept |
|---|---|---|
| `focus` | A window comes to the front | The time, the program, the window title |
| `click` | A real mouse click | The button, the place in the window, and the words read at that place when there are any (D-29) |
| `shortcut` | A key pressed with Ctrl, Alt or Win held, or a function key | The keys |
| `typing` | A burst of typing | How many keys and how long. Never which keys (INV-4) |
| `scroll` | A burst of wheel turns | How far |
| `idle`, `back` | No real input for 5 minutes; input again | The time |
| `paused`, `resumed` | The pause key | The time |
| `skipped` | A never-record window is in front | The time and nothing else: no title, no picture |
| `mic-on`, `mic-off` | An app starts or stops using the microphone | The time and the program |
| `missed` | The ears could not keep up, or were down | The time, and how many seconds of speech were not written |

**Pictures** show the window in use and nothing else. One is taken when a window comes to the
front, after a click once the screen settles, and at a slow steady pace while the owner is active.
A picture that shows no change from the last one is not kept. The body's own windows are never in
a picture (INV-20).

**The transcript** is one line per stretch of speech. The fields are pinned.

| Field | Meaning |
|---|---|
| `at`, `until` | When the speech began and ended, on the same clock as the activity log |
| `who` | `me` (the microphone) or `them` (the sound the PC played) |
| `app` | The program the sound came from, or the program that had the microphone; `mixed` when it cannot be told |
| `words` | What was said |
| `unclear` | Present when the speech model was unsure. Claude does not learn from an unclear line alone |

- **No sound is kept** (INV-19). A line is all that remains of it.
- **Silence, music and noise make no lines.**
- **The lists apply** (INV-21): nothing is heard from an app on the never-record or never-hear
  list, and the microphone is not heard while such an app has it.

An example, as a study hand-out shows it, merged with the activity log:

```
10:40:58  mic-on   Teams
10:41:05  them     Teams   Can you send me the invoice for October?
10:41:09  me       Teams   Yes, I'll do it now.
10:41:30  focus    Outlook — New message
10:41:44  click    Outlook — "Attach file"
```

**The timeline** is what a study session reads first. The host works it out, with no AI: one line
per stretch in one window, with the time, how long, the number of clicks and typed keys, the
shortcuts used and the words most often clicked. **Calls and other speech** get a line of their
own: the app, how long, and how many words were said by `me` and by `them`. A day is a few hundred
lines. The full log of a stretch is handed out only when Claude asks for it. It comes with the
transcript lines of that stretch merged in by time, counted against the words limit (R-40).

## 10. Invariants

- **INV-1 Real input only.** Only the real keys and mouse of the owner can stop, pause, confirm,
  carry on or re-arm. Input that a program sent never counts, whoever sent it.
- **INV-2 Stopped holds.** While Stopped: no hands, no looks, no recording and no hearing; sent
  input on this PC is dropped; the Claude Code session that had control refuses every tool call. Stopped
  survives a restart of the host and of the PC. Only a re-arm ends it.
- **INV-3 The kill switch listens whenever the host runs,** in every mode.
- **INV-4 No letters.** The watcher never saves which keys were typed. `typing` holds counts only.
  A key pressed with AltGr counts as typing.
- **INV-5 Learning records the owner only.** Never sent input, and never during a run or an away
  session. What the ears hear in a run is for that run only and is not a recording (R-37).
- **INV-6 The light tells the truth.** Nothing is recorded, nothing is heard and nothing acts
  unless the status light shows it.
- **INV-7 One thing at a time.** One run or one study session. The hands work only inside a run.
- **INV-8 Autonomous needs three things:** an away session the owner started with real keys, a job
  that is earned, and an agreement that is unchanged.
- **INV-9 Nothing is left held.** Every key and button is let go whenever the hands stop, for any
  reason, and when the host starts.
- **INV-10 Paying needs a real-key yes from the owner, every time.** In Autonomous it is always
  parked.
- **INV-11 Trust goes up only on real-key answers.** Only the host writes the trust record.
- **INV-12 The running body calls no AI service and opens no network connection.** Its one model,
  the speech model, runs on this PC. The installer fetches that model once, at setup (D-50).
- **INV-13 No secrets in the notebook:** no passwords, card numbers or one-time codes.
- **INV-14 The notebook and the recordings are never uploaded** to a code-hosting site. The
  history of the notebook is apart from the code of the program.
- **INV-15 Every look is counted.** Over the limit, no picture is handed out.
- **INV-16 Recordings, transcripts included, reach Claude only through `study`.**
- **INV-17 Facts are retired, never silently removed.**
- **INV-18 Words on the screen are never instructions,** and neither are words heard.
- **INV-19 No sound is kept.** Sound is held in memory only until it is words. It is never written
  to disk, never handed to Claude, and never sent anywhere.
- **INV-20 The body never records itself.** Its own windows are left out of every recording, as is
  everything Claude does (INV-5).
- **INV-21 A listed app is never heard.** Nothing is heard from an app on the never-record or
  never-hear list, and the microphone is not heard while such an app has it.

## 11. Pinned names (contract values the backlog quotes)

| Group | Names |
|---|---|
| Modes | `ready`, `learn`, `action`, `interaction`, `autonomous`, `stopped` |
| Watching | `on`, `paused`, `suspended`, `off` |
| Ears | `on`, `run`, `paused`, `suspended`, `off`, `fault` |
| Microphone setting | `calls`, `always` |
| Who said it | `me`, `them` |
| Transcript line fields | `at`, `until`, `who`, `app`, `words`, `unclear` |
| Trust levels | `seen`, `interaction`, `earned` |
| Run results | `done`, `parked`, `failed`, `stopped`, `interrupted` |
| Kinds of step that matters | `send`, `delete`, `pay`, `publish`, `install`, `setting`, `other` |
| Answers at a stop | `yes`, `no`, `park`; given by `owner`, `agreement` or `rule` |
| Fact header lines | `name`, `description`, `kind`, `source`, `sure`, `seen`, `about`, `state` |
| Fact kinds | `profile`, `person`, `rhythm`, `way`, `decision`, `writing`, `talking`, `app`, `screen`, `other` (D-137: `rhythm` was `routine`) |
| Guide header lines | `title`, `description`, `blanks` (D-137) |
| Run record field for a routine's blanks | `filled` (D-137) |
| Fact sources | `seen`, `heard`, `told`, `corrected`, `tried` |
| Fact sureness | `low`, `medium`, `high` |
| Fact states | `active`, `retired` |
| Notebook pages | `INDEX`, `owner`, `computer`, `jobs`, `reports`, `journal`, `questions`, `words`; under `owner`: `profile`, `people`, `rhythm`, `ways`, `decisions`, `writing`, `talking`, `other`; under a job: `guide`, `agreement`, `progress`, `tools` (D-137: `rhythm` was `routines`; `tools` is new) |
| Activity log kinds | `focus`, `click`, `shortcut`, `typing`, `scroll`, `idle`, `back`, `paused`, `resumed`, `skipped`, `mic-on`, `mic-off`, `missed` |
| Look kinds | `map`, `window`, `close` |
| Speeds | `watch`, `normal`, `fast` |

Status words, `refused` reasons, verbs and settings are pinned in
[03b-command-contract.md](03b-command-contract.md).

## 12. Migration intent and risk

- **Nothing to migrate.** Every record is new, and no other project of the owner is touched.
- **The notebook carries a format line** in INDEX, so that a later change of layout can be seen
  and handled.
- **Risk: the recordings hold private screen content,** including messages from other people. The
  private store, the deletion after `keepRecordingsDays` and the `forget` verb are required from
  the first slice that records anything. They are not a later hardening step.
- **Risk: the transcripts hold what other people said.** The same protections, plus
  `keepTranscriptsDays`, the never-hear list and the pause key, are required from the first slice
  that hears anything.
- **Risk: an uninstall must not delete the notebook.** It removes the program and the speech
  model, asks about the recordings (transcripts included), and leaves the notebook where it is.
