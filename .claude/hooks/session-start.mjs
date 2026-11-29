// SessionStart: initial session context.
//
// Why: Claude does not remember previous sessions. This hook gives it bearings right away —
// branch, uncommitted files, recent commits — and reminds it of the key rules.
// The output goes into the model context as additionalContext.

import { currentBranch, git, readEvent } from './lib.mjs';

readEvent();

const branch = currentBranch() || '(not a git repository)';
// Untracked directories stay collapsed to one entry: with `--untracked-files=all` a foreign
// folder of 25 files read as "27 uncommitted files" while `git status` showed 3 paths.
const status = git(['status', '--porcelain']);
const entries = status ? status.split('\n') : [];
const untracked = entries.filter((line) => line.startsWith('??')).length;
const changed = entries.length - untracked;
const log = git(['log', '--oneline', '-5']);

const lines = [
  `Branch: ${branch}. Uncommitted: ${changed} changed, ${untracked} untracked paths.`,
  log ? `Recent commits:\n${log}` : '',
  ['main', 'master'].includes(branch)
    ? 'WARNING: you are on main. Commits to main are blocked by a hook — create a branch first (feat/fix/chore/docs) per .claude/rules/git-workflow.md.'
    : '',
  'Reminder: Clean Architecture (API → Infrastructure → Application → Domain), never commit secrets, new logic comes with tests, verify build/typecheck before saying "done". New work is not implemented straight from a chat message: GitHub issue first, then the pipeline; push and PRs only on the user\'s command. Several sessions and people work in parallel: run /status and claim a task with /take before the first edit; never take a task someone else holds. Log new product ideas with /idea. See CLAUDE.md and docs/process.md. Talk to the user in Russian.',
].filter(Boolean);

process.stdout.write(
  JSON.stringify({
    hookSpecificOutput: { hookEventName: 'SessionStart', additionalContext: lines.join('\n') },
  }),
);
