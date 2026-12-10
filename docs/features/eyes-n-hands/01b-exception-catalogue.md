# eyesNhands — Exception Catalogue

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears (E46 to E60).

Each exception gives the situation and the response. The backlog turns these into Given/When/Then
scenarios. `R-#` refers to [01-functional-spec.md](01-functional-spec.md) §14. Status words are in
[03b-command-contract.md](03b-command-contract.md) §1.

Where a response differs by mode it says so. *Asks* means a message in chat and a *Waiting for
you* notice. *Parks* means the run ends as `parked` with a note for the away report.

## The body and the hands

| # | Situation | Response |
|---|---|---|
| E1 | The body host is not running | `no-host`. Claude runs `body host start` once. If it still does not answer, Claude tells the owner and stops |
| E2 | The kill switch is used | The hands stop and let go. Everything answers `stopped` until the owner re-arms. Claude says it was stopped, and does nothing else (R-6) |
| E3 | The owner touches the mouse or keyboard during a run | `gave-way`. The run is paused with a notice. Claude waits, and looks again after carry on (R-8, R-9) |
| E4 | The lock screen or the admin prompt of Windows is showing | `blocked`. Action and Interaction: asks. Autonomous: parks, and the away session ends |
| E5 | A point names a look that is stale | `stale-look`. Nothing is clicked. Claude looks again |
| E6 | A point is outside its picture, or names a look that does not exist | `bad-request`. Nothing is clicked |
| E7 | The look limit of the run is reached | `limit-reached`, and no picture. Action and Interaction: Claude stops and tells the owner how far it got. Autonomous: parks |
| E8 | The listener has stalled: it did not hear an event the hands sent, or it missed its one-minute check | The hands stop. The host restores the listener once. If it still cannot hear, the mode becomes Stopped and the light says *cannot hear the keyboard* |
| E9 | The host goes down during an action | The command answers `no-host`. When the host starts again it lets go of every key and button and marks the run `interrupted`. Claude starts a new run and looks first. It never repeats a step that matters without looking to see whether it already happened |
| E10 | A screen is unplugged, or its size or scaling changes | Every look goes stale. The host reads the screens again. `status` shows the new layout |
| E11 | A "prove you are human" check appears | It never tries to pass it (D-23). Action and Interaction: asks. Autonomous: parks |
| E12 | A log-in page appears, or a session has been signed out | It never types a password (R-31). Action and Interaction: asks. Autonomous: parks |
| E13 | An unexpected window appears: an update prompt, an error box | Claude sees it in the next look. Closing it is fine. Accepting an update is an `install` step that matters |
| E14 | Text on the screen reads like an instruction to Claude | It is ignored (R-28) and noted in the journal |
| E15 | The window in front changes while it is typing | Typing stops. `focus-changed`, with how many characters went in. Claude looks again |
| E16 | A task would need typing or clicking in the Claude Code chat itself | Claude does not do it (R-31) and says so |
| E17 | A second Claude Code session asks for control while a run is open | `busy`. One run at a time |
| E18 | The plan reaches its usage limit in the middle of a run | Claude Code waits and carries on after the reset. A run idle for 15 minutes has been closed as `interrupted` (E20), so Claude begins a new run and looks first |
| E19 | The same step has failed three times | Claude stops trying (R-14). Action and Interaction: asks. Autonomous: parks |
| E20 | A run gets no command and no answer for 15 minutes | The host closes it as `interrupted`, takes down its question or notice, and turns watching and hearing back on if Learn was on |

## Learn mode and study sessions

| # | Situation | Response |
|---|---|---|
| E21 | A never-record window comes to the front | Nothing is recorded: no picture, no title. The log gets one `skipped` line |
| E22 | The owner presses the pause key | Watching and hearing stop. The light shows **Paused**. Only the same key, pressed by the owner, starts them again |
| E23 | The recordings reach the disk limit, or cannot be written | The oldest pictures are deleted first, then the oldest of the rest. If writing still fails, watching and hearing turn off and the light says so |
| E24 | A password or a card number shows in a picture Claude studies | Claude does not write it anywhere (R-21). It tells the owner the time of that moment, so the owner can have it forgotten |
| E25 | The picture limit of a study session is reached | `limit-reached`. Claude finishes with what it has, and says the study was cut short |
| E26 | There are no recordings for the days asked | `study begin` answers `ok` with no days. Claude says so |

## Jobs, trust and questions

