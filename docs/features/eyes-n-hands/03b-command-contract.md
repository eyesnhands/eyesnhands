# eyesNhands — Command Contract (the body command)

**Status:** Draft — 2026-11-21
**Amended:** 2026-11-21 — the ears: `hear`, three `learn` verbs, the `no-ears` status, words in
`study`, and five settings (D-44 to D-55).
**Amended:** 2026-12-01 — routines (D-137): `begin --job` in Action mode and `--fill`; `filled` in
`begin`, `status` and the run record; `title`, `description`, `blanks`, `runs` and `problem` in
`job list`; the blanks in `job runs`.

This is the contract between Claude Code and the body. The skill, the backlog and the tests quote
the names in it. After Gate 3, changing a name needs a dated entry in
[04-decisions-log.md](04-decisions-log.md).

It pins what goes in and what comes back. It does not pin how the command reaches the host or how
the host is built; that is in [03-architecture.md](03-architecture.md). Rules `R-#` are in
[01-functional-spec.md](01-functional-spec.md) §14. Exceptions `E#` are in
[01b-exception-catalogue.md](01b-exception-catalogue.md). Screens `U#` are in
[05-ui-design.md](05-ui-design.md).

## 0. Conventions

- **One command, `body`,** on the PATH, run as `body <verb> [arguments]`. It runs without admin
  rights. It carries the request to the body host and prints the answer. It does nothing else.
- **One answer:** one line of JSON on standard output, always with a `status` word (§1).
- **Exit code:** 0 when `status` is `ok`, otherwise 1. A chain joined with `&&` therefore stops at
  the first command that did not work.
- **Points.** A place on the screen is always named inside a look: `<look>:<x>,<y>`, for example
  `L42:613,208`. The numbers are positions in the picture of that look. The host turns them into
  the real screen position. No verb takes real screen positions. The word `here` means where the
  pointer is now.
- **Pictures.** An answer that has a picture gives the full path of the file. Claude views it with
  its own picture tool.
- **Words.** An answer that has words heard gives the full path of a text file. Claude reads it as
  any other file.
- **Times** are local, written as `2026-11-21T09:30`.
- **Ids:** looks `L<n>`, runs `R-<date>-<n>`, study sessions `S-<date>-<n>`, away sessions
  `A-<date>-<n>`. A job is named by its folder name in the notebook, for example `inbox-triage`.

## 1. Status words

| `status` | Meaning | What Claude does next |
|---|---|---|
| `ok` | Done | Carries on |
| `stopped` | The kill switch was used. Nothing was done, and nothing will be until the owner re-arms | Says so in chat and stops (E2) |
| `gave-way` | The owner touched the mouse or keyboard. The action was dropped and the run is paused | Runs `body wait`, then looks again (E3) |
| `refused` | Not allowed now. `reason` says why (below) | Follows the reason |
| `blocked` | Windows lets no program act here: the lock screen, or the admin prompt of Windows itself | Asks the owner, or parks the run (E4) |
| `stale-look` | The look named in a point can no longer be trusted | Looks again (E5) |
| `limit-reached` | The look limit or the picture limit is used up | Stops and reports, or parks (E7, E25) |
| `no-answer` | The owner has not answered the on-screen question yet. The question is still showing | Waits again, or ends its turn and says it is waiting (E31) |
| `focus-changed` | The window in front changed while it was typing. Typing stopped part-way | Looks again (E15) |
| `not-found` | `find` did not see those words | Looks, and names the point itself |
| `busy` | Another run or study session is open | Reports it (E17) |
| `no-host` | The body host is not running | Runs `body host start` once, then reports (E1) |
| `no-ears` | The ears are not working. `why` says which: `off` (turned off), `no-model` (the speech model is missing or changed), `down` (the ears worker is not running) | Carries on without hearing, and tells the owner if the task needed it (E46, E47, E56) |
| `bad-request` | The arguments are wrong. `message` says what | Fixes the call |

