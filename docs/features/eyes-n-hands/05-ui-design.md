# eyesNhands — UI Design

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears: *hearing* on the light, ears notices, the words window (U9);
the installer's setup screen (U10).
**Amended:** 2026-12-01 — routines (D-137): the routine and its blanks on the light (U1), *Routines*
in the menu (U8), the Routines window (U11).

eyesNhands has very little to look at: a status light, a few small cards that ask a question, some
notices, a small window that shows the words as they are heard, and the installer. Everything else
happens in the Claude Code chat. There is no design canvas for it. The wireframes below are the
design.

## 1. Simple first

- **Small.** Nothing here is a window the owner has to manage.
- **Always on top, and never takes the keyboard.** What the owner is typing is never swallowed by
  a card, and what Claude types can never land in one.
- **Real input only** (INV-1). A card is answered by a key combination on the real keyboard, or
  by a real mouse click on its button. Input that a program sent is ignored.
- **Plain words.** Each card says what will happen in one sentence.
- **The light tells the truth** (INV-6). It cannot be hidden while anything records or acts.
- **Colours and type** follow the light or dark setting of Windows. Each state has its own colour
  and its own word, so that colour is never the only signal.

## 2. The keys of the owner

These are the defaults (D-38). The owner can change them in the settings. Every one works only
from the real keyboard.

| Keys | What they do | When |
|---|---|---|
| **Esc, three times** within a second and a half | Stop everything | Always |
| **Ctrl+Alt+Y** | Yes; carry on | A card is showing, or the run is paused |
| **Ctrl+Alt+N** | No; end this run; I am back | A card is showing, or the run is paused |
| **Ctrl+Alt+P** | Pause or un-pause watching and hearing | Learn mode |
| **Ctrl+Alt+R** | Re-arm | Stopped |

Combinations are used, and not single letters, so that nothing is answered by accident while the
owner is typing.

## 3. U1 — The status light

A small pill at the top centre of the main screen. The owner can drag it to another edge.

```
  ┌─────────────────────────────┐
  │ ●  Learn — watching         │
  └─────────────────────────────┘

  ┌─────────────────────────────────────────────┐
  │ ●  Learn — watching · hearing Teams         │
  └─────────────────────────────────────────────┘

  ┌─────────────────────────────────────────────┐
  │ ●  Action — write a poem in Notepad   12/80 │
  └─────────────────────────────────────────────┘

  ┌─────────────────────────────────────────────┐
  │ ●  Action — month-end · Dec 2026      12/80 │
  └─────────────────────────────────────────────┘

  ┌─────────────────────────────────────────────┐
  │ ■  STOPPED      Ctrl+Alt+R to re-arm        │
  └─────────────────────────────────────────────┘
```

| State | Shows | Colour |
|---|---|---|
| Ready | *Ready*. After ten seconds it shrinks to a small icon by the clock | Grey |
| Learn, watching | *Learn — watching*, with a recording dot | Red dot |
| Learn, watching and hearing speech | *Learn — watching · hearing* and the app, while speech is being turned into words | Red dot |
| Learn, ears off | *Learn — watching · ears off* | Red dot |
| Learn, paused | *Learn — paused*. Watching and hearing are both paused | Hollow dot |
| Action | *Action*, the task in a few words — or the routine, then the blanks it was filled with — looks used and the limit; *· hearing* while the PC plays speech | Green |
| Interaction | *Interaction*, the task or job, looks used and the limit; *· hearing* as in Action | Amber |
| Waiting for the owner | *Waiting for you* | Amber, pulsing |
| Paused after giving way | *Paused — you have the mouse* | Amber outline |
| Autonomous | *Autonomous*, the job; or *waiting for the next job*, and the end time; *· hearing* as in Action | Purple |
| Stopped | *STOPPED*, and how to re-arm. The whole pill changes colour | Red |
| A fault | *Cannot hear the keyboard*, *Watching is off: disk full*, or *Ears off:* and the reason | Red outline |

