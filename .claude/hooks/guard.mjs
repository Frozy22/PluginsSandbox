// PluginsSandbox Claude Code hooks (Unity + Git). Behaviour and how to switch them off: README.md next to this file.
// Every hook fails open: an internal error, a missing tool or a timeout never blocks Claude Code.
// Usage: node guard.mjs <session-start|prompt|pre-tool|post-tool|notification|stop>   (hook JSON on stdin)
//        node guard.mjs shutdown-cancel | shutdown-status                            (manual)
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import net from 'node:net';
import { spawn, spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';

const HOOK_DIR = path.dirname(fileURLToPath(import.meta.url));
const PROJECT = path.resolve(process.env.CLAUDE_PROJECT_DIR || path.join(HOOK_DIR, '..', '..'));
const STATE_DIR = path.join(os.tmpdir(), 'claude-hooks-pluginssandbox');
const TAG = '[Project hooks]';
const UNITY_EXE = path.join(os.homedir(), 'AppData', 'Local', 'Unity', 'bin', 'unity.exe');
const RIDER_MCP_PORT = 64342;
const SHUTDOWN_DELAY_DONE = 60;
const SHUTDOWN_DELAY_WAITING = 300;
const IS_WIN = process.platform === 'win32';

const FILE_TOOLS = new Set(['Edit', 'Write', 'MultiEdit', 'NotebookEdit']);
const SHELL_TOOLS = new Set(['Bash', 'PowerShell']);
const UNITY_YAML_EXTS = new Set([
  '.unity', '.prefab', '.asset', '.mat', '.controller', '.overridecontroller', '.anim', '.mask',
  '.physicmaterial', '.physicsmaterial2d', '.lighting', '.playable', '.signal', '.rendertexture',
  '.mixer', '.spriteatlas', '.spriteatlasv2', '.terrainlayer', '.brush', '.preset', '.flare', '.guiskin', '.cubemap',
]);

// ---------------------------------------------------------------- helpers

function emit(obj) { process.stdout.write(JSON.stringify(obj)); }

function relToProject(p) {
  if (!p || typeof p !== 'string') return null;
  const abs = path.resolve(PROJECT, p);
  const rel = path.relative(PROJECT, abs);
  if (!rel || rel.startsWith('..') || path.isAbsolute(rel)) return null;
  return rel.split(path.sep).join('/');
}

function statePath(sid) { return path.join(STATE_DIR, `${String(sid || 'no-session').replace(/[^\w.-]/g, '_')}.json`); }
function loadState(sid) { try { return JSON.parse(fs.readFileSync(statePath(sid), 'utf8')); } catch { return {}; } }
function saveState(sid, st) {
  try { fs.mkdirSync(STATE_DIR, { recursive: true }); fs.writeFileSync(statePath(sid), JSON.stringify(st)); } catch { /* ignore */ }
}

function runAsync(cmd, args, { timeoutMs = 10000, env = process.env } = {}) {
  return new Promise((resolve) => {
    let out = ''; let err = ''; let done = false;
    let child;
    const finish = (code) => { if (!done) { done = true; resolve({ code, out, err }); } };
    try {
      child = spawn(cmd, args, { cwd: PROJECT, env, windowsHide: true });
    } catch (e) { finish(-1); return; }
    const timer = setTimeout(() => { try { child.kill(); } catch { /* ignore */ } finish(-2); }, timeoutMs);
    child.stdout.on('data', (d) => { out += d; });
    child.stderr.on('data', (d) => { err += d; });
    child.on('error', () => { clearTimeout(timer); finish(-1); });
    child.on('close', (code) => { clearTimeout(timer); finish(code); });
  });
}

function shutdownScript(action, extra = []) {
  if (!IS_WIN) return { status: -1, stdout: '' };
  return spawnSync('powershell.exe', [
    '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass',
    '-File', path.join(HOOK_DIR, 'shutdown.ps1'), '-Action', action, ...extra,
  ], { encoding: 'utf8', timeout: 20000, windowsHide: true });
}
// CLAUDE_SHUTDOWN_DRYRUN=1: the scheduled task only logs what it would close and run.
function scheduleShutdown(delaySec) {
  const extra = ['-Delay', String(delaySec)];
  if (process.env.CLAUDE_SHUTDOWN_DRYRUN) extra.push('-DryRun');
  const r = shutdownScript('Schedule', extra);
  return r.status === 0 && /Scheduled/.test(r.stdout || '');
}
function cancelShutdown() { shutdownScript('Cancel'); }

// ---------------------------------------------------------------- shell command parsing

// Rough shell tokenizer shared by Bash and PowerShell. Separators: newline ; | || && ( ) { }.
function tokenize(cmd) {
  const out = []; let cur = ''; let inWord = false; let quote = null;
  const push = () => { if (inWord) { out.push({ t: 'w', v: cur }); cur = ''; inWord = false; } };
  for (let i = 0; i < cmd.length; i++) {
    const c = cmd[i];
    if (quote) { if (c === quote) quote = null; else cur += c; continue; }
    if (c === '"' || c === "'") { quote = c; inWord = true; continue; }
    if (c === '\n' || c === ';' || c === '(' || c === ')' || c === '{' || c === '}') { push(); out.push({ t: 's', v: ';' }); continue; }
    if (c === '|') { push(); if (cmd[i + 1] === '|') { i++; out.push({ t: 's', v: ';' }); } else out.push({ t: 's', v: '|' }); continue; }
    if (c === '&' && cmd[i + 1] === '&') { push(); i++; out.push({ t: 's', v: ';' }); continue; }
    if (/\s/.test(c)) { push(); continue; }
    cur += c; inWord = true;
  }
  push();
  return out;
}

function segments(cmd, depth = 0) {
  const toks = tokenize(cmd);
  const segs = []; let words = []; let piped = false;
  const flush = (nextPiped) => { if (words.length) segs.push({ words, piped }); words = []; piped = nextPiped; };
  for (const tok of toks) {
    if (tok.t === 's') flush(tok.v === '|');
    else words.push(tok.v);
  }
  flush(false);
  // Commands wrapped in another shell: cmd /c "...", bash -c '...', powershell -Command "...".
  if (depth < 2) {
    const nested = [];
    for (const s of segs) {
      const name = exeName(s.words[0]);
      if (['cmd', 'bash', 'sh', 'powershell', 'pwsh'].includes(name)) {
        for (const w of s.words.slice(1)) if (/\s/.test(w)) nested.push(...segments(w, depth + 1));
      }
    }
    segs.push(...nested);
  }
  return segs;
}

function exeName(w) {
  if (!w) return '';
  return w.replace(/^["']|["']$/g, '').split(/[\\/]/).pop().toLowerCase().replace(/\.(exe|cmd|bat)$/, '');
}

// Drop prefixes that do not change which program runs: & . call, VAR=value.
function commandWords(words) {
  let i = 0;
  while (i < words.length && (['&', '.', 'call', 'exec', 'time', 'command'].includes(words[i]) || /^[A-Za-z_]\w*=/.test(words[i]))) i++;
  return words.slice(i);
}

// git global options that take a value: git -C <dir> -c <k=v> --git-dir <d> --work-tree <d> <sub> ...
const GIT_GLOBAL_VALUE_OPTS = new Set(['-C', '-c', '--git-dir', '--work-tree', '--namespace', '--exec-path', '--config-env']);

function parseGit(words) {
  let i = 1;
  while (i < words.length && words[i].startsWith('-')) i += GIT_GLOBAL_VALUE_OPTS.has(words[i]) ? 2 : 1;
  const sub = (words[i] || '').toLowerCase();
  const args = words.slice(i + 1);
  const flags = args.filter((a) => a.startsWith('-'));
  const dd = args.indexOf('--');
  const paths = (dd >= 0 ? args.slice(dd + 1) : args).filter((a) => !a.startsWith('-'));
  return { sub, args, flags, paths, hasDoubleDash: dd >= 0 };
}

// Mirrors .gitignore: generated and personal files that must not be committed.
function isGeneratedPath(p) {
  const r = relToProject(p) ?? p.replace(/\\/g, '/');
  return /^(Library|Temp|Obj|UserSettings|Logs|Build|Builds|MemoryCaptures|Recordings)(\/|$)/i.test(r)
    || /(^|\/)(\.idea|\.vs|\.gradle|\.consulo|ExportedObj)(\/|$)/i.test(r)
    || /\.(csproj|sln|slnx|unityproj|DotSettings\.user)$/i.test(r)
    || /(^|\/)Tests~\/(bin|obj|\.dotnet)(\/|$)/i.test(r)
    || /\.(suo|user|userprefs|pidb|pdb|mdb|opendb|booproj|svd|tmp|log)$/i.test(r)
    || /(^|\/)\.claude\/settings\.local\.json$/i.test(r);
}

function checkGit(words, out) {
  const { sub, args, flags, paths, hasDoubleDash } = parseGit(words);
  const f = (...xs) => xs.some((x) => flags.includes(x) || flags.some((fl) => fl.startsWith(`${x}=`)));
  // Combined short flags: -fd, -xdf ...
  const short = (ch) => flags.some((fl) => /^-[a-zA-Z]+$/.test(fl) && fl.includes(ch));
  const shown = words.join(' ').slice(0, 160);
  const ask = (why) => out.ask.push(`${why}\nCommand: ${shown}\nAGENTS.md allows this only on a direct request from the user.`);

  if (sub === 'push') {
    if (f('--force', '--force-with-lease', '--mirror', '--delete') || short('f') || short('d') || args.some((a) => /^\+|^:/.test(a))) {
      ask('Force push / remote ref deletion rewrites or removes published history.');
    } else ask('git push publishes commits to the remote.');
  } else if (sub === 'commit') {
    if (f('--amend')) ask('git commit --amend rewrites the last commit.');
    else if (f('--no-verify') || short('n')) ask('git commit --no-verify skips repository hooks.');
  } else if (sub === 'reset' && f('--hard', '--merge', '--keep')) {
    ask('git reset --hard discards uncommitted changes in the working tree.');
  } else if (sub === 'clean' && !f('--dry-run') && !short('n')) {
    ask('git clean deletes untracked files (the user may have unsaved work there).');
  } else if (sub === 'checkout' && (hasDoubleDash || f('--force') || short('f') || paths.some((p) => p === '.' || p === ':/'))) {
    ask('git checkout of paths / --force overwrites uncommitted changes.');
  } else if (sub === 'restore' && !(f('--staged') && !f('--worktree') && !short('W'))) {
    ask('git restore of the working tree discards uncommitted changes.');
  } else if (sub === 'switch' && (f('--discard-changes', '--force') || short('f'))) {
    ask('git switch --discard-changes drops uncommitted changes.');
  } else if (sub === 'branch' && (f('--delete') && f('--force') || flags.includes('-D') || f('--force') || short('f'))) {
    ask('Force-deleting or force-moving a branch can lose commits.');
  } else if (sub === 'stash' && ['drop', 'clear'].includes((paths[0] || '').toLowerCase())) {
    ask('Dropping stashes permanently removes saved changes.');
  } else if (['rebase', 'filter-branch', 'filter-repo', 'replace'].includes(sub) && !f('--abort', '--continue', '--skip')) {
    ask(`git ${sub} rewrites history.`);
  } else if (sub === 'update-ref' && f('-d')) {
    ask('Deleting a ref directly.');
  } else if (sub === 'gc' && f('--prune') || sub === 'reflog' && ['expire', 'delete'].includes((paths[0] || '').toLowerCase())) {
    ask('Pruning reflog/objects removes the safety net for recovering lost commits.');
  } else if (sub === 'add') {
    const bad = paths.filter(isGeneratedPath);
    if (bad.length) out.deny.push(`Generated or personal files must not be committed (.gitignore, AGENTS.md): ${bad.join(', ')}`);
    else if (f('--force') || short('f')) ask('git add --force bypasses .gitignore.');
  }
}

function checkShell(tool, cmd, out) {
  for (const seg of segments(cmd)) {
    const words = commandWords(seg.words);
    const name = exeName(words[0]);

    if (name === 'git') {
      checkGit(words, out);
    } else if (name === 'unity') {
      const sub = (words.find((w, k) => k > 0 && !w.startsWith('-')) || '').toLowerCase();
      if (sub === 'command' && !words.some((w) => w === '-h' || w === '--help')) {
        const hasPath = words.some((w) => w === '--project-path' || w.startsWith('--project-path=')) || /UNITY_PROJECT_PATH/.test(cmd);
        if (!hasPath) out.deny.push(`unity command without --project-path may drive another Editor. Add --project-path '${PROJECT}'.`);
        else if (!words.includes('--caller')) out.context.push('unity command: CLAUDE.md asks for `--caller plugin --skill <skill name>` on every call.');
      }
    }
  }
}

function checkPowerShellQuoting(cmd, out) {
  if (!IS_WIN) return;
  let tmp;
  try {
    fs.mkdirSync(STATE_DIR, { recursive: true });
    tmp = path.join(STATE_DIR, `ps-${process.pid}-${Date.now()}.ps1.txt`);
    fs.writeFileSync(tmp, cmd, 'utf8');
    const r = spawnSync('powershell.exe', [
      '-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File', path.join(HOOK_DIR, 'ps-quote-check.ps1'), tmp,
    ], { encoding: 'utf8', timeout: 12000, windowsHide: true });
    if (r.status !== 0 || !r.stdout) return;
    const res = JSON.parse(r.stdout.trim() || '{}');
    const list = (v) => (Array.isArray(v) ? v : v ? [v] : []);
    const errors = list(res.parseErrors);
    const quotes = list(res.quoteIssues);
    const empties = list(res.emptyArgs);
    if (errors.length) {
      out.deny.push('Windows PowerShell 5.1 cannot parse this command, so it would not run:\n'
        + errors.slice(0, 4).map((e) => `  line ${e.line}, col ${e.column}: ${e.message}`).join('\n')
        + '\nCommon causes: unbalanced quotes; `&&`/`||` (not in 5.1, use `;` and `if ($?) { }`);'
        + ' a here-string whose closing \'@ / "@ is not at column 0; `"` inside "..." must be written as `" or "".');
    }
    if (quotes.length) {
      out.deny.push('Windows PowerShell 5.1 drops bare double quotes inside arguments of native programs,'
        + ' so the program would receive a different value:\n'
        + quotes.slice(0, 4).map((q) => `  ${q.program} (line ${q.line}): ${q.arg}`).join('\n')
        + '\nFix: escape each inner quote as \\" (e.g. \'Debug.Log(\\"x\\")\'), run the command through the Bash tool'
        + ' (Git Bash passes quotes intact), or put the payload in a file and pass its path.');
    }
    if (empties.length) {
      out.context.push('PowerShell 5.1 drops empty string arguments of native programs: '
        + empties.slice(0, 3).map((q) => `${q.program} ${q.arg}`).join('; ') + '. Check that this is intended.');
    }
  } catch { /* fail open */ } finally {
    if (tmp) { try { fs.unlinkSync(tmp); } catch { /* ignore */ } }
  }
}

// ---------------------------------------------------------------- C# / UI text checks

// Splits C# into string literals and code with strings and comments blanked (line breaks kept).
function scanCSharp(text) {
  const strings = []; let code = ''; let line = 1; let i = 0; const n = text.length;
  while (i < n) {
    const c = text[i]; const d = text[i + 1];
    if (c === '\n') { line++; code += '\n'; i++; continue; }
    if (c === '/' && d === '/') { while (i < n && text[i] !== '\n') i++; continue; }
    if (c === '/' && d === '*') {
      i += 2;
      while (i < n && !(text[i] === '*' && text[i + 1] === '/')) { if (text[i] === '\n') { line++; code += '\n'; } i++; }
      i += 2; continue;
    }
    let j = i; let verbatim = false;
    while (text[j] === '$' || text[j] === '@') { if (text[j] === '@') verbatim = true; j++; }
    if (text[j] === '"') {
      const start = line;
      if (text.startsWith('"""', j)) {
        let q = 0; while (text[j + q] === '"') q++;
        const delim = '"'.repeat(q); let k = j + q; let val = '';
        while (k < n && !text.startsWith(delim, k)) { if (text[k] === '\n') { line++; code += '\n'; } val += text[k]; k++; }
        strings.push({ line: start, value: val }); code += '""'; i = k + q; continue;
      }
      let k = j + 1; let val = '';
      while (k < n) {
        const ch = text[k];
        if (verbatim) {
          if (ch === '"') { if (text[k + 1] === '"') { val += '"'; k += 2; continue; } break; }
          if (ch === '\n') { line++; code += '\n'; }
        } else {
          if (ch === '\\') { val += text[k + 1] || ''; k += 2; continue; }
          if (ch === '"' || ch === '\n') break;
        }
        val += ch; k++;
      }
      strings.push({ line: start, value: val }); code += '""';
      i = text[k] === '"' ? k + 1 : k; continue;
    }
    if (c === "'") {
      let k = i + 1; if (text[k] === '\\') k += 2; else k += 1;
      while (k < n && text[k] !== "'" && text[k] !== '\n') k++;
      code += "' '"; i = text[k] === "'" ? k + 1 : k; continue;
    }
    code += c; i++;
  }
  return { strings, code };
}

const CYRILLIC = /[Ѐ-ӿ]/;
const STRING_ID_CALL = /\.(SetFloat|SetInt|SetInteger|SetColor|SetVector|SetTexture|SetMatrix|SetBuffer|SetConstantBuffer|SetFloatArray|SetVectorArray|SetColorArray|SetMatrixArray|GetFloat|GetInt|GetInteger|GetColor|GetVector|GetTexture|GetMatrix|HasProperty|HasFloat|HasInt|HasInteger|HasColor|HasVector|HasTexture|SetBool|GetBool|SetTrigger|ResetTrigger|CrossFade|CrossFadeInFixedTime|PlayInFixedTime)\s*\(\s*""/;
const STATIC_FIELD = /^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|private|protected|internal|new|unsafe|volatile)\s+)*static\s+(?!readonly\b|class\b|void\b|extern\b|partial\b|async\b|implicit\b|explicit\b|operator\b|abstract\b|record\b|struct\b|interface\b|enum\b)(?:(?:public|private|protected|internal|volatile)\s+)*(?:event\s+)?[\w.<>\[\],?]+(?:\s*<[^;=()]*>)?\??\s+\w+\s*(?:=(?!>)|;|\{\s*get\s*;\s*(?:(?:private|protected|internal)\s+)?set\s*;)/;
const PUBLIC_DECL = /\bpublic\s+(?:(?:static|abstract|sealed|partial|readonly|virtual|override|async|new|unsafe|required)\s+)*(?:(?:class|struct|interface|enum|record)\s+\w+|[\w.<>\[\],?]+\s+\w+\s*(?:\(|\{|=>|;|=))/;

function newText(tool, ti) {
  if (tool === 'Write') return ti.content || '';
  if (tool === 'Edit') return ti.new_string || '';
  if (tool === 'MultiEdit') return (ti.edits || []).map((e) => e.new_string || '').join('\n');
  return '';
}

function snippet(s) { const t = s.trim(); return t.length > 110 ? `${t.slice(0, 107)}...` : t; }

function checkCSharp(rel, text, st) {
  const notes = [];
  if (!text) return notes;
  const { strings, code } = scanCSharp(text);
  const codeLines = code.split('\n');
  const srcLines = text.split('\n');

  const idHits = [];
  codeLines.forEach((l, k) => { if (STRING_ID_CALL.test(l)) idHits.push(snippet(srcLines[k] ?? l)); });
  if (idHits.length) {
    notes.push('Shader/Animator parameter passed as a string (AGENTS.md: use cached IDs, '
      + '`private static readonly int FooId = Shader.PropertyToID("_Foo")` / `Animator.StringToHash("Foo")`):\n'
      + idHits.slice(0, 5).map((h) => `  ${h}`).join('\n'));
  }

  const ru = strings.filter((s) => CYRILLIC.test(s.value));
  if (ru.length) {
    notes.push('Non-English text in C# string literals. AGENTS.md: editor and in-game UI, logs and messages shown to the user'
      + ' are English unless the user asked otherwise:\n'
      + ru.slice(0, 5).map((s) => `  "${snippet(s.value)}"`).join('\n'));
  }

  let fileLines = null;
  try { fileLines = fs.readFileSync(path.join(PROJECT, rel), 'utf8').split('\n'); } catch { /* ignore */ }
  const statics = [];
  codeLines.forEach((l, k) => {
    if (!STATIC_FIELD.test(l) || /\bconst\b/.test(l)) return;
    const src = srcLines[k] ?? l;
    if (/AutoStaticsCleanup/.test(src)) return;
    let prev = k > 0 ? srcLines[k - 1] : '';
    if (fileLines) {
      const at = fileLines.findIndex((fl) => fl.trim() === src.trim());
      if (at > 0) prev = fileLines[at - 1];
    }
    if (/AutoStaticsCleanup/.test(prev)) return;
    statics.push(snippet(src));
  });
  if (statics.length) {
    notes.push('Mutable static state without [AutoStaticsCleanup] (CLAUDE.md: statics are cleaned by'
      + ' [AutoStaticsCleanup], and the containing type must be partial). Add it or leave a comment why not:\n'
      + statics.slice(0, 5).map((s) => `  ${s}`).join('\n'));
  }

  const m = rel.match(/^Assets\/(Plugins\/FrozenBox|Scripts)\/([^/]+)\//);
  if (m && PUBLIC_DECL.test(code)) {
    const moduleDir = `Assets/${m[1]}/${m[2]}`;
    const readme = `${moduleDir}/README.md`;
    st.readmeReminded = st.readmeReminded || [];
    if (fs.existsSync(path.join(PROJECT, readme)) && !st.readmeReminded.includes(moduleDir)) {
      st.readmeReminded.push(moduleDir);
      notes.push(`Public declarations changed in ${moduleDir}. If the module contract changed (API, invariants,`
        + ` serialization, lifecycle, traps), update ${readme} in the same commit.`);
    }
  }
  return notes;
}

function checkUiMarkup(text) {
  const stripped = text.replace(/<!--[\s\S]*?-->/g, '').replace(/\/\*[\s\S]*?\*\//g, '');
  const hit = stripped.split('\n').find((l) => CYRILLIC.test(l));
  return hit ? [`Non-English text in UI markup (AGENTS.md: UI is English by default): ${snippet(hit)}`] : [];
}

// ---------------------------------------------------------------- shutdown request detection

// Word boundaries that work for Cyrillic (JS \b is ASCII-only).
const WL = '(?<!\\p{L})'; const WR = '(?!\\p{L})';
const ure = (s) => new RegExp(s, 'u');
const PC = `${WL}(пк|компьютер\\p{L}*|комп|компа|ноут\\p{L}*|pc|computer|machine)${WR}`;
const INTENT_CANCEL = [
  ure(`${WL}(не|don'?t|do not|never)\\s+(выключа\\p{L}*|выключи\\p{L}*|выруба\\p{L}*|shut\\s*down|turn\\s+off|power\\s+off)`),
  ure(`${WL}(отмени\\p{L}*|cancel)\\s+(выключени\\p{L}*|shutdown)`),
];
const INTENT_DISCUSS = ure(`${WL}(если|хук\\p{L}*|hook\\p{L}*|if|how to)${WR}`);
const INTENT_ARM = [
  ure(`${WL}(выключи|выруби)${WR}[^.]{0,30}?${PC}`),
  ure(`${WL}(прошу|попрошу|можешь|нужно|надо|please)${WR}[^.]{0,40}?${WL}(выключить|вырубить|shut\\s*down|turn\\s+off|power\\s+off)${WR}[^.]{0,30}?${PC}`),
  ure(`${WL}заверши${WR}\\s+работу\\s+(пк|компьютера)${WR}`),
  ure(`${WL}(shut\\s*down|turn\\s+off|power\\s+off)\\s+(the\\s+|my\\s+|this\\s+)?(pc|computer|machine)${WR}`),
];

// 'arm' | 'cancel' | null. Sentences that discuss the feature ("if I ask...", "hook") do not count.
function shutdownIntent(prompt) {
  if (!prompt) return null;
  // Ignore code and quoted text: a request quoted while discussing it is not a request.
  const text = prompt.toLowerCase()
    .replace(/```[\s\S]*?```/g, ' ')
    .replace(/`[^`]*`/g, ' ')
    .replace(/«[^»]*»|"[^"\n]*"|“[^”]*”/g, ' ');
  let result = null;
  for (const s of text.split(/[.!?\n]+/)) {
    if (INTENT_CANCEL.some((r) => r.test(s))) { result = 'cancel'; continue; }
    if (INTENT_DISCUSS.test(s)) continue;
    if (INTENT_ARM.some((r) => r.test(s))) result = 'arm';
  }
  return result;
}

function lastTurnWaitsForUser(input) {
  if (typeof input.last_assistant_message === 'string' && /\?\s*$/.test(input.last_assistant_message.trim())) return true;
  try {
    const p = input.transcript_path;
    if (!p) return false;
    const fd = fs.openSync(p, 'r'); const size = fs.fstatSync(fd).size;
    const len = Math.min(size, 400000); const buf = Buffer.alloc(len);
    fs.readSync(fd, buf, 0, len, size - len); fs.closeSync(fd);
    const lines = buf.toString('utf8').split('\n').filter(Boolean).reverse();
    let lastText = null;
    for (const raw of lines) {
      let e; try { e = JSON.parse(raw); } catch { continue; }
      const msg = e.message || {};
      const content = Array.isArray(msg.content) ? msg.content : [];
      if (e.type === 'user' && content.some((b) => b.type === 'text') ) break;
      if (e.type === 'user' && typeof msg.content === 'string') break;
      if (e.type !== 'assistant') continue;
      for (const b of [...content].reverse()) {
        if (b.type === 'tool_use' && /wrap_up$/.test(b.name || '') && b.input && b.input.blocked === true) return true;
        if (b.type === 'text' && lastText === null) lastText = b.text || '';
      }
    }
    return lastText !== null && /\?\s*$/.test(lastText.trim());
  } catch { return false; }
}

// ---------------------------------------------------------------- handlers

async function onSessionStart() {
  const parts = [];
  const gitStatus = runAsync('git', ['status', '--porcelain=v2', '--branch', '--untracked-files=normal'], { timeoutMs: 8000 });
  const unityExe = fs.existsSync(UNITY_EXE) ? UNITY_EXE : 'unity';
  const unity = runAsync(unityExe, ['status', '--project-path', PROJECT, '--format', 'json', '--no-banner'], { timeoutMs: 12000 });
  const rider = new Promise((resolve) => {
    const s = net.connect({ host: '127.0.0.1', port: RIDER_MCP_PORT });
    const end = (ok) => { try { s.destroy(); } catch { /* ignore */ } resolve(ok); };
    s.setTimeout(800, () => end(false)); s.on('connect', () => end(true)); s.on('error', () => end(false));
  });
  const [gs, us, riderOk] = await Promise.all([gitStatus, unity, rider]);

  if (gs.code === 0) {
    let branch = '?'; let ab = ''; let staged = 0; let unstaged = 0; let untracked = 0; let conflicts = 0;
    for (const l of gs.out.split(/\r?\n/)) {
      if (l.startsWith('# branch.head ')) branch = l.slice(14).trim();
      else if (l.startsWith('# branch.ab ')) {
        const [a, b] = l.slice(12).trim().split(/\s+/);
        if (a !== '+0' || b !== '-0') ab = ` (${a}/${b} vs upstream)`;
      } else if (l.startsWith('1 ') || l.startsWith('2 ')) {
        const xy = l.slice(2, 4);
        if (xy[0] !== '.') staged++;
        if (xy[1] !== '.') unstaged++;
      } else if (l.startsWith('u ')) conflicts++;
      else if (l.startsWith('? ')) untracked++;
    }
    const dirty = staged + unstaged + untracked + conflicts;
    parts.push(`git: branch ${branch}${ab}; `
      + (dirty ? `uncommitted work of the user: ${staged} staged, ${unstaged} modified, ${untracked} untracked${conflicts ? `, ${conflicts} CONFLICTS` : ''}`
        + ' (do not reset/stash/overwrite it, AGENTS.md)' : 'working tree clean'));
  } else {
    const why = (gs.err || gs.out).split(/\r?\n/)[0] || (gs.code === -2 ? 'timeout' : 'git not found');
    parts.push(`git status failed: ${why.slice(0, 160)}`);
  }

  try {
    const j = JSON.parse(us.out);
    const inst = (j.data && (j.data.items || j.data.instances)) || [];
    if (j.success && inst.length) parts.push(`Unity: ${inst.map((x) => `${x.instanceName || x.role || 'Editor'} ${x.state} (${x.editorVersion || x.version || '?'})`).join('; ')}`);
    else parts.push(`Unity: not ready (${(j.errors && j.errors[0] && j.errors[0].code) || 'no instances'}).`);
  } catch { parts.push(`Unity CLI: no answer${us.code === -2 ? ' (timeout)' : ''}.`); }

  parts.push(riderOk ? `Rider MCP port ${RIDER_MCP_PORT}: listening.` : `Rider MCP port ${RIDER_MCP_PORT}: not listening (Rider closed or port changed).`);

  try { // drop state files older than a week
    for (const f of fs.readdirSync(STATE_DIR)) {
      const fp = path.join(STATE_DIR, f);
      if (f.endsWith('.json') && Date.now() - fs.statSync(fp).mtimeMs > 7 * 864e5) fs.unlinkSync(fp);
    }
  } catch { /* ignore */ }

  emit({ hookSpecificOutput: { hookEventName: 'SessionStart', additionalContext: `${TAG} ${parts.join(' | ')}` } });
}

function onPrompt(input) {
  const sid = input.session_id; const st = loadState(sid);
  const intent = shutdownIntent(input.prompt || '');
  const ctx = []; let sys = null;
  if (st.shutdown && st.shutdown.scheduled) { cancelShutdown(); st.shutdown.scheduled = false; }
  if (intent === 'cancel' && st.shutdown && st.shutdown.armed) {
    st.shutdown = { armed: false };
    sys = 'PC shutdown after the task: cancelled.';
    ctx.push('The user cancelled the shutdown after the task (hook disarmed).');
  } else if (intent === 'arm') {
    st.shutdown = { armed: true, at: Date.now() };
    sys = 'PC shutdown armed: when this task ends, Claude closes and the PC shuts down '
      + `(${SHUTDOWN_DELAY_DONE}s after the end, ${SHUTDOWN_DELAY_WAITING / 60} min if Claude is waiting for you). Send "не выключай" to cancel.`;
    ctx.push(`${TAG} Shutdown after the task is armed by the user's message. The hooks schedule it at the end`
      + ' of the turn (and after 5 minutes if you wait for an answer). Tell the user it is armed. If the user did not'
      + ' actually ask for a shutdown, say so: they can cancel with "не выключай" or `node .claude/hooks/guard.mjs shutdown-cancel`.');
  } else if (st.shutdown && st.shutdown.armed) {
    ctx.push(`${TAG} Shutdown after the task is still armed from an earlier message.`);
  }
  saveState(sid, st);
  const outObj = {};
  if (sys) outObj.systemMessage = sys;
  if (ctx.length) outObj.hookSpecificOutput = { hookEventName: 'UserPromptSubmit', additionalContext: ctx.join('\n') };
  if (sys || ctx.length) emit(outObj);
}

function waitForUser(sid, reason) {
  const st = loadState(sid);
  if (!st.shutdown || !st.shutdown.armed) return null;
  if (scheduleShutdown(SHUTDOWN_DELAY_WAITING)) {
    st.shutdown.scheduled = true; st.shutdown.waiting = reason; st.shutdown.waitingSince = Date.now();
    saveState(sid, st);
    return `PC shutdown armed: Claude is waiting for you (${reason}). Without an answer, Claude closes and the PC shuts down in ${SHUTDOWN_DELAY_WAITING / 60} min.`;
  }
  return null;
}

function onPreTool(input) {
  const tool = input.tool_name; const ti = input.tool_input || {};
  const out = { deny: [], ask: [], context: [] };
  let sys = null;

  if (FILE_TOOLS.has(tool)) {
    const file = ti.file_path || ti.notebook_path;
    const rel = relToProject(file);
    if (rel !== null) {
      const abs = path.join(PROJECT, rel);
      if (UNITY_YAML_EXTS.has(path.extname(rel).toLowerCase()) && fs.existsSync(abs)) {
        out.ask.push(`${rel} is a Unity serialized asset. Project rules prefer changing it through the Editor`
          + ' (Unity CLI / Editor API). Approve if the Editor is unavailable or a direct text edit is intended.');
      }
    }
  } else if (SHELL_TOOLS.has(tool) && typeof ti.command === 'string') {
    checkShell(tool, ti.command, out);
    if (tool === 'PowerShell') checkPowerShellQuoting(ti.command, out);
  } else if (tool === 'AskUserQuestion') {
    sys = waitForUser(input.session_id, 'question');
  }

  const hso = { hookEventName: 'PreToolUse' };
  if (out.deny.length) { hso.permissionDecision = 'deny'; hso.permissionDecisionReason = out.deny.join('\n\n'); }
  else if (out.ask.length) { hso.permissionDecision = 'ask'; hso.permissionDecisionReason = out.ask.join('\n\n'); }
  if (out.context.length) hso.additionalContext = out.context.join('\n');
  const res = {};
  if (hso.permissionDecision || hso.additionalContext) res.hookSpecificOutput = hso;
  if (sys) res.systemMessage = sys;
  if (Object.keys(res).length) emit(res);
}

function onPostTool(input) {
  const sid = input.session_id; const tool = input.tool_name; const ti = input.tool_input || {};
  if (!FILE_TOOLS.has(tool) && !fs.existsSync(statePath(sid))) return; // fast path
  const st = loadState(sid); let dirty = false; const notes = [];

  const sd = st.shutdown;
  if (sd && sd.armed && sd.scheduled && sd.waiting) {
    const answered = sd.waiting === 'question' ? tool === 'AskUserQuestion' : Date.now() - (sd.waitingSince || 0) > 3000;
    if (answered) { cancelShutdown(); sd.scheduled = false; sd.waiting = null; dirty = true; }
  }

  if (FILE_TOOLS.has(tool)) {
    const rel = relToProject(ti.file_path || ti.notebook_path);
    if (rel !== null) {
      st.touched = st.touched || [];
      if (!st.touched.includes(rel)) st.touched.push(rel);
      dirty = true;
      const ext = path.extname(rel).toLowerCase();
      if (ext === '.cs') notes.push(...checkCSharp(rel, newText(tool, ti), st));
      else if (ext === '.uxml' || ext === '.uss') notes.push(...checkUiMarkup(newText(tool, ti)));
    }
  }
  if (dirty) saveState(sid, st);
  if (notes.length) emit({ hookSpecificOutput: { hookEventName: 'PostToolUse', additionalContext: `${TAG}\n${notes.join('\n\n')}` } });
}

function onNotification(input) {
  const type = input.notification_type || '';
  if (type && !/permission|elicitation/.test(type)) return;
  const sys = waitForUser(input.session_id, 'permission or input request');
  if (sys) emit({ systemMessage: sys });
}

async function onStop(input) {
  const sid = input.session_id; const st = loadState(sid);
  const messages = [];

  // 1. Files created under Assets/ this session that have no .meta yet (Unity has not imported them):
  //    committing them without .meta breaks GUID references for everyone else.
  const touched = (st.touched || []).filter((r) => !isGeneratedPath(r) && fs.existsSync(path.join(PROJECT, r)));
  const noMeta = touched.filter((r) => /^Assets\//.test(r) && !r.endsWith('.meta')
    && !r.split('/').some((seg) => seg.endsWith('~') || seg.startsWith('.'))
    && !fs.existsSync(path.join(PROJECT, `${r}.meta`)));
  const noMetaDirs = new Set();
  for (const r of noMeta) {
    // Parent folders created this session need their own .meta as well.
    const segs = r.split('/');
    for (let k = 2; k < segs.length; k++) {
      const dir = segs.slice(0, k).join('/');
      if (!fs.existsSync(path.join(PROJECT, `${dir}.meta`))) noMetaDirs.add(dir);
    }
  }
  const missing = [...noMeta, ...noMetaDirs];
  if (missing.length) {
    const text = 'Assets created in this session have no .meta yet (Unity has not imported them):\n'
      + missing.slice(0, 15).map((l) => `  ${l}`).join('\n')
      + '\nRefresh the AssetDatabase through Unity CLI (or ask the user to focus the Editor) so the .meta files are'
      + ' generated before anything is committed; never hand-write .meta files. If the Editor is unavailable, tell the user.';
    if (!input.stop_hook_active) { emit({ decision: 'block', reason: text }); return; }
    messages.push(text);
  }
  st.touched = [];

  // 2. Shutdown after the task.
  if (st.shutdown && st.shutdown.armed) {
    const waiting = lastTurnWaitsForUser(input);
    const delay = waiting ? SHUTDOWN_DELAY_WAITING : SHUTDOWN_DELAY_DONE;
    if (scheduleShutdown(delay)) {
      st.shutdown.scheduled = true; st.shutdown.waiting = null;
      messages.push(`Claude closes and the PC shuts down in ${delay >= 120 ? `${delay / 60} min` : `${delay}s`}`
        + `${waiting ? ' (Claude is waiting for your answer)' : ''}. Send any message to postpone it, "не выключай" to cancel.`);
    } else {
      messages.push('PC shutdown could not be scheduled (Task Scheduler registration failed).');
    }
  }
  saveState(sid, st);
  if (messages.length) emit({ systemMessage: messages.join('\n\n') });
}

function onShutdownCancel() {
  cancelShutdown();
  try {
    for (const f of fs.readdirSync(STATE_DIR)) {
      if (!f.endsWith('.json')) continue;
      const fp = path.join(STATE_DIR, f);
      const st = JSON.parse(fs.readFileSync(fp, 'utf8'));
      if (st.shutdown) { st.shutdown = { armed: false }; fs.writeFileSync(fp, JSON.stringify(st)); }
    }
  } catch { /* ignore */ }
  process.stdout.write('Shutdown cancelled and disarmed for all sessions.\n');
}

// ---------------------------------------------------------------- main

const mode = process.argv[2] || '';
const handlers = {
  'session-start': onSessionStart,
  prompt: onPrompt,
  'pre-tool': onPreTool,
  'post-tool': onPostTool,
  notification: onNotification,
  stop: onStop,
  'shutdown-cancel': onShutdownCancel,
  'shutdown-status': () => process.stdout.write(`${(shutdownScript('Status').stdout || '').trim()}\n`),
};
const manual = mode.startsWith('shutdown-') || mode === 'test-intent';

let input = {};
if (!manual) {
  try { const raw = fs.readFileSync(0, 'utf8'); input = raw.trim() ? JSON.parse(raw) : {}; } catch { input = {}; }
}
try {
  if (mode === 'test-intent') process.stdout.write(`${shutdownIntent(process.argv.slice(3).join(' '))}\n`);
  else if (handlers[mode]) await handlers[mode](input);
} catch (e) {
  if (process.env.CLAUDE_HOOKS_DEBUG) process.stderr.write(String(e && e.stack || e));
}
process.exit(0);