`reason` values for `refused`:

| `reason` | Meaning |
|---|---|
| `no-run` | A verb that needs a run was used outside one |
| `not-earned` | An Autonomous run was asked for a job that is not earned |
| `agreement-changed` | The agreement of the job is not the one the owner approved (E27) |
| `no-away-session` | An Autonomous run was asked for with no away session on |
| `owner-only` | Only the real keys or mouse of the owner can do this: re-arm, carry on, un-pause watching |

## 2. The verbs at a glance

| Verb | What it does | Allowed when |
|---|---|---|
| `status` | Says the mode and what is going on | Always |
| `host` | Starts the body host if it is down | Always |
| `begin`, `end` | Open and close a run | No other run or study session is open |
| `look`, `find` | See the screen; find words on it | Inside a run |
| `hear` | The words the PC played during this run | Inside a run |
| `move`, `click`, `drag`, `scroll`, `type`, `press` | The hands | Inside a run, armed, not paused |
| `confirm` | Asks the owner before a step that matters | Inside a run |
| `wait` | Waits for the owner to carry on after it gave way | Inside a paused run |
| `notify` | Shows a short notice by the status light | Always, except Stopped |
| `learn` | Turns watching or the ears on or off; forgets a stretch; the never-record and never-hear lists; the word list | Always, except Stopped |
| `study` | Hands recordings to Claude, within the picture limit | No run is open |
| `job` | Lists jobs and routines with their trust; asks the owner to approve an agreement; steps a job back | Always, except Stopped |
| `away` | Starts, waits in and ends an away session | See §9 |

## 3. `status` and `host`

`body status`

```json
{"status":"ok","mode":"action","armed":true,"paused":false,"watching":"suspended",
 "ears":"run","mic":"calls",
 "run":{"id":"R-20261121-003","mode":"action","job":null,"filled":null,"looksUsed":14,"looksLimit":80},
 "away":null,
 "screens":[{"id":1,"width":2560,"height":1440,"scale":150,"main":true},
            {"id":2,"width":1920,"height":1080,"scale":100,"main":false}],
 "notebook":"<full path of the notebook folder>","host":"1.0.0"}
```

- `mode`: `ready`, `learn`, `action`, `interaction`, `autonomous` or `stopped`.
- `watching`: `on`, `paused` (the pause key was used), `suspended` (a run or away session is on)
  or `off`.
