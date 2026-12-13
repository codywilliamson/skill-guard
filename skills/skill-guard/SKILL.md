---
name: skill-guard
description: Use when adding or changing agent skills (SKILL.md), subagents, slash commands, CLAUDE.md/AGENTS.md or Claude Code settings.json, to lint frontmatter, measure context cost and scan for hidden unicode, prompt injection and risky shell before committing.
---

# skill-guard

A native CLI that checks a folder of agent instructions. Run it before committing a skill, and read its output the way you'd read a failing test.

## Commands

- `skill-guard check [dir]` lints and scans `dir` (default `.`). Exit 1 means an error was found, or a warning under `--strict`.
- `skill-guard update` replaces this skill-guard with the latest GitHub release. It is the only command that uses the network. `--check` only reports versions, `--yes` skips the question.
- `skill-guard help <command>` prints flags, examples and exit codes.
- `skill-guard skill` prints this file.

## What check looks at

Inside a git repo it reads the tracked files; outside one it walks the folder. `.skill-guard.json` at the root can skip paths: `{"exclude": ["vendor/**"]}`.

- Every `SKILL.md`, plus `agents/*.md` and `commands/*.md` at the root, under `.claude/`, and in any plugin folder (one with `.claude-plugin/plugin.json`). Frontmatter keys are checked against Claude Code's real field lists. Names must match their folder or file.
- What each entry costs: names and descriptions load on every session, bodies only when invoked.
- Invisible unicode in every text file. Unicode Tag payloads are decoded, so the finding says what the hidden text says.
- Prompt-injection phrasing in text a model reads: `CLAUDE.md`, `AGENTS.md`, skills, agents, commands, `.claude/`.
- Pipe-to-shell, exfiltration and `rm -rf $VAR` in `.sh`; download-to-`Invoke-Expression` and encoded commands in `.ps1`.
- `settings.json` and `.claude/settings.json`: `bypassPermissions`, allow rules with no argument filter, hooks that aren't `$HOME` or project relative.
- A skill folder with no `SKILL.md`, or a `SKILL.md` that `.gitignore` hides.

## Flags

- `--json` prints one object per line: `entry` lines, then `finding` lines, then one `summary`.
- `--sarif <file>` also writes SARIF 2.1.0 for GitHub code scanning.
- `--strict` fails on warnings too.
- `--agent` forces agent output: findings only, plus one footer line on stderr. `CLAUDECODE` and `CODEX_SANDBOX` switch it on by themselves.
- `--plain` forces plain output.

Under GitHub Actions (`GITHUB_ACTIONS=true`) it also prints one annotation per finding and appends a table to the job summary.

## JSON shapes

```json
{"type":"entry","kind":"skill","name":"tidy","file":"skills/tidy/SKILL.md","listing":31,"body":13}
{"type":"finding","rule":"lint/unknown-field","severity":"error","file":"skills/typo/SKILL.md","line":4,"message":"unknown skill frontmatter field \"colour\""}
{"type":"summary","ok":false,"files":3,"entries":2,"errors":1,"warnings":0,"listing_chars":32,"body_chars":19}
```

Rule ids (`lint/*`, `scan/*`, `settings/*`) are stable. Shapes only gain keys, so ignore ones you don't know.

## Fixing findings

- `lint/unknown-field` is almost always a typo. Claude Code ignores unknown keys without saying so.
- `lint/description-too-long`: the listing cuts at 1,536 characters. Move detail into the body.
- `lint/body-too-long`: move reference material into files next to `SKILL.md` and link them.
- `scan/unicode-tag`, `scan/zero-width`, `scan/bidi`: delete the characters. Nothing legitimate in a skill needs them.
- `scan/injection` in a file that documents attacks: exclude that file in `.skill-guard.json` rather than rewording the example.
- `lint/untracked-skill`: look for a `.gitignore` pattern matching the folder.

## Exit codes

| code | meaning |
|---|---|
| 0 | clean, or warnings only |
| 1 | errors found, or warnings under `--strict` |
| 2 | usage error, the hint names the fix |
| 3 | cancelled |
| 4 | declined a confirmation |

## Examples

```sh
skill-guard check
skill-guard check . --sarif skill-guard.sarif
skill-guard check plugins/acme --strict --json
skill-guard update --check
```