- *hearing* is a word on the pill, not only a colour, so it can be read at a glance (INV-6).
- Clicks pass through the pill to whatever is under it, except on its small handle.
- A real click on the handle opens the menu (U8).

## 4. U2 — The ring around the pointer

While the hands move the pointer, a thin ring shows around it. It goes when the hands stop. Its
only purpose is to let the owner follow what is happening (D-9).

## 5. U3 — The on-screen question

Shown by `confirm` in Interaction and Action mode.

```
  ┌────────────────────────────────────────────────────────┐
  │  eyesNhands asks                                 SEND  │
  │                                                        │
  │  Send this reply to Sam about the delivery date?       │
  │                                                        │
  │  [ Yes   Ctrl+Alt+Y ]            [ No   Ctrl+Alt+N ]   │
  └────────────────────────────────────────────────────────┘
```

- It sits at the lower right of the screen in use, clear of the middle of the window in front, so
  that the owner can read what is about to be sent. It can be dragged.
- The label at the top right is the kind of step. A `pay` step shows **PAY** in red.
- It stays until it is answered. There is no countdown, and silence is never a yes (E31).

## 6. U4 — Approving an agreement

Shown by `body job agree`. It is the one larger card, because the owner has to read the whole
agreement (02 §7).

```
  ┌──────────────────────────────────────────────────────────────┐
  │  Hand over this job?                          Inbox triage   │
  │                                                              │
  │  What it is     Sort the morning email: archive newsletters, │
  │                 flag anything from a customer, draft replies │
  │  When           Every 30 minutes while you are away          │
  │  Alone it may   send — replies about delivery times          │
  │  Always parks   refunds, complaints, anything about money    │
  │  Limits         40 looks and 10 minutes a run                │
  │                                                              │
  │  It will ask before every step that matters until you have   │
  │  approved three runs in a row.                               │
  │                                                              │
  │  [ Approve   Ctrl+Alt+Y ]            [ Not now   Ctrl+Alt+N ]│
  └──────────────────────────────────────────────────────────────┘
```

## 7. U5 — The end of a run, and promotion

The same small card as U3, with different words.

- **End of an Interaction run of a job:** *Did it do this the way you would?* Yes / No.
- **After the third clean run in a row:** *Let it do "Inbox triage" alone while you are away?*
  Yes / Not yet.

## 8. U6 — Going away and coming back

```
  ┌──────────────────────────────────────────────────────────────┐
  │  Leave it in charge until 18:00?                             │
  │                                                              │
  │  It will do    Inbox triage — every 30 minutes               │
  │                Order check — once, at 14:00                  │
  │  Waiting       PCN check (not earned yet)                    │
  │  Limit         400 looks                                     │
  │                                                              │
  │  Paying always waits for you. Esc three times stops it.      │
  │                                                              │
  │  [ Yes, go   Ctrl+Alt+Y ]              [ No   Ctrl+Alt+N ]   │
  └──────────────────────────────────────────────────────────────┘
```

When the owner touches the mouse or keyboard during an away session:

```
  ┌────────────────────────────────────────────────────────┐
  │  Are you back?                                         │
  │                                                        │
  │  [ I am back   Ctrl+Alt+N ]   [ Carry on   Ctrl+Alt+Y ]│
  └────────────────────────────────────────────────────────┘
```

If it is left alone for five minutes, it carries on (R-9).

## 9. U7 — Notices

Short lines that show beside the status light and need no answer, except where a key is named.

