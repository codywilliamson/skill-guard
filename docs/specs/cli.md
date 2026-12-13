# CLI spec

Reference for every command, flag and output mode. Behavior described here is the contract the tests check. When behavior and spec disagree, fix one of them in the same change.

## Commands

| command | does |
|---|---|
| `skill-guard check [dir]` | Lint and scan the skills, agents, commands, instruction files and settings under `dir` (default `.`). Exit 1 on an error, or a warning under `--strict`. |
| `skill-guard update` | Replace this install with the latest GitHub release. The only command that uses the network. |
| `skill-guard skill` | Print the agent skill (`skills/skill-guard/SKILL.md`, embedded in the exe) to stdout. |
| `skill-guard help [command]` | The same text as `skill-guard <command> --help`. |

## Flags

| flag | commands | meaning |
|---|---|---|
| `--sarif <file>` | `check` | Also write SARIF 2.1.0 to `file`, creating its folder. Every rule is listed in `tool.driver.rules`. |
| `--strict` | `check` | Warnings fail the run too. |
| `--check` | `update` | Report the current and latest version and stop. No download, exit 0 whether or not an update exists. |
| `--yes` | `update` | Skip the confirmation question. Without a terminal, or in agent mode, update refuses to run without it. |
| `--force` | `update` | Update a dev build (version `0.0.0`), which otherwise refuses. |
| `--json` | `check`, `update` | JSON on stdout, one object per line. Errors go to stderr as JSON. |
| `--agent` | all | Force agent mode, even without an agent env var. |
| `--plain` | all | Plain output even on a terminal. |
| `--verbose` | all | Show child process output on stderr and turn live widgets off. |
| `--help` | all | One screen: usage, flags, examples and the exit codes. Every command has its own examples. |
| `--version` | root | Print the version and the runtime identifier: `0.1.0 (win-x64)`. The first word is the version. |

## Environment

| variable | meaning |
|---|---|
| `GITHUB_ACTIONS` | `true` makes `check` also print one `::error`/`::warning` annotation per finding to stdout (not in json mode). |
| `GITHUB_STEP_SUMMARY` | With `GITHUB_ACTIONS`, `check` appends a markdown table of entries and findings to this file. |
| `SKILL_GUARD_RELEASES_URL` | For tests. The full url `update` fetches the latest-release json from, instead of `https://api.github.com/repos/codywilliamson/skill-guard/releases/latest`. When set, only plain http to loopback addresses is accepted, redirects included. |

## Output modes

| mode | when | shape |
|---|---|---|
| json | `--json` | One JSON object per line, snake_case keys, sorted, relative paths. |
| plain | `--plain`, `CI` set, or stdout redirected | No escape bytes, stable line prefixes, no live widgets. |
| agent | `--agent`, or an agent env var: `CLAUDECODE`, `CODEX_SANDBOX`, `CODEX_SANDBOX_NETWORK_DISABLED` | Plain output, never prompts, plus one summary line on stderr. |
| pretty | everything else (a terminal) | Aligned columns, humanized sizes, counts and times, a spinner per step, clickable paths (OSC 8). `NO_COLOR` drops color. |

The first match wins, in this order: `--json`, `--plain`, agent flag or env var, `CI` or redirected stdout, pretty. Only pretty mode may start live widgets.

Results go to stdout. Progress, warnings, errors and the agent footer go to stderr.

### What check reads

Inside a git work tree: `git ls-files --cached --others --exclude-standard`, so tracked files plus new ones that aren't ignored. Outside one: every file under `dir`, skipping `.git`, `node_modules`, `bin`, `obj` and reparse points. Files over 2 MB or with a NUL byte in the first 8000 bytes are skipped as binary. CRLF is read as LF. `.skill-guard.json` at the root holds `{"exclude": [globs]}`; `**` spans folders, `*` and `?` stay inside one. A config that doesn't parse is exit 2.

Lint targets: every `SKILL.md` (expected name: its folder), and `agents/*.md` and `commands/*.md` directly under the root, `.claude/`, or a plugin root (a folder holding `.claude-plugin/plugin.json`). Text a model reads, for injection rules: those folders, `skills/`, any folder holding a `SKILL.md`, and files named `CLAUDE.md`, `AGENTS.md` or `GEMINI.md` anywhere. Settings policy: `settings.json` and `.claude/settings.json`.

Rule ids are stable and listed in `src/SkillGuard/Features/Check/Rules.cs`. Findings sort by file, line, then rule. Entries sort by listing size, largest first, then name.

### Pretty output