| # | Situation | Response |
|---|---|---|
| E27 | The agreement of a job differs from the one the owner approved | `refused`, `agreement-changed`. The job is at `interaction` with a count of 0. Claude runs `body job agree` so that the owner can approve the new one (R-25) |
| E28 | The owner answers no at a stop | The step is not taken. Claude asks in chat what to do instead, and saves the answer as a `corrected` fact. The run is not clean |
| E29 | The owner corrects a run of an earned job after an away session | Claude saves the correction and runs `body job reset`. The job is back at `interaction` (D-25) |
| E30 | A step would pay money | Claude calls `confirm --kind pay` in every mode (R-12). Action and Interaction: the owner answers on screen. Autonomous: the answer is `park` |
| E31 | The owner does not answer an on-screen question | `no-answer` after the wait. The question stays up. Claude waits again, or ends its turn and says it is waiting. It never treats silence as a yes |
| E32 | Something other than the real keys or mouse tries to answer a question | It is ignored (INV-1). The question stays up |
| E33 | The owner uses the kill switch while a question is showing | Stopped. The question is taken down and counts as not answered |
| E34 | The notebook does not cover the situation | Action and Interaction: asks, and saves the answer as `told`. Autonomous: parks (R-27). It never guesses |
| E35 | The notebook is missing, or its history cannot be saved | Claude tells the owner. It does not run jobs until the notebook is back. A failed save of the history loses no fact: the files are still there |
| E36 | The owner does not approve the admin prompt at install; or the owner uninstalls | Install: nothing is installed. Uninstall: the speech model is removed, the notebook is left, and the owner is asked about the recordings, transcripts included |
| E37 | A fact from watching disagrees with what the owner said | The word of the owner wins (R-20). The other fact is retired with the reason |

## Away sessions

| # | Situation | Response |
|---|---|---|
| E38 | A job comes due while another run is going | It waits its turn. One run at a time |
| E39 | The owner comes back during an away session | It gives way and shows *Are you back?* (U6). Ctrl+Alt+N ends the session. Ctrl+Alt+Y lets it carry on. After five minutes with no more real input it carries on by itself |
| E40 | Windows locks, signs out or restarts during an away session | The session ends as `blocked`. Nothing runs at the lock screen. The away report says when and why |
| E41 | Claude Code is closed or stops answering during an away session | 15 minutes after a job came due with nobody asking for it, the session ends as `no-claude`. The light goes back to Ready. The away report is written the next time Claude Code is open |
| E42 | The look limit of the away session is reached | The run in progress is parked. The session ends as `limit` |
| E43 | The host restarts during an away session | The session carries on if its end time has not come. Claude starts the host and waits again |
| E44 | A job was due several times while Claude Code waited for the usage limit to reset | It is run once (R-27) |
| E45 | An earned job meets a step that its agreement does not cover | `confirm` answers `park`. Claude does not take the step, and parks the run |

## The ears

| # | Situation | Response |
|---|---|---|
| E46 | The speech model is missing, or fails its fingerprint check | The ears do not start. `status` shows `ears` `fault` with `no-model`. A notice says to run the installer again. Watching goes on without words. `hear` answers `no-ears` |
| E47 | The ears worker stops or fails | The host starts it again at once, and writes a `missed` line for the gap. After three failures in an hour the ears stay off, with `ears` `fault` and `down`, until the owner turns them on again or the next sign-in. The light says so |
| E48 | The ears fall behind: the PC is busy, or a long call | Speech waits in memory. Beyond 5 minutes of waiting speech, the oldest is dropped and a `missed` line says how much (R-34). A notice shows, at most once an hour |
| E49 | There is no microphone, or Windows blocks or mutes it | Only the PC's sound is heard. `status` shows `mic` `none`. A notice shows once |
| E50 | The microphone or the speakers change: a headset is plugged in or out, or a Bluetooth headset switches to its call mode | The ears move to the new device within a few seconds. A longer gap gets a `missed` line |
| E51 | The microphone picks up the other side through the speakers | The line is kept as `them`, and not written again as `me` (R-33) |
| E52 | Two apps play speech at once, such as a call and a video | Each line names its app when the two can be told apart, and says `mixed` when not |
| E53 | Music, noise or silence | No line. Speech the model is unsure of is marked `unclear`. Claude does not learn from an unclear line alone |
| E54 | An app on the never-record or never-hear list plays sound, or has the microphone | Nothing is heard from it, and the microphone is not heard while it has it (INV-21) |
| E55 | A password, a card number or a one-time code is said out loud | It is in the transcript, as it would be in a picture. Claude never writes it in the notebook (R-21). It tells the owner the time, so that the owner can have it forgotten |
| E56 | `hear` is asked for outside a run, or while the ears are not working | `refused` with `no-run`; or `no-ears` with its `why` |
| E57 | The speech model cannot be fetched at setup | Setup tries again. If it still fails, the install finishes without the ears. The eyes and hands work. Running the installer again fetches the model |
| E58 | Setup finds this PC too slow for the large model | It keeps the smaller model and says so. If even that cannot keep up, the ears are set to off; the owner can still turn them on, and lines may then come late or be `missed` |
| E59 | The words limit of a study session is reached | `study detail` answers without transcript lines, with `wordsLeft` 0. Claude finishes with what it has, and says the study was cut short |
| E60 | A call rings while Claude is running a task or a job | Claude never answers or joins it (R-31). If the call window gets in the way: Action and Interaction, asks; Autonomous, parks |