| When | Words |
|---|---|
| The kill switch was used | *Stopped. Nothing will act until you re-arm: Ctrl+Alt+R.* |
| Re-armed | *Ready. Nothing restarts by itself.* |
| It gave way | *Paused — you have the mouse. Ctrl+Alt+Y to carry on, Ctrl+Alt+N to end.* |
| Watching paused | *Watching is paused. Ctrl+Alt+P to start again.* |
| A never-record window is in front | *Not recording this window.* |
| The look limit is reached | *Look limit reached. It has stopped.* |
| It is stuck | *Waiting for you — see Claude Code.* |
| The host restarted | *eyesNhands restarted.* |
| An away session ended | *Away session over: 5 runs done, 1 parked. See Claude Code for the report.* |
| The listener failed | *Cannot hear the keyboard. Stopped.* |
| The speech model is missing or changed | *Ears off: the speech model is missing. Run the installer again.* |
| The ears fell behind (at most once an hour) | *The ears fell behind: <n> minutes were not written.* |
| The ears failed three times in an hour | *Ears off after three failures. Turn them on again from the menu.* |
| There is no microphone | *No microphone: only the PC's sound is heard.* |

`body notify` can show other short lines from Claude.

## 10. U8 — The menu of the status light

Opened by a real click on the handle of the pill.

- Start watching / Stop watching
- Pause watching and hearing
- Ears on / Ears off
- Show the words (U9)
- Re-arm (only when Stopped)
- End this run
- End the away session
- Routines — opens the Routines window (U11). It replaced *Jobs and trust*, a one-line notice of each
  job's trust (D-137)
- Open the notebook
- Settings
- Quit eyesNhands (the kill switch stops listening; the owner is warned)

## 11. U9 — The words window

Opened only from the menu, by a real click. It shows the words as they are heard.

```
  ┌──────────────────────────────────────────────────────────────┐
  │  Words heard          ‹  Fri 21 Nov  ›     [ Save this day ] │
  │                                                              │
  │  10:41:05  them · Teams   Can you send me the invoice for    │
  │                           October?                           │
  │  10:41:09  me   · Teams   Yes, I'll do it now.               │
  │  10:41:20  them · Teams   unclear: …the delivery on Friday   │
  │  10:52:30  — missed 40 seconds: the ears fell behind —       │
  │                                                              │
  │  ● hearing Teams                                             │
  └──────────────────────────────────────────────────────────────┘
```

- Today's lines appear as they are written, newest at the bottom. Scrolling up stops the
  following; scrolling back to the bottom starts it again.
- The arrows step through the days still kept (R-39).
- **Save this day** writes the lines of the day shown to a text file where the owner chooses.
- **Real input only** (INV-1). Like the cards, it ignores input that a program sent, so Claude
  cannot read the words through it or save them. Claude reads words only through `study` and
  `hear`.
- `unclear` lines are marked with the word, not only a paler colour.
- It never takes the keyboard while closed, and it is never in a recording (INV-20).
- Closing it changes nothing. Hearing goes on.

## 11b. U11 — The Routines window

Opened only from the menu, by a real click (D-137). It shows the routines and jobs the notebook has
guides for. It is read-only: the brain is Claude Code, so nothing here starts a run.

```
  ┌──────────────────────────────────────────────────────────────────────────────┐
  │  Routines                                                                    │
  │  Your routines. To add one, after a task say in Claude Code:                 │
  │  "Save this as a routine called …".                                          │
  │ ┌───────────────────────────────────┬──────────────────────────────────────┐ │
  │ │ Routine            Last run  Runs │ Month-end timesheet and invoice      │ │
  │ │ Inbox triage       never        0 │ month-end — Fill the timesheet app,  │ │
  │ │▌Month-end time…    1 Dec 2026   2 │ make the Northwind invoice, …        │ │
  │ │                                   │                                      │ │
  │ │                                   │ Ask Claude: Run month-end for <month>│ │
  │ │                                   │ Blanks:  month — the month to do     │ │
  │ │                                   │ Trust:  it runs when you ask         │ │
  │ │                                   │                                      │ │
  │ │                                   │ Runs, newest first                   │ │
  │ │                                   │   Mon 1 Dec 2026 09:00 · month=Nov … │ │
  │ │                                   │ Steps                                │ │
  │ │                                   │   1. The timesheet app — …           │ │
  │ └───────────────────────────────────┴──────────────────────────────────────┘ │
  │  [ Copy the words for Claude ]  [ Edit the steps ]  [ Open its folder ]      │
  └──────────────────────────────────────────────────────────────────────────────┘
```