A budget table (kind, name, listing chars, body chars) with totals in tokens (chars / 4, rounded half up), then one line per finding (`✗` error, `!` warning, location, message, dim rule id, dim detail underneath), then one summary line: `✓ 77 files, 22 entries clean, 8 warnings in 120ms` or `✗ 2 errors, 8 warnings in 77 files, 22 entries 120ms`. The unit tests render this into a fixed-width in-memory terminal (`FakeTerminal`) and compare the text.

### Plain and agent output

Plain prints `entry <kind> <name> listing <n> body <n>` per entry, one `budget ...` line, then per finding `error|warning <file>:<line> <rule> <message>` with an indented detail line when there is one, then `ok|FAILED <n> files, <n> entries, <n> errors, <n> warnings (<time>)`. Agent mode drops the entry and budget lines and ends stderr with `check: <n> files, <n> entries, <n> errors, <n> warnings, <time>`.

### JSON shapes

`check --json` prints `entry` lines, then `finding` lines, then one `summary` line. `detail` is omitted when empty.

```json
{"type":"entry","kind":"skill","name":"tidy","file":"skills/tidy/SKILL.md","listing":9,"body":6}
{"type":"finding","rule":"lint/unknown-field","severity":"error","file":"skills/typo/SKILL.md","line":4,"message":"unknown skill frontmatter field \"colour\""}
{"type":"summary","ok":false,"files":2,"entries":2,"errors":1,"warnings":0,"listing_chars":10,"body_chars":9}
```

Keys keep the order shown and apostrophes are written as is. There is no `schema_version` field: a shape only ever gains keys, never loses or renames one, and a breaking change bumps the major version of the tool and is recorded in `docs/decisions.md`.

In json mode an expected failure prints this to stderr instead of text. `hint` is omitted when there is none.

```json
{"error":"directory 'nope' does not exist","hint":"try: skill-guard check .","exit_code":2}
```

Errors from the argument parser itself (an unknown flag) are text on stderr, still exit 2.

### update

`skill-guard update` asks GitHub for the latest release (`GET` with a `User-Agent: skill-guard/<version>` header, no auth, nothing else about you or the machine), and compares its tag with the running version. If the tag is not newer it prints the result and exits 0. `--check` stops there too, when a newer release exists.

Otherwise it picks the archive for the running runtime id (`skill-guard-<version>-win-x64.zip`, `-linux-x64.tar.gz` or `-osx-arm64.tar.gz`; any other id is exit 1 with a hint to download by hand), downloads it and its `.sha256` next to it, and checks the hash. A missing, malformed or mismatching checksum is exit 1 and nothing is installed. Only https urls on GitHub's hosts are followed (`api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com`), redirects included, at most 5 by hand. Each fetch has a 5 minute limit and a size cap (archive 64 MB, 256 MB unpacked), and archive entries that are links, special files or outside the unpack folder are refused.

It installs next to the running exe. The archive is unpacked into a hidden folder in that directory, then each file is swapped in: a leftover `<name>.old` is deleted, the existing file is renamed to `<name>.old`, the new one is moved in. A failure at any step renames everything back. Windows lets a running exe be renamed but not overwritten, which is why it renames first. The `.old` files stay until the next `update` run of any outcome (up to date, `--check` or updating) deletes them, and a locked one is left quietly. When an old copy is locked because a running copy still holds it, the current file is renamed to `<name>.old.<n>` instead. A dev build, or a process that is not the `skill-guard` executable, is not updated.

On a terminal update asks before replacing. `--yes` skips the question. In agent mode or without a terminal, no `--yes` is exit 2 with the hint `try: skill-guard update --yes`.

Plain mode prints one line, `update <status> <current> <latest>`, where status is `up_to_date`, `available` (`--check` only) or `updated`. After a successful update a note on stderr says a running `skill-guard` keeps the old version until restarted. `--json` prints one object:

```json
{"asset":"skill-guard-1.5.2-win-x64.zip","current":"1.5.1","files":1,"latest":"1.5.2","status":"updated"}
```

`asset` and `files` (how many files were installed) are omitted unless status is `updated`. Agent mode adds the footer `update: 1.5.1 -> 1.5.2, 2.3s`.

### Errors

Text mode prints `skill-guard: message` to stderr, naming the value that was wrong, then one indented line with the hint. The hint carries its own label: `try: skill-guard check .` is a literal next command.

### Prompts

`update` is the one command that asks, and an end-to-end test covers the agent-mode refusal. `RunContextTests` covers the rest as a unit.

## Exit codes

| code | meaning |
|---|---|
| 0 | Success. |
| 1 | `check` found an error (or a warning under `--strict`), or `update` failed to fetch, verify or install. |
| 2 | Usage error: bad arguments, unknown command, a directory that does not exist, a missing `--yes`. |
| 3 | Cancelled with ctrl+c. |
| 4 | Declined a confirmation (`update`'s question on a terminal). |

## Agent skill

