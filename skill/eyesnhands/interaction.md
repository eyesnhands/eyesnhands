# Interaction mode — it stops before every step that matters (01 §8)

The same loop as Action mode ([action.md](action.md)), with one addition: **before every step that
matters, you stop and ask** (R-10, R-11). Interaction mode is for:

- a task the owner gave with *"…and check with me"*: `body begin --mode interaction --task "<words>"`;
- any job that is not yet earned: *"do the inbox triage"* → `body begin --mode interaction --job inbox-triage`.
  A job whose guide has blanks takes them too: `--fill "month=Dec 2026"` ([routines.md](routines.md)).

## Before you start a job

Read INDEX, then the facts that bear on the job, then `jobs/<job>/guide.md` (R-4). The guide lists the
job's steps that matter with their kinds.

## Steps that matter (R-10)

| Kind | Examples |
|---|---|
| `send` | An email, a message, a form, a comment |
| `delete` | A file, an email, a record |
| `pay` | Buying, transferring, subscribing, confirming an order |
| `publish` | Posting, deploying, making something public |
| `install` | Installing or updating a program, an extension, a package |
| `setting` | Changing a setting of Windows, an app or an account |
| `other` | Anything else hard to undo |

Before each one: get everything ready so the window shows exactly what will happen (the reply typed,
the file selected), then

`body confirm --kind <kind> --step "<one plain sentence: what, to whom, about what>"`

- Name the kind honestly. When unsure whether a step matters, it does: ask.
- `answer: yes` → take the step, then carry on.
- `answer: no` → **do not take it.** Ask in chat what to do instead, and save the answer as a
  `corrected` fact (`sure: high`) under the right page (E28). The run is no longer clean.
- `no-answer` → the question is still on the screen. Run the same `confirm` again, or end your turn and
  say you are waiting. Never treat silence as a yes (E31).
- `stopped` → the owner pressed Esc three times: say so and do nothing else (E33).
- A `pay` step shows **PAY** in red and always waits for the owner, in every mode (R-12).

## When the notebook does not cover a situation

Ask in chat; never guess. Save the owner's answer as a `told` fact (E34), add it to the guide if it
belongs to the job, and carry on.

## Ending a job's run

`body end --result done` shows the owner *Did it do this the way you would?* on screen and waits for
their real keys (U5). The answer gives `clean` (every stop and the end question got a yes),
`cleanRuns`, `trust` and `promoted`. After three clean runs in a row the owner is also asked
*Let it do "<job>" alone while you are away?* — `promoted: true` means the job is now `earned`.
`no-answer`: the end question is still showing; run the same `end` again.

Then the notebook ([notebook.md](notebook.md)): the journal entry, `tried` facts, any `corrected` or
`told` facts, improvements to the guide (*lessons from earlier runs*), and add the run to
`jobs/<job>/progress.md` (date, looks, minutes, stops, clean). Tell the owner what happened, with the
looks and minutes.
