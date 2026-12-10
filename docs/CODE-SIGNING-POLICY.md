# Code signing policy

**Status:** the Windows installer is not signed yet. eyesNhands is applying to SignPath Foundation's
free signing for open-source projects. Until a release says it is signed, check the installer against
the SHA-256 fingerprint listed on its release page.

Once accepted: free code signing provided by [SignPath.io](https://about.signpath.io), certificate by
[SignPath Foundation](https://signpath.org).

## What gets signed

Only the installer (`eyesNhands-installer-<version>.exe`) and the programs inside it, built from this
repository's source by GitHub Actions ([release.yml](../.github/workflows/release.yml)) from a version
tag. Nothing built on a personal PC is signed.

## Team roles

| Role | Who |
|---|---|
| Committers and reviewers | Owners of the [eyesnhands](https://github.com/eyesnhands) organisation on GitHub |
| Approvers | Owners of the [eyesnhands](https://github.com/eyesnhands) organisation on GitHub |

Changes from anyone else are reviewed before they are merged. Every signing request is approved by
hand. Everyone with these roles uses multi-factor authentication on GitHub and SignPath.

## Privacy

This program will not transfer any information to other networked systems unless specifically
requested by the user or the person installing or operating it.

- **At setup**, the installer downloads the speech model once from Hugging Face
  ([privacy policy](https://huggingface.co/privacy)). Nothing about the PC or its user is sent.
- **While it runs**, eyesNhands itself makes no network connections. Recordings and the notebook stay
  on the PC.
- **Claude Code**, which the user installs and runs separately, sees only the screen pictures the
  user's own Claude Code session asks for, under Anthropic's terms
  ([privacy policy](https://www.anthropic.com/legal/privacy)).
