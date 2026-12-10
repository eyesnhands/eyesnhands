# BL-1.3 — code-level design (developer note)

## Rules (Body.Core, unit-tested)

- `GiveWayRule` — run in the listener's hook, pure arithmetic: during an open run that is not paused
  and has no question showing, a real key press, button press or wheel turn gives way at once; real
  mouse moves give way when they carry the pointer more than `giveWayPixels` from where that burst of
  movement began (a burst ends after 400 ms still). Sent input never counts.
- `FindRules` — the words of a `find` matched against the lines the text reader read: case and
  punctuation ignored, whole words in order first, then inside words if nothing matched whole; the
  point is the middle of the matched words; top to bottom, then left to right; at most 20.
- Question identity — the same kind and step words is the same question (E31: the same call again
  waits on the same question).

## Engine

- Give way: the hook sets `GiveWayNow` (the hands stop before their next event) and queues
  `GiveWay()`: the run is paused, the hands let go, every earlier look goes stale (epoch), the light
  shows *Paused — you have the mouse*, and the notice names the keys.
- `wait` (in the run lane): resolves on the owner's real Ctrl+Alt+Y (`resumed` true) or Ctrl+Alt+N
  (`resumed` false, `ended` `owner`; the run is recorded `parked` with the note "the owner ended it
  after taking over"); at `confirmWaitSeconds` it answers `no-answer` and the run stays paused.
- `confirm` (in the run lane): shows the card (U3) and waits for the owner's real answer; `no-answer`
  after `--wait` (default `confirmWaitSeconds`); the question stays and the same call waits on it
  again. The kill switch takes it down and answers `stopped`. Each stop is kept on the run's record:
  kind, words, answer, by whom, time (02 §8).
- `notify` (any time but Stopped, not in the lane): a notice; `--waiting` also turns the light to
  *Waiting for you* until the next command.
- `find` (in the run lane): reads a fresh picture of the look's area at true size with the text
  reader, maps each match to the look's picture, answers `not-found` when nothing matches. Not a look.

## Host

- Text reader: Windows' own OCR (Windows.Media.Ocr, the profile languages), tiles of at most 2 600
  pixels with an overlap, words back in screen pixels.
- Question card (U3): not click-through, never activates, at the lower right of the screen in use;
  its Yes and No buttons are hot zones of the listener (real click answers, a sent click is dropped).
- The listener reads the run, pause and question flags from `Signals`; Ctrl+Alt+Y and N are live (and
  swallowed) only while a question shows or the run is paused.
