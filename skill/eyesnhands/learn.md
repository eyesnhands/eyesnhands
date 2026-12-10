# Learn mode — watching, and telling back what it saw

In Learn mode the body watches how the owner uses the PC: which window is in front, where the owner
clicks, which shortcuts, how much typing (counts only, never which keys), and pictures of the window
in use. It never acts, and it never records while you are acting (a run suspends it).

## Turning it on and off

- *"start learning"* → `body learn start`. Tell the owner, in a few lines:
  - the light shows *Learn — watching* with a red dot while it records, and *hearing* with the app
    while speech is being turned into words;
  - the **ears** hear the microphone while an app is using it (a call, a meeting) and the sound the PC
    plays; only the words are kept, on this PC — never the sound. *Show the words* in the light's menu
    shows them as they come. `body learn ears off` (or the menu) turns the ears off; watching goes on;
  - **Ctrl+Alt+P** pauses and carries on (only the owner's real keys; you cannot un-pause it);
  - password managers, banking windows and private browser windows are never recorded; they can add
    more (*"don't record WhatsApp"*);
  - recordings stay on this PC and are deleted after 14 days.
  - `refused` with `owner-only`: the owner paused it with the pause key; only they can carry on.
- *"stop learning"* → `body learn stop`.

## The never-record list

- `body learn never --list` shows it.
- *"don't record X"* → `body learn never --add app:<program>` (for example `app:whatsapp`) or
  `body learn never --add title:"<words in the window title>"`. A website can only be matched by its
  window title; say that the pause key is the sure way to keep something private.
- Taking an entry off asks the owner on screen: `body learn never --remove <entry>`. Without their
  real yes it answers `refused` with `owner-only`; tell them it is their choice on screen.

## The never-hear list

- Apps whose sound is never heard: it starts with music players. `body learn never-hear --list`.
- *"don't listen to Spotify"* → `body learn never-hear --add app:spotify`. Apps on the never-record list
  are never heard either, and the microphone is not heard while a listed app has it.
- Taking an entry off asks the owner on screen: `body learn never-hear --remove <entry>`.
- A website's sound comes from the browser as a whole, so a site cannot be left out by itself: the
  pause key (Ctrl+Alt+P) is the sure way.

## Forgetting

*"Forget the last hour"* → work out the times (local, like `2026-11-26T09:30`) and run
`body learn forget --from <time> --to <time>`. It deletes that stretch for good: log, pictures and the words heard.
Say what was deleted (the answer gives `lines`, `pictures` and `transcriptLines`).

## "What did you see me do?"

1. `body study begin` (add `--from <date> --to <date>` if the owner names days). One study session or
   one run at a time: `busy` means one is open.
2. Read the `timeline` file it names: one line per stretch in one window — time, length, app and
   window, clicks, typed keys (a count), shortcuts, the words most often clicked. Also `skipped`
   (a never-record window), `paused` and `idle` stretches.
3. Tell it back in plain words, newest first unless asked otherwise: what the owner did, in which apps,
   for how long. Never guess what was typed: only the count is known. Never describe a `skipped`
   stretch beyond "a private window".
4. `body study end`.
5. `days: []` means nothing was recorded for those days: say so.

Studying to write the notebook (facts, guides, questions) is in [study.md](study.md): use it when the
owner says *"study what you have seen"*, *"study today"* or *"study this week"*.
