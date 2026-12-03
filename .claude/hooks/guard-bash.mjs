// PreToolUse (Bash): guard against dangerous commands.
//
// Why: CLAUDE.md only asks Claude not to do dangerous things; a hook guarantees it.
// Irreversible or process-breaking actions are denied outright, debatable ones go to the human (ask).
//
// Denied:  force-push, push to main/master, commit directly on main, --no-verify,
//          rm -rf of root/home/current dir, reading .env via shell.
// Asked:   commit/push when the directory it runs in cannot be determined,
//          any other git push (publishing happens only on the user's command),
//          reset --hard, clean -f, checkout -- / restore (discarding edits),
//          dotnet ef database update|drop (applying to a DB).

import { statSync } from 'node:fs';
import { homedir } from 'node:os';
import { isAbsolute, resolve } from 'node:path';
import { ask, currentBranch, deny, projectDir, readEvent } from './lib.mjs';

const event = readEvent();
const cmd = String(event.tool_input?.command ?? '');
if (!cmd) process.exit(0);

// Split compound commands (a && b; c | d) into simple ones and check each separately.
const parts = cmd.split(/&&|\|\||;|\n/).map((s) => s.trim()).filter(Boolean);

// Branch checks look at the tree the command runs in: the shell's cwd, moved by
// `cd` and `git -C`. null means "cannot tell" (a variable, pushd, a subshell, a
// directory not created yet): then the user is asked instead of guessing.
function enter(from, arg = '~') {
  let path = arg.replace(/^(["'])(.*)\1$/, '$2').replace(/^~(?=$|\/)/, () => homedir());
  // Git Bash spells D:/x as /d/x.
  if (process.platform === 'win32') path = path.replace(/^\/([a-z])(?=$|\/)/i, '$1:/');
  if (from === null && !isAbsolute(path)) return null;
  const to = resolve(from ?? '', path);
  try {
    return statSync(to).isDirectory() ? to : null;
  } catch {
    return null;
  }
}

// Only global options (before the subcommand) count: `commit -C <rev>` is something else.
function gitDir(from, part) {
  const words = part.match(/"[^"]*"|'[^']*'|\S+/g) ?? [];
  let dir = from;
  for (let i = words.indexOf('git') + 1; i < words.length && words[i].startsWith('-'); i++) {
    if (/^--(git-dir|work-tree)(=|$)/.test(words[i])) return null;
    if (words[i] === '-C') dir = enter(dir, words[++i]);
    else if (words[i] === '-c') i++;
  }
  return dir;
}

let cwd = event.cwd || projectDir();

// `push` must be the git subcommand (global options may precede it), so that
// `git stash push` or a commit message mentioning "push" stays silent.
const gitPush = /^(sudo\s+)?git\s+((-[Cc]\s+("[^"]*"|'[^']*'|\S+)|--[\w-]+(=\S+)?)\s+)*push(\s|$)/;

// ask() ends the process, so questions are collected and raised only after every
// part has passed the deny checks. Otherwise `<asked> && <denied>` would only ask.
const questions = [];

for (const part of parts) {
  const isGit = /^(sudo\s+)?git\s/.test(part);
  // Only a plain `cd <dir>` is followed; any other way of changing directory is "cannot tell".
  if (/^[({\s]*((builtin|command)\s+)?(cd|pushd|popd)\b/.test(part)) {
    const cd = /^cd(?:\s+--)?(?:\s+("[^"]*"|'[^']*'|[^\s"']+))?\s*$/.exec(part);
    cwd = cd ? enter(cwd, cd[1]) : null;
  }
  const dir = isGit ? gitDir(cwd, part) : null;
  const branch = dir ? currentBranch(dir) : '';
  if (isGit && !branch && (gitPush.test(part) || /\bcommit\b/.test(part))) {
    questions.push('Не удалось определить, в какой папке и на какой ветке выполнится git. Убедитесь, что это не main.');
  }

  if (gitPush.test(part)) {
    if (/(--force\b|--force-with-lease|\s-f(\s|$)|--mirror|\s\+\S)/.test(part)) {
      deny('git push with force is forbidden. If it is truly needed, ask the user to run it manually.');
    }
    // Match main/master only as a whole ref (main, HEAD:main, refs/heads/main, +main), not inside branch names like feat/main-menu.
    const tokens = part.split(/\s+/);
    const targetsMain = tokens.some((t) => /^\+?(?:[^\s:]*:)?(?:refs\/heads\/)?(?:main|master)$/.test(t));
    if (targetsMain || (!/\borigin\s+\S+/.test(part) && ['main', 'master'].includes(branch))) {
      deny('Pushing directly to main/master is forbidden (trunk-based: work in a branch + PR). Create a feat/fix/chore/docs branch.');
    }
    questions.push('Push публикует ветку на GitHub и делается только по вашей команде. Подтвердите, что вы разрешали пуш именно этой ветки.');
  }

  if (isGit && /\bcommit\b/.test(part) && ['main', 'master'].includes(branch)) {
    deny(`Committing directly on ${branch} is forbidden. Create a branch first: git switch -c feat/<topic> (or fix/chore/docs).`);
  }

  if (isGit && /--no-verify\b/.test(part)) {
    deny('--no-verify is forbidden: do not bypass checks. Fix the cause of the failing hook instead.');
  }

  if (isGit && (/\breset\s+--hard\b/.test(part) || /\bclean\s+-\w*f/.test(part) || /\bcheckout\s+(--\s|\.\s*$)/.test(part) || /\brestore\b(?!\s+--staged)/.test(part))) {
    questions.push('Команда необратимо отбросит локальные изменения. Подтвердите, что эти правки не нужны.');
  }

  if (/\brm\s+-\w*[rR]\w*\s+(-\w+\s+)*(\/|~|\.|\*|\.\/\*)(\s|$)/.test(part)) {
    deny('rm -r on the root/home/current directory is forbidden. Delete specific paths only.');
  }

  if (/\b(cat|type|head|tail|less|more|Get-Content|gc)\b[^|><]*\.env(\.[\w-]+)?(\s|$)/.test(part) && !/\.env\.example/.test(part)) {
    deny('Reading .env is forbidden (secrets). Use .env.example as a template.');
  }

  if (/\bdotnet\s+ef\s+database\s+(update|drop)\b/.test(part)) {
    questions.push('Применение/удаление БД через EF. Убедитесь, что это ЛОКАЛЬНАЯ база, а не прод/Railway.');
  }
}

if (questions.length) ask([...new Set(questions)].join(' '));

process.exit(0);
