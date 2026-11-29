---
name: status
description: Read-only overview of where the project stands right now — tasks claimed by people or sessions (with branch), open PRs, blocked and free tasks by dependencies, and what is safe to take next. Use at the start of a session, before choosing a task, or when asked what is in progress.
---

# /status — what is going on right now

Talk to the user in Russian. Changes nothing. GitHub is the single source of truth (`docs/process.md`, section "Параллельная работа").

1. Refresh: `git fetch --prune`; `git worktree list`; `git branch -vv`; `git branch -r`.
2. Collect: `gh issue list --state open --limit 100 --json number,title,labels,assignees,body,milestone`, `gh api "repos/{owner}/{repo}/milestones?state=all"` (open and closed issue counts per stage), `gh pr list --json number,title,headRefName,body,isDraft,author`, and `gh api user --jq .login` (who "I" am).
3. Classify every open task (skip issues labelled `idea`, `discussion`, `status:deferred`):
   - **Claimed**: label `status:in-progress`, or an assignee, or an open PR whose branch or `Closes #N` points at it. Show who, and the branch from the claim comment (`gh issue view N --comments`).
   - **Blocked**: label `status:blocked`, or a `Depends on` issue that is still open.
   - **Waiting for design**: an `area:frontend` task whose spec has no chosen mockup (section "Макеты / UX" or the decision log). It is not free: propose `/new-design` first.
   - **Free**: open, not claimed, every dependency closed, and (for UI tasks) a mockup is chosen.
4. Report in Russian, short. Start with **Этапы**: one line per milestone with done/total. Then, naming the stage of each task: **В работе** (issue, who, branch, PR if any), **Свободно сейчас** (earliest stage first, then lowest number; mark tasks sharing an `area:*` as likely to touch the same files), **Заблокировано** (what it waits for), **Ждёт решения** (discussion and spec issues). A stage is not a gate: a task whose dependencies are closed is free even if an earlier stage is unfinished. End with one recommendation of what to take next and note stale claims (label set, no branch, no PR).
5. Also report local work that is not on GitHub: uncommitted files or a non-`main` branch in the main working tree (another session may be using it), local branches with unpushed commits, and leftover branches or worktrees of merged PRs.

If there are no issues yet, say so and suggest creating them from the approved specs with `/issue`.
