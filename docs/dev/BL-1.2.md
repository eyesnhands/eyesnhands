# BL-1.2 — code-level design (developer note)

## Rules (Body.Core, unit-tested)

| Rule | Type | What it decides |
|---|---|---|
| `EscCounter` | Esc presses → stop | Real Esc key-downs only (repeats while held do not count); three within 1.5 s fire once |
| `InputOrigin` | real or sent | Windows' injected flags; the hands' own events carry a tag (`0xB0D1` in the high word of the extra info, a sequence number in the low) |
| `GlidePlan` | the path of the pointer | A slight curve (quadratic Bézier, control point 6–12 % of the distance to one side), minimum-jerk timing (slows near the target), many small steps; never one step longer than the cap for its speed; the last step is exactly on the target |
| `Pace` | speeds | watch / normal / fast: a move across the screen ≈ 1000 / 330 / 150 ms; pause before pressing 500 / 150 / 60 ms; typing ≈ 8 / 20 / 60 keys a second; step caps 24 / 48 / 90 px; step interval 10 / 8 / 4 ms |
| `TypingPlan` | key by key | Each character → its key with Shift/AltGr when the layout has it, else a Unicode key event; `\n` → Enter, `\t` → Tab |
| `StopRules` | Stopped and re-arm | Kill switch: Stopped saved first, the run ends `stopped`, watching turns off, the sessions in control stay frozen. Re-arm: owner only; looks before it are stale |
| `ListenerHealth` | D-31 | A sent event not heard within 600 ms → stalled; the minute check compares Windows' last-input time with the listener's |

## Engine

- New edges: `IHands` (send one mouse move / button / wheel / key event with a sequence number,
  release everything, show the ring) and `IListenerHealth` (last heard sequence, restore once,
  probe).
- Hands verbs run in the run lane. Before every event the driver checks the stop flag (set by the
  listener's hook itself, so it holds before the next event) and, after BL-1.3, the give-way flag.
  Any exit path releases every key and button (INV-9).
- `type` compares the window in front before each key; a change answers `focus-changed` with `typed`.
- After the action the host waits for the screen to settle and takes a **peek**: 336×224 real pixels
  around the target at true size (≤ 96 tokens), not counted as a look.
- `rearm` and its spellings always answer `refused` with `owner-only` (the scenario of BL-1.2); while
  Stopped every other verb but `status` answers `stopped`.
- The hook before every tool call: `hook pretool <session> body|other` → `freeze` true for the
  sessions that drove the body when Stopped. With no host, the hook reads the public state file.

## Host

- `Listener`: one dedicated thread at high priority with its own message loop and the two low-level
  hooks. The hook procedures only classify, count, set flags and enqueue; a dispatcher thread does
  the rest. While Stopped they return 1 for every injected event (dropped, whoever sent it).
- Hot zones: the light's handle and (later) the cards' buttons. A real left click there is swallowed
  and becomes the action; an injected one is swallowed and ignored.
- `Hands`: `SendInput`, absolute virtual-desktop coordinates, the extra-info tag; the ring is a
  click-through circle that follows the pointer while the hands move it.
- Health: the hands' own events must come back through the listener within 600 ms; once a minute the
  host compares `GetLastInputInfo` with the listener's last event; a stall re-installs the hooks once,
  then Stopped with *Cannot hear the keyboard*.

## Risks surfaced before coding

1. **The PC is locked** (seen 2026-11-26 01:00), so the on-PC checks wait for the owner.
2. **C-3** (does a skill's hook fire in the IDE extension?) is answered in this session with a
   harmless probe skill whose hook only logs, and denies one marker command.
3. **Windows removes slow hooks silently** (B-2): nothing slow runs inside the hook procedures.

## Changes made by the first real runs (2026-11-26)

- **The listener's probe (D-132).** `Hands.ProbeEvent` sends an absolute move to the pointer's own
  place (`MOVE|ABSOLUTE|VIRTUALDESK`, tagged `Listener.ProbeTag`); a relative 0,0 move is dropped by
  Windows before any low-level hook sees it. `ListenerProbeTests` checks it on the real desktop and
  skips when the input desktop is not `Default`. The `pretool` answer carries `stoppedBy`, and the
  CLI's hook words say whether the owner's Esc presses or the body itself stopped it.
- **The keys' `window` (D-133).** `type` and `press` take the foreground window before sending and
  pass it to `HandsAnswer`; pointer verbs still read the foreground after the action.
- **C-1 on the PC.** A WinForms window of numbered targets, per-monitor DPI aware, logging each press
  in physical pixels against the nearest target: 36 of 36 hit across both screens (see 04b).
- **A drag along a path (D-134).** `drag` takes 2 to `PathPlan.MaxPoints` points. Two points glide as
  before (`GlidePlan`); three or more go through `PathPlan.Plan` — straight legs between the points,
  `StepPx` 3/5/8 by pace, `Pace.StepMs` between steps — sent by `Trace` with the button held. All
  points are resolved (and checked for staleness) before anything moves.
