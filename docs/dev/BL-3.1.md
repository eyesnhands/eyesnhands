# BL-3.1 — code-level design (developer note)

## The ears worker (`eyesnhands-ears.exe`, Body.Ears)

Started by the host with its standard input and output as the private channel (only the host has
them), at below-normal priority. It keeps no rules.

| host → worker (one JSON line) | Meaning |
|---|---|
| `{"cmd":"load","model":…,"language":"auto","prompt":…}` | Load the speech model (the host checked its fingerprint first) |
| `{"cmd":"sources","mic":true,"apps":[{"pid":…,"app":"teams"}],"call":null}` | What to hear now. `call` (`{"app":"ms-teams","label":"ms-teams"}`, D-143): a call is on; hear the whole sound of the device that app plays on, with lines named `label`; `apps` is then empty |
| `{"cmd":"drop"}` | Drop every bit of waiting sound (Stopped) |
| `{"cmd":"quit"}` | Leave |

| worker → host | Meaning |
|---|---|
| `{"evt":"ready","gpu":…,"model":…}` | The model is loaded |
| `{"evt":"sessions","playing":[…],"mic":[…],"micPresent":…}` | Which apps play sound and which use the microphone (every second, and on change) |
| `{"evt":"speech","who":…,"app":…}` | Speech is being heard / turned into words now (for the light) |
| `{"evt":"line","at":…,"until":…,"who":…,"app":…,"words":…,"unclear":…}` | One stretch of speech, as words |
| `{"evt":"error","message":…}` | Something failed |

Inside: NAudio `WasapiRecorder` — the microphone with default-device routing (opened with
`BuildAsync()`: `Build()` refuses that routing, D-144), and one per-app process-loopback stream for
each app the host names, or during a call one loopback of the call's whole device (per-app capture
is silent for call sound, D-143) — all at 16 kHz mono; an energy speech detector with hysteresis cuts
stretches (a 0.6 s pause ends one; 25 s at most); one transcriber thread runs Whisper (Whisper.net,
Vulkan when the graphics chip allows, else the processor). Sound lives in memory only. Test modes:
`--speed-test <model> <wav>`, `--from-wav <wav>` (a file stands in for an app) and
`--play-as-call <wav> <seconds>` (plays a file as a call app plays the other side).

## Rules (Body.Core)

- `EarsRules.Mode` — what the ears hear for: nothing, learning (watching on, `ears` on, not paused),
  or a run (the PC's sound only, R-37). Stopped and a fault: nothing.
- `EarsRules.Status` — `on`, `run`, `paused`, `suspended`, `off`, `fault` (02 §11).
- `EarsRules.Sources` — the apps to hear (never a listed app, INV-21) and whether the microphone is
  heard (`earsMic` `calls`: while an app other than the ears uses it; never while a listed app has it).
  `EarsRules.CallOf` — while learning, an app that has the microphone and plays sound is a call: the
  whole PC's sound in place of the apps, never while a listed app plays or has the microphone (D-143).
- `EarsRules.Route` — where a line goes: the transcript (learning), the run's hearing (a run, `them`
  only), or nowhere.
- `ModelCheck` — the SHA-256 fingerprint, and the speed test's choice: the large model at ≥ 2× speech,
  else the small one at ≥ 1×, else the ears off.

## Host

- `EarsHost`: starts the worker with the host, restarts it on exit (the three-in-an-hour rule is
  BL-3.2), checks the model's fingerprint before each load, forwards commands, hands events to the
  engine.
- The transcript: `private/recordings/<day>/transcript.jsonl`; the run's hearing:
  `work/runs/<run>/hearing.jsonl`, written out as text by `hear`.
- U9 *Words heard*: today's lines, live; real input only.
