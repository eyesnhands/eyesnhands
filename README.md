# eyesNhands

**It learns you. Then it works as you.**

eyesNhands gives Claude Code eyes and hands on your Windows PC. It watches how you work, writes down
what it learns about you, and takes over your jobs one by one, until it can do them while you're away.

![You at your desk, then your empty chair while eyesNhands does the job](docs/images/og.png)

<!-- Demo video goes here once it's filmed. -->

**[Download for Windows](https://github.com/eyesnhands/eyesnhands/releases/latest)** · **[How to use it: the guide](https://eyesnhands.github.io/eyesnhands/guide.html)** · [Website](https://eyesnhands.github.io/eyesnhands/) · Free and open source (MIT) · Windows 11 or 10, 64-bit · Needs [Claude Code](https://claude.com/claude-code)

## From watching you to working as you

1. **It watches you.** Turn on Learn mode and work as normal. It notes which windows you use and where
   you click. Never your keystrokes as letters, never your passwords.
2. **It knows you.** Claude studies your week and writes a report: where your time goes, the rhythm of
   your days, and the jobs that repeat.
3. **It works with you.** You pick the jobs to hand over. It does each one with you, and asks before
   every step that matters.
4. **It earns your trust.** After three runs you approve without a change, it asks: may I do this
   alone while you're away?
5. **It works as you.** You leave. It does the earned jobs the way you would and tells you what it did.
   Anything else waits for you.

Claude itself doesn't change or train on you. Everything it learns goes into a **notebook**: plain
files on your PC, with their own history, that you can read, correct or delete. It doesn't copy your
personality. It learns how you do your jobs.

## Three ways to use it

| | Say in Claude Code |
|---|---|
| **Hand it a task** | *You have control of my PC: file these receipts in the Expenses folder* |
| **Teach it a routine** | *Save this as a routine called month-end*, then next month *Run month-end for December* |
| **Leave it in charge** | *I am going out until 16:00* |

## Jobs people hand over

Not only for developers: anyone whose week has the same clicks on the same screens.

- **[Timesheets](https://eyesnhands.github.io/eyesnhands/timesheets/)**: Clockify, Harvest, Toggl, Jira or your company's form, filled in from your week
- **[The weekly report](https://eyesnhands.github.io/eyesnhands/weekly-report/)**: this week's numbers from dashboards and apps into the report
- **[Month-end invoicing](https://eyesnhands.github.io/eyesnhands/month-end/)**: timesheet, invoice, PDF and the email to Accounts
- **[Data entry](https://eyesnhands.github.io/eyesnhands/data-entry/)**: invoices from PDFs into Xero, sign-ups from emails into the CRM sheet
- **[Compared with Power Automate Desktop](https://eyesnhands.github.io/eyesnhands/power-automate-alternative/)**: when to choose which
- **[For developers](https://eyesnhands.github.io/eyesnhands/claude-code-computer-use-windows/)**: the `body` command, computer use for Claude Code on Windows

## You stay in charge

- **Esc three times** on the real keyboard stops everything. The hands let go, the light turns red, and
  nothing starts again until you re-arm with Ctrl+Alt+R. No program can press it for you.
- **Grab the mouse and it lets go.** Moving the mouse or pressing a key pauses it at once.
- **Paying always waits** for you, and never happens while you're away.
- **Some windows are never recorded:** password managers, banking, private browsing, and anything
  you add.
- **Your recordings stay on your PC.** Pictures are deleted after 14 days, the words heard after 90.
- **It can't raise its own limits.** Settings change only from the status light's menu, with your real
  mouse. The light shows whenever it's watching or acting.

## Install

1. Download the installer from [Releases](https://github.com/eyesnhands/eyesnhands/releases/latest)
   and run it. The installer isn't code-signed yet, so Windows may say *Windows protected your PC*:
   click **More info**, then **Run anyway**. Approve the one admin prompt.
2. Wait for **Ready**. Setup checks your screens and fetches what it needs.
3. Open a new Claude Code window and say:
   *You have control of my PC: tell me what is on my screens.*

Then read **[the guide](https://eyesnhands.github.io/eyesnhands/guide.html)**: the status light and its
menu, Learn mode, the report, jobs and trust, routines, away mode, the notebook, and every sentence it
understands.

To remove it: Settings › Apps. It asks before deleting your recordings, and leaves your notebook.

## Is it safe to install?

- **Open source:** every line of it is in this repository, under the MIT licence.
- **Internet:** it connects only once, at setup, to download the speech model from Hugging Face. No
  account, no tracking, nothing sent home. The program itself never calls an AI service; Claude sees
  only the pictures it asks for, through your own Claude Code.
- **Admin rights:** so it can work in admin windows too, and so Claude can't change its own limits.
- **Checking the file:** every release lists the installer's SHA-256 fingerprint, and releases are
  built from this code by GitHub Actions ([release.yml](.github/workflows/release.yml)). Signing: see the
  [code signing policy](docs/CODE-SIGNING-POLICY.md).
- **Your plan's usage:** each look at your screen uses a little of your Claude Code plan.

## How it works

Claude Code is the brain. eyesNhands is the body:

- **`body`**: the command Claude runs (`body look`, `body click L2:640,300`, `body type "…"`), one line
  of JSON back per call.
- **The body host**: always on, starts at sign-in. It takes the pictures, moves the real mouse and
  keyboard like a hand (gliding, never jumping), keeps the trust record, and owns the kill switch.
- **The skill**: teaches Claude Code to look, act, then look again, and the rules of each mode.
- **The notebook**: plain markdown files with their own git history, in `%USERPROFILE%\eyesNhands\notebook`.

Building, testing and the design docs: [docs/DEVELOPING.md](docs/DEVELOPING.md).

## License

[MIT](LICENSE). The parts the installer bundles, and their licences, are listed in
[install/THIRD-PARTY-NOTICES.txt](install/THIRD-PARTY-NOTICES.txt).

---

eyesNhands is an independent project. It is not made by, affiliated with or endorsed by Anthropic.
Claude and Claude Code are trademarks of Anthropic.
