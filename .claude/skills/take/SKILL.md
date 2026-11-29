---
name: take
description: Claims a GitHub issue for this session so teammates and parallel sessions do not take it too — picks the next free task when no number is given, refuses a task someone else holds and moves to the next free one, and sets up the branch (or a worktree). Use whenever a session starts working on an existing task.
argument-hint: "[issue number | release <number>]"
---

# /take — claim a task before starting it

Argument: **$ARGUMENTS**. Talk to the user in Russian; GitHub comments and labels in English. Protocol: `docs/process.md`, section "Параллельная работа".

The lock is: assignee + label `status:in-progress` + a claim comment naming the branch. The assignee tells people apart; it does not tell apart two sessions of one person, so the claim comment is what a session checks.

The repository is public: GitHub comments must not contain local paths, machine names or other personal data.

`release <N>`: remove `status:in-progress`, unassign yourself, comment "Released: <reason>", say so, stop. Never release a claim held by another person.

1. Run the `/status` classification (claimed / blocked / free).
2. Choose:
   - Number given and **free**: take it.
   - Number given and **claimed**: do not take it. Say who holds it (person, branch, PR) and propose the next free task; continue only with the user's choice.
   - No number: the free task with the lowest number; prefer one whose `area:*` differs from the claimed ones. Show the choice and why in one line.
   - Task is blocked or its spec still has open questions: say so, propose another.
3. Claim: `gh issue edit N --add-label status:in-progress --add-assignee @me`, then `gh issue comment N` with: `Claimed by a Claude session. Branch: <type>/<topic>.` Move the board item to In Progress (`docs/process.md`, "Доска") if the `project` scope allows; otherwise skip and mention it.
4. Race check: re-read the comments. If an earlier unreleased claim exists, remove your claim comment's effect (comment "Released: claimed earlier", unassign yourself, keep the label for the earlier holder) and go back to step 2.
5. Set up the work place, branch named after the task (`feat/<topic>`, `fix/...`, `chore/...`, `docs/...`) cut from fresh `origin/main`:
   - Main working tree is clean and on `main`, and no other local session is working: `git switch -c <branch> origin/main`.
   - Otherwise (uncommitted files, another branch in progress): `git worktree add ../anime-quiz-trainer-wt/<topic> -b <branch> origin/main` and work only inside it. A new worktree has no ignored files: run `npm ci` in `frontend/`; if `npm run dev` or a local DB is needed, ask the user to copy the certificates and local settings (never read or copy `.env*` yourself).
6. Continue with `/new-feature` (or the task's own steps). After the PR is merged the issue closes by itself; remove the worktree (`git worktree remove <path>`) and the local branch.
