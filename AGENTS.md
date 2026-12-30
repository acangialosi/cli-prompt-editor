# Agent instructions

## Common rules

These rules are the same in all of the owner's code projects. The sections below may be stricter.

### Delivery
- Work on a feature branch and deliver through a pull request. Never push to `main`.
- Keep the change focused and preserve unrelated work.
- Add or update tests when behavior changes. Never weaken, skip or delete a test to make a check pass.
- Report only the checks you ran, and say what you did not. If you are blocked, name the blocker.
- Never commit secrets, credentials or personal data.

### Code review
- Iterate in draft. Mark the pull request ready before expecting a Copilot review, then wait for its review
  of the latest commit. If none arrives, say so.
- Check every comment against the code. Do not apply suggestions blindly.
- Fix valid findings. For a rejected finding, reply with the reason.
- Resolve a thread only after the fix is pushed or the reason is posted. Leave it open if the owner must decide.
- Never approve your own work or bypass branch protection.

### Merging
- Merge only when checks pass, the latest commit is reviewed, threads are resolved and the merge rule below allows it.
- Always get the owner's confirmation before merging changes to workflows, Dependabot, agent instructions,
  security tooling, deploy or release code, or code that handles tokens or secrets.

## This repository

**Merge rule:** an implementation request includes merging; don't wait to be asked. Sensitive changes above still need confirmation.

Repository-specific instructions are in
[`.github/copilot-instructions.md`](.github/copilot-instructions.md). Read them
before making changes; the list below only summarizes them.

- **Test:** `dotnet test PromptEditor.sln -c Release` (Windows, .NET 8 SDK;
  warnings are errors). Use `--filter` for targeted runs first.
- **No side effects:** use temporary prompt files and synthetic images; mock
  Refine and never start Copilot in tests or read real Copilot session state.
  On non-`main` branches or detached checkouts, don't run the installer, change
  editor environment variables, or overwrite the installed app. Publish
  validation builds to a repository-local folder instead.
- **Local installation:** allowed only from a clean, up-to-date `main` when
  explicitly requested by the user, never as a build, test, or merge side effect.
  Use `-ConfigureCopilot` only when Copilot configuration is also requested;
  never change `VISUAL` or `EDITOR`.
- **Privacy:** never commit real prompts, Copilot session logs, attachment
  copies, real-content screenshots, or credentials. Editing stays local unless
  the user clicks Refine, and the Refine helper has no tools.
- **Pull requests:** work on a feature branch and fill in the
  [pull request template](.github/PULL_REQUEST_TEMPLATE.md). Changes to
  workflows, Dependabot, security tooling, agent instructions, the installer,
  publishing or release logic, token-handling code, or Refine's data access
  need explicit maintainer confirmation before merging.
- **Merging:** an implementation request includes merging once checks and
  review pass, except for the changes above that need confirmation.