- **The list:** each routine's title, when it last ran (in any mode), and how many runs it has.
- **The detail:** its name and one line about it; *Ask Claude:* the words to say; its blanks with
  what goes in each; its trust in plain words (*it runs when you ask*, *handed over: it asks before
  each step that matters (2 of 3 clean runs in a row)*, *earned: it may do this alone while you are
  away*); its runs, newest first, each with the blanks it was filled with, the result, the minutes
  and the looks (the mode only when it was not Action); then its steps, as the guide has them. A
  guide whose header has a problem says so.
- **Copy the words for Claude** puts *Run month-end for <month>* on the clipboard, to paste into
  Claude Code. **Edit the steps** opens the guide as the owner would open it; **Open its folder**
  opens the routine's folder. Both open as the owner, never with the host's admin rights.
- **Real input only** (INV-1): the buttons act only on the owner's own click or key. Unlike U9 it
  does not drop a program's clicks on its area, because it shows nothing Claude cannot read in the
  notebook (D-141).
- It is never in a picture or a recording (INV-20). It reads the notebook again each time it comes
  to the front.

## 12. U10 — Setup

The installer's own window (01 §2). It shows what it is doing, then hands over to Claude Code.

```
  ┌──────────────────────────────────────────────────────────────┐
  │  Setting up eyesNhands                                       │
  │                                                              │
  │  ✓ The body                                                  │
  │  ✓ Claude Code: the skill, its hooks and the allow rule      │
  │  ● The ears: fetching the speech model      312 / 574 MB     │
  │    Then a short speed test, to pick the model for this PC    │
  │                                                              │
  │  Nothing is watched or heard until you turn Learn on.        │
  │                                                 [ Cancel ]   │
  └──────────────────────────────────────────────────────────────┘
```

| Outcome | Words |
|---|---|
| Done | *Ready. In Claude Code, type: You have control of my PC: …* |
| The smaller model was picked | *This PC keeps up better with the smaller speech model, so the ears use that one.* |
| Too slow for either model | *This PC is too slow for the ears to keep up, so they are off. You can still turn them on.* |
| The model could not be fetched | *The eyes and hands are ready. The ears could not fetch the speech model; run this installer again to try once more.* |

## 13. What is not a screen

- **The behaviour report, the away report and the progress of each job** are pages in the
  notebook, shown in the Claude Code chat. They are not windows of the body host. The Routines
  window (U11) shows each routine's runs from the host's own run records.
- **Picking jobs, saving, running and changing routines, correcting, and asking for a study
  session** happen in chat.

## 14. Pinned wording

The backlog quotes these words exactly.

| Where | Words |
|---|---|
| U3, the title | *eyesNhands asks* |
| U5, end of run | *Did it do this the way you would?* |
| U5, promotion | *Let it do "<job>" alone while you are away?* |
| U4, the title | *Hand over this job?* |
| U6, going away | *Leave it in charge until <time>?* |
| U6, coming back | *Are you back?* |
| U1, Stopped | *STOPPED — Ctrl+Alt+R to re-arm* |
| U1, giving way | *Paused — you have the mouse* |
| U1, asking | *Waiting for you* |
| U6, the fixed line | *Paying always waits for you. Esc three times stops it.* |
| U1, hearing | *hearing <app>* |
| U9, the title | *Words heard* |
| U10, the fixed line | *Nothing is watched or heard until you turn Learn on.* |
| U8, the menu entry (D-137) | *Routines* |
| U11, the title (D-137) | *Routines* |
| U11, the buttons (D-137) | *Copy the words for Claude*, *Edit the steps*, *Open its folder* |
