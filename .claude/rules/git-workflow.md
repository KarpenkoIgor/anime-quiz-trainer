# Git workflow

- Trunk-based: `main` is always working. Work in short branches `feat/<topic>`, `fix/<topic>`, `chore/<topic>`, `docs/<topic>` cut from `main`; merge via PR (squash).
- Commits follow Conventional Commits: `type(scope): summary`, imperative mood, ≤ 72 chars.
  Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`, `build`, `ci`, `chore`. Scopes: `quiz`, `auth`, `catalog`, `profile`, `api`, `web`, `infra`, `claude`, …
- One commit = one logical change; do not mix formatting with behavior changes.
- Stage explicit paths. Several people or agents may leave unrelated uncommitted files in the working tree: never `git add -A` / `git add .`.
- New work is never implemented straight from a chat message: it starts as a GitHub issue (`/issue`, in English) and goes `/take` → `/new-feature` (or branch, tests, `/verify` for small tasks) → PR. Questions, read-only analysis and review fixes inside a claimed task need no new issue. Process, labels and PR flow: `docs/process.md`.
- Push and open PRs only on the user's explicit command, and only for the branches they named; a follow-up branch needs its own question.
- One issue = one branch = one PR. Claim the issue with `/take` before the first edit; never take an issue someone else holds. Use a separate `git worktree` when the main tree is in use.
- To resolve conflicts of an open PR, merge `main` into the branch (a rebase would need a force-push).
- The repository is public: no local paths or personal data in issues, comments, PRs or commits.
- Never commit to `main`; never use `git push --force`, `git reset --hard` or `--no-verify` unless the user explicitly asks.
- Never commit secrets, DB dumps (`*.sql`, `*.dump`) or local settings (`.claude/settings.local.json`, `.env*`).
- A PR explains **what and why**, links the issue (`Closes #N`) and contains a verification plan.

## Branch hygiene

- A branch lives only until its PR is merged. After a merge, delete it both on the remote and locally; do not leave stale branches.
- After a PR is merged, run: `git checkout main && git pull --prune`, then delete the local branch (`git branch -d <name>`; squash merges make git warn "not fully merged" — compare with the merged PR before using `-D`).
- Periodically check for leftovers: `git branch --merged main` and `git branch -vv` (look for `[gone]` upstreams), plus `git branch -r` for old remote branches.
- Do not delete a branch that has unmerged work or an open PR, and never delete someone else's remote branch without asking.
- Repository setting (owner, one-time): enable "Automatically delete head branches" in GitHub Settings → General → Pull Requests, so merged remote branches disappear on their own.
