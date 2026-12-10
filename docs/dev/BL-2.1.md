# BL-2.1 — code-level design (developer note)

## Recordings (private store)

```
private/recordings/<yyyy-MM-dd>/log.jsonl        one JSON object per line: {"at":"…","kind":"focus",…}
private/recordings/<yyyy-MM-dd>/pictures/<HHmmss-fff>.jpg
private/recordings/<yyyy-MM-dd>/transcript.jsonl  (BL-3.1)
```

| kind | fields |
|---|---|
| `focus` | `app`, `title` |
| `click` | `button`, `x`, `y` (place in the window, real pixels from its top-left), `words` (when read) |
| `shortcut` | `keys` (`Ctrl+S`) |
| `typing` | `keys` (a count), `ms` |
| `scroll` | `notches` (signed; negative is down), `horizontal` |
| `idle`, `back`, `paused`, `resumed`, `skipped` | nothing else |

Pictures: the window in use, shrunk to fit 1920×1200, JPEG quality 85; a picture is kept only when it
differs from the last kept one (a 32×32 grey thumbnail, mean difference over 2 levels).

## Rules (Body.Core, unit-tested)

- `NeverRecord` — `app:<program>` matches the program name; `title:<words>` matches those words as
  whole words in the window title (case ignored).
- `Watcher` — fed real input and the window in front; writes log lines and asks for pictures:
  typing bursts end after 2 s still, a shortcut, a click or a new window; scroll bursts after 1 s;
  idle after 5 minutes with no real input; a shortcut is a key with Ctrl, Alt or Win held (not AltGr)
  or a function key; everything else is typing, counted. Pictures: when a window comes to the front
  (after 0.5 s), after a click (after 0.8 s, at most one every 5 s), at least one a minute while the
  owner was active in that minute, none while idle. A never-record window gives one `skipped` line
  and nothing else while it is in front; the body's own windows give nothing at all.
- `Timeline` — one line per stretch in one window: time, length, clicks, typed keys, shortcuts (with
  counts), the words most often clicked; `skipped`, `paused` and `idle` stretches get their own lines.
- `Trim` — which days and pictures go: log and pictures older than `keepRecordingsDays`; over
  `recordingsDiskLimitGb`, the oldest pictures first, then the oldest logs.
- `Forget` — the lines and pictures between two times.

## Engine

- `learn start|stop|forget|never` (any time but Stopped). Un-pausing is the owner's only: `learn start`
  while paused answers `refused` `owner-only`. `never --remove` shows a card and waits for a real yes.
- Watching follows the state: on = Learn on, not paused, no run, not Stopped; suspended in a run.
- The pause key (owner only) toggles the pause; the light shows *Learn — paused*.
- `study begin|end` (no run open): the timeline as a text file in the working folder; one study
  session or one run at a time (INV-7). `detail` and `picture` come in BL-2.2.
- E23: a picture that cannot be written trims the oldest pictures and tries again; if it still fails,
  watching turns off and the light says *Watching is off: disk full*.

## Host

- A single watcher thread owns the `Watcher`; the listener's real events and a 250 ms poll of the
  window in front are queued to it. A click's words are read from a small area around the click by
  the text reader, off the listener's thread (C-8 decides whether this stays).
- The trimmer runs at start, once a day and when a write fails.
- Menu: *Start watching* / *Stop watching*, *Pause watching and hearing*.
