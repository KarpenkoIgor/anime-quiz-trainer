---
name: pr
description: Prepares a pull request — checks the branch, runs /verify, composes the description (what and why, test plan, issue link) and creates the PR via gh after confirmation. Use when work in a branch is finished.
argument-hint: "[issue number]"
---

# /pr — pull request

Issue: **$ARGUMENTS** (if given).

1. Check the branch: not `main`/`master`; name `feat|fix|chore|docs/...`. Uncommitted changes — offer to commit them (Conventional Commits, `.claude/rules/git-workflow.md`); stage explicit paths only, never unrelated files of other people or agents.
2. Run `/verify` (docs-only branches may skip it). If red, stop and report.
3. Gather context: `git log main..HEAD --oneline`, `git diff main...HEAD --stat`.
4. Compose a Conventional Commits title and a description:
   - **What and why** (2–4 points), **how to verify**, **risks/migrations**, `Closes #N`.
   - If applicable: were the spec/ADR/CHANGELOG updated.
5. Show the branch, title and description to the user (explain in Russian) and **ask for confirmation** (AskUserQuestion). Pushing and opening a PR are outward-facing: a yes covers only the branch it named; a follow-up branch needs its own question.
6. After confirmation: `git push -u origin <branch>` and `gh pr create` (if `gh` is not installed, say so and give ready-to-paste PR text). Pass multi-line text through `--body-file` (PowerShell 5.1 mangles it inline). The repository is public: no local paths or personal data in the text. Never bypass hooks (`--no-verify` is forbidden), never force-push; to resolve conflicts merge `main` into the branch.
7. Output the PR link. After the merge: branch hygiene (`.claude/rules/git-workflow.md`).