- `ears`: `on` (hearing while watching), `run` (hearing the PC's sound for a run), `paused`,
  `suspended` (an away session is on, between runs), `off` (watching is off, or the ears are
  turned off), or `fault` with `earsWhy` (`no-model` or `down`).
- `mic`: the `earsMic` setting (`calls` or `always`), or `none` when there is no microphone.
- `status` answers `ok` even in Stopped, with `"mode":"stopped","armed":false`.

`body host start` starts the body host through its sign-in task and waits until it answers:
`{"status":"ok","started":true}`. `started` is `false` when it was already running.

## 4. Runs: `begin` and `end`

- `body begin --mode action --task "Write a short poem in Notepad and save it to the Desktop"`
- `body begin --mode action --job month-end --fill "month=Dec 2026"` (a routine, D-137)
- `body begin --mode interaction --job inbox-triage`
- `body begin --mode interaction --task "Tidy my Downloads folder"`
- `body begin --mode autonomous --job inbox-triage`

```json
{"status":"ok","run":"R-20261121-003","mode":"interaction","job":"inbox-triage",
 "trust":"interaction","cleanRuns":1,"looksLimit":80}
```

```json
{"status":"ok","run":"R-20261201-004","mode":"action","job":"month-end",
 "filled":{"month":"Dec 2026"},"trust":"seen","cleanRuns":0,"looksLimit":80}
```

- `autonomous` is refused unless an away session is on, the job is earned and its agreement is
  unchanged (`no-away-session`, `not-earned`, `agreement-changed`).
- `action` with `--job` is a routine the owner asked for: allowed at any trust, it never changes
  trust, and its look limit is `looksPerRun` (D-140).
- `--fill "<blank>=<value>; …"` fills the blanks the job's guide names (02 §6). Every blank must be
  filled and no other; otherwise `bad-request` names what is missing or unknown, and nothing begins.
  A value is one line, at most 100 characters, with no `;`. `--fill` needs `--job`. A job whose
  guide's header has a problem cannot begin (`bad-request`). The answer, `status`'s `run` and the
  run record give the blanks as `filled`.
- A run suspends the watcher until `end`.

`body end --result done|parked|failed [--note "<one line>"]`

```json
{"status":"ok","run":"R-20261121-003","looksUsed":31,"minutes":6,
 "clean":true,"cleanRuns":2,"trust":"interaction","promoted":false}
```

- For an Interaction run **of a job**, the host first shows the end-of-run question (U5) and waits
  for the real keys of the owner. `clean`, `cleanRuns`, `trust` and `promoted` report the outcome
  (R-24). Other runs, an Action run of a routine among them, leave these four out.
- `parked` means set aside for the owner. `--note` says why.

## 5. Seeing: `look` and `find`

`body look [map|window|close] [--at <point>]`

| Kind | Shows | Used for | Most it may cost |
|---|---|---|---|
| `map` | Both screens, small | Finding which window is where | About 800 tokens |
| `window` (the default) | The window in front | Normal work | About 1,100 tokens |
| `close` | A small area at true size, around `--at` or the pointer | Small text and small targets | About 900 tokens |

```json
{"status":"ok","look":"L42","kind":"window","file":"<full path>.png","width":1280,"height":536,
 "tokens":920,"covers":{"app":"notepad","window":"Untitled - Notepad","screen":1},
 "pointer":"L42:640,300","looksUsed":15,"looksLimit":80}
```

- The pointer is drawn into the picture.
- Every `look` adds one to `looksUsed`. At the limit it answers `limit-reached` and gives no
  picture.
- `blank` true, with a `message`, means the picture came out black (protected video, a screen that
  is off): Claude must not read it as the screen (D-67, proposed 2026-11-26).
- A look goes stale when the window it showed moves, changes size or closes, when the screens
  change, after the run gave way, and after a re-arm.

`body find "<words>" [--in <look>]` reads the words in a look on this PC (D-29) and gives the
point of each match. It hands Claude no picture, so it does not count as a look.

```json
{"status":"ok","look":"L42","matches":[{"text":"Save","point":"L42:1012,64"},
                                        {"text":"Save as","point":"L42:1012,92"}]}
```

## 5b. Hearing: `hear`

`body hear [--last <seconds>] [--wait-quiet <seconds>]`

```json
{"status":"ok","file":"<full path>.txt","lines":9,
 "from":"2026-11-21T10:41","to":"2026-11-21T10:43"}
```

- It gives the words the PC played during this run, as `them` lines with their app (02 §9), in a
  text file. `--last` gives only the last stretch of that length; without it, the whole run.
- `--wait-quiet` first waits until the PC has been quiet for that many seconds, for at most 10
  minutes. Claude uses it after starting a voicemail or a video.
- The microphone is not heard in a run (R-37).
- It hands Claude no picture and does not count as a look.
- Outside a run it answers `refused` with `no-run`. When the ears are not working it answers
  `no-ears` (E56).
- The words are deleted when the run ends.

## 6. The hands

| Call | Does |
|---|---|
| `body move <point>` | Glides the pointer there and leaves it there: a hover. Presses nothing |
| `body click <point> [--button left\|right\|middle] [--times 1\|2\|3] [--with ctrl\|shift\|alt]` | Glides there, pauses, presses and lets go |
| `body drag <point> <point> [<point> …]` | Glides to the first, presses, glides to the second, lets go. With three or more points (up to 500), it holds the button down the whole way and follows the points in order, straight from one to the next: one smooth stroke, for drawing or tracing (D-134) |
| `body scroll <point> up\|down\|left\|right [--notches <n>]` | Glides to that point, then turns the wheel |
| `body type "<text>"` | Types key by key into whatever has the keyboard |
| `body press <keys>` | Presses a key or a shortcut: `enter`, `ctrl+s`, `alt+tab`, `win` |

All take `--speed watch|normal|fast`. Without it they use the setting (§10).

```json
{"status":"ok","peek":"<full path>.png","window":"Untitled - Notepad","pointer":"L42:1012,64"}
```

- The pointer never jumps (R-41). Every verb above that moves it travels from where it is to the
  target through the points in between, and rests on the target before pressing.
- `peek` is a small picture of the spot, taken once the screen settled. It costs under 100 tokens
  to view, and viewing it does not count as a look. After `move`, it shows what the hover opened;
  a menu that opens after a delay shows in the next look, because the pointer stays where it is.
- `window` is the window that got the click or the keys.
- Any hands verb can answer `stopped`, `gave-way`, `blocked`, `stale-look` or `refused`. `type`
  can also answer `focus-changed`, with `typed` giving how many characters went in.
- Whatever the answer, no key or button is left held down (INV-9).

## 7. Asking the owner: `confirm`, `wait`, `notify`

`body confirm --kind send|delete|pay|publish|install|setting|other --step "<what it is about to do>" [--wait <seconds>]`

```json
{"status":"ok","answer":"yes","by":"owner"}
```

| Mode | What happens | `answer` / `by` |
|---|---|---|
| Interaction, Action | The on-screen question (U3) shows. Only real keys or the real mouse answer it | `yes` or `no` / `owner` |
| Autonomous, and the agreement lets the job do this kind alone | No question. The step is recorded | `yes` / `agreement` |
| Autonomous, and the kind is `pay` or is not in the agreement | No question. The step must not be taken | `park` / `rule` |

If the owner has not answered within `--wait` (the setting `confirmWaitSeconds` when left out),
the answer is `no-answer`. The question stays on the screen. The same call made again waits on the
same question.

`body wait` waits, after `gave-way`, until the owner decides: `{"status":"ok","resumed":true}`, or
`{"status":"ok","resumed":false,"ended":"owner"}` when the owner ended the run.

`body notify "<text>" [--waiting]` shows a short notice by the status light. `--waiting` also sets
the light to *Waiting for you* until the next command.

## 8. Learning: `learn`, `study`, `job`

| Call | Does |
|---|---|
| `body learn start` / `body learn stop` | Turns watching on or off. It stays that way across restarts |
| `body learn ears on` / `body learn ears off` | Turns the ears on or off. Watching goes on either way |
| `body learn forget --from <time> --to <time>` | Deletes the recordings of that stretch for good, transcripts included |
| `body learn never --list` | Shows the never-record list |
| `body learn never --add app:<program>` or `--add title:"<words>"` | Adds to the list |
| `body learn never --remove <entry>` | Asks the owner on screen first (`owner-only` without a yes) |
| `body learn never-hear --list` | Shows the never-hear list: apps whose sound is never heard |
| `body learn never-hear --add app:<program>` | Adds to the list |
| `body learn never-hear --remove <entry>` | Asks the owner on screen first (`owner-only` without a yes) |
| `body learn words --set <file>` | Gives the ears the word list: one name or term per line, with an optional note after a dash (R-38). Answers `words`, the count |

Un-pausing after the pause key is `owner-only`.

| Call | Does | Answer holds |
|---|---|---|
| `body study begin [--from <date>] [--to <date>] [--pictures <n>]` | Opens a study session | `study`, `timeline` (a text file), `days`, `picturesLimit`, `words` (how many were said in those days), `wordsLimit` |
| `body study detail --from <time> --to <time> [--no-words]` | The full activity log of a stretch, with its transcript lines merged in by time. `--no-words` leaves them out | `log` (a text file), `wordsGiven`, `wordsLeft` |
| `body study picture --at <time>` | One recorded picture, shrunk for viewing | `file`, `picturesUsed`, `picturesLimit`; or `limit-reached` |
| `body study end` | Closes the session | `picturesUsed`, `wordsUsed`, `minutes` |

Every transcript word that `study detail` hands out counts against `wordsPerStudy` (R-40). At the
limit, the log comes without its transcript lines and `wordsLeft` is 0 (E59).

| Call | Does |
|---|---|
| `body job list` | Every job and routine with `title`, `description`, `blanks` (their names), `trust` (`seen`, `interaction`, `earned`), `cleanRuns`, `agreed` (date), `schedule`, `lastRun` (the last run in any mode), `runs` (how many) and `guide`; and `problem` when its guide's header cannot be read (D-137) |
| `body job agree <job>` | Shows the agreement of the job on screen (U4) and waits for real keys. On yes: `trust` becomes `interaction`, `cleanRuns` 0 |
| `body job reset <job> --why "<text>"` | Steps the job back to `interaction`, `cleanRuns` 0 (R-25). Needs no approval |
| `body job drop <job>` | The owner no longer wants it done. `trust` becomes `seen` |
| `body job runs <job>` | A text file of the runs of the job: date, mode, looks, minutes, stops, result, clean (`—` for a run the owner asked for), and the blanks it was filled with |

## 9. Away sessions: `away`

| Call | Does | Answer |
|---|---|---|
| `body away start --until <time> [--looks <n>]` | Shows the away question (U6) with the earned jobs and their schedules. Needs real keys | `answer` (`yes` or `no`), `away`, `jobs`, `until`, `looksLimit` |
| `body away wait` | Waits until a job is due or the session ends. Claude runs it in the background, and its exit wakes Claude | `{"status":"ok","due":"inbox-triage"}`, or `{"status":"ok","ended":"<why>"}` |
| `body away stop` | Ends the session | `ended` |
| `body away report [<away>]` | The facts for the away report | `file` (a text file): runs, results, parked steps, jobs that waited, looks, minutes |

`ended` values: `until` (the time came), `owner-back`, `limit`, `stopped`, `blocked`, and
`no-claude` (Claude Code stopped answering).

## 10. Settings the owner can change

| Setting | Default | Meaning |
|---|---|---|
| `speed` | `normal` | How fast the hands move: `watch`, `normal` or `fast` |
| `looksPerRun` | 80 | The look limit of one run |
| `looksPerAway` | 400 | The look limit of one away session, all runs together |
| `picturesPerStudy` | 40 | The picture limit of one study session |
| `keepRecordingsDays` | 14 | The activity log and pictures older than this are deleted |
| `keepTranscriptsDays` | 90 | Transcripts older than this are deleted |
| `recordingsDiskLimitGb` | 5 | When this is reached, the oldest pictures go first, then the oldest of the rest |
| `wordsPerStudy` | 40000 | The words limit of one study session |
| `ears` | `on` | Whether the ears hear while watching |
| `earsMic` | `calls` | `calls`: the microphone is heard only while an app is using it. `always`: whenever the ears hear |
| `earsLanguage` | `auto` | The language spoken, or `auto` to tell it stretch by stretch |
| `confirmWaitSeconds` | 240 | How long `confirm` waits before `no-answer` |
| `giveWayPixels` | 30 | A real mouse move larger than this counts as the owner taking over |
| `keys` | See 05 §2 | The keys the owner uses |

Not settings: three clean runs to earn a job (D-13); paying always waiting (D-13, D-37); keeping
sound, which never happens (INV-19); and which speech model is used, which setup picks for the PC
(D-50).
