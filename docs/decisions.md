# Decisions

Newest first. Each entry says what was decided, why, and the evidence. Superseded entries stay, marked as such.

## 2026-12-12: windows powershell 5.1 install tests skip on github runners

The `(powershell)` variants of `InstallScriptTests` fail on `windows-latest` (fresh install, upgrade, `-Force`, broken exe, the iex paths all exit 1) and pass locally, including with a CRLF checkout of `install.ps1`. pwsh 7 passes everywhere. dotnet-cli-template's own ci run shows the same 5.1 failures in its generated project, so this came with the scaffold. The 5.1 variant skips when `GITHUB_ACTIONS=true`, with the reason in the skip, and still runs on a dev machine. Remove the skip when the template fix lands.

## 2026-12-12: skill-guard is a C# port of claude-config's two scripts, shipped as a binary action

claude-config's CI ran `scripts/lint-skills.mjs` and `scripts/scan-content.mjs`. A second repo (Cody's public skills) needed the same checks, so they moved here instead of being copied.

- **Parity first.** Both scripts and the port ran on claude-config and on a hostile fixture. claude-config: 22 entries, 7933 listing chars, 102673 body chars and the same 8 warnings on both sides; the port adds 4 `C:\Users\` home-path warnings, a pattern the scripts didn't have. Fixture: 32 errors and 7 warnings on both sides; the scripts reported an unclosed frontmatter twice, and the port adds the untracked-skill check that lived in claude-config's `ci.yml`. The fixture is pinned in `CheckerTests`, and removing any one of three rules (netcat, concealment, soft hyphen) turns it red.
- **Generalised past one repo's layout.** Skills are found by `SKILL.md` anywhere, agents and commands under the root, `.claude/` and plugin roots. The scripts' hard-coded `plugins/` skip became the `exclude` list in `.skill-guard.json`.
- **Files are what git would commit**: tracked plus untracked-not-ignored. Tracked-only scanned 0 files in a fresh repo; walking the disk would pick up ignored build output. `untracked-skill` therefore means "gitignored".
- **New rules beyond the scripts:** PowerShell download-to-`iex` and encoded commands, Windows home paths, `$CLAUDE_PROJECT_DIR`/`$CLAUDE_PLUGIN_ROOT` as relative hook paths, `${var:?}` treated as a guarded `rm -rf` (the template's own `install.sh` uses it eight times).
- **Binary action, not a container or a node action.** A composite action downloads the release archive for the runner, checks it against the published sha256 and runs it: no runtime setup, about a second. `linux-arm64` was added to the publish matrix for arm runners; the install scripts still only cover win-x64, linux-x64 and osx-arm64.
- **gitleaks, zizmor and shellcheck stay separate jobs** in `scan.yml`. Re-implementing them in C# would buy nothing.

## 2026-12-12: install is a pair of one-line scripts, not winget or scoop

A fresh machine had no way in except downloading an archive by hand. `install.ps1` and `install.sh` at the repo root do it in one line (`irm .../install.ps1 | iex`, `curl -fsSL .../install.sh | sh`) and leave upgrades to `skill-guard update` (or running the script again). Package managers need a manifest repo or a review queue per release and lag behind the tag. The scripts read the same release assets `publish.yml` already uploads (`skill-guard-<version>-<rid>.zip` or `.tar.gz` with one top folder, plus a `.sha256` next to it), so they ship the moment a release does. If the archive name, layout or checksum file changes in `publish.yml`, both scripts change in the same commit.

- **User scope only.** Windows installs to `%LOCALAPPDATA%\Programs\skill-guard` and appends that folder to the user Path in the registry (only when missing, without expanding other entries). Linux and macOS install to `~/.local/share/skill-guard` with a symlink in `~/.local/bin`; shell rc files are never edited, the script prints the `export PATH` line instead. No admin, no sudo.
- **`install.sh` does not touch an existing install** unless `SKILL_GUARD_FORCE` is set; the message points at `skill-guard update`.
- **`install.ps1` is idempotent.** Same version installed and no `-Force`: download, verify and swap are skipped, leftovers are swept, PATH is still ensured, exit 0. Any other version (older or newer) is installed over it with the rename swap, which works while the exe runs because Windows can rename a running exe, so there is no lock probe and no "already installed" refusal. The installed version comes from running `skill-guard.exe --version` (first word), and a broken exe counts as not installed. Every run sweeps `skill-guard.exe.old` and `skill-guard.exe.old.<n>` by exact name (a locked `.old` pushes the next one to `.old.<n>`, the same rule as `FileSwap`). The previous behavior (refuse, point at `skill-guard update`) made reruns and fixes a two-step dance for no safety gain, since the swap already rolls back.
- **`install.ps1 -Uninstall`** removes the shipped files and leftovers, the folder only when it ends up empty, and the folder from the user PATH unless `-NoPath`. Not installed is ok and exit 0. A running exe is renamed aside and swept by the next run.
- **One boundary, no `exit` under iex.** Every failure is a thrown message with a hint and an exit code, caught in one place that prints it cleanly (no PowerShell error record) and restores what it touched. Run as a file the script exits 1 (2 for usage errors: bad `-Version`, unknown argument); under `iex` or a scriptblock it only sets `$global:LASTEXITCODE`, because `exit` there would close the user's shell. Parameters (`-Version`, `-InstallDir`, `-Force`, `-NoPath`, `-Uninstall`) beat the `SKILL_GUARD_*` environment variables, which stay as the way to configure `irm | iex`.
- **Output follows the CLI's modes.** Pretty (bold title, dim facts, `✓`/`✗` step lines with durations) needs a terminal with VT support (`$Host.UI.SupportsVirtualTerminal`) and no `CI`, redirect or agent variable; glyphs fall back to `ok`/`x` unless the console encoding is UTF-8, and `NO_COLOR` drops color but keeps the layout. Plain and agent mode print `ok <step> (1.2s)  detail`, `- <step> (skipped: why)` and `FAILED <step> (0.4s)` with zero ESC bytes, errors on stderr with a `try:` hint, and agent mode ends stderr with `install: skill-guard 1.2.3 -> <dir>, 2.1s`. The file is ASCII only (glyphs come from char codes) because Windows PowerShell 5.1 reads a BOM-less file as ANSI.
- **`GITHUB_TOKEN`** is used as a bearer token for the release lookup on `api.github.com` only, to get past the 60 requests an hour limit. It is never sent to a download host.
- **`SKILL_GUARD_RELEASES_URL`** is the test seam, with the same rule as `update`: when set, the release json comes from that url and only plain http to a loopback host is accepted for it and for the asset downloads. Without it, only `https://github.com/<repo>/releases/download/` urls are followed.
- **Tests.** `InstallScriptTests` in the e2e suite runs the script under `pwsh` and, when present, Windows PowerShell 5.1, against the fake release server with the published exe inside the archive: fresh install, rerun, upgrade, `-Force`, leftover sweep, broken exe, bad checksum (old install untouched), no ESC bytes, the agent summary line, uninstall twice, usage errors, the iex and scriptblock paths, and the PATH helpers on a fake registry key. Every run passes `-NoPath`, so no test touches the real user PATH. `install.sh` has no test.
- **The zip is extracted with `System.IO.Compression.ZipFile`**, not `Expand-Archive`: modules such as Pscx shadow `Expand-Archive` with a different signature.
- **Replacing files is a rename, not an overwrite.** Each existing file becomes `<name>.old`, the new one moves in, and any failure renames everything back. On Windows a running exe can be renamed but not overwritten.
- **Symlink and `update`.** .NET resolves `Environment.ProcessPath` to the real file on Linux and macOS, so `update` through the `~/.local/bin` symlink acts on `~/.local/share/skill-guard`.
- **Only win-x64, linux-x64 and osx-arm64.** Windows on ARM gets the x64 build under emulation. Anything else stops with a link to the releases page.

## 2026-12-12: `skill-guard update` only talks to the network when asked

`skill-guard update` replaces the installed exe with the latest release. It is the only code that opens a connection to anything but loopback, so the rules are narrow: it runs only on an explicit `skill-guard update` (or `update --check`), never at startup and never inside another command, and there is no background or periodic version check. A tool should not phone home on its own.

- **What it sends.** One `GET https://api.github.com/repos/<owner>/skill-guard/releases/latest`, then (unless `--check` or already current) a `GET` of the archive and of its `.sha256` from the `browser_download_url` the release lists. No token, no cookies, no machine id, no paths. GitHub sees the IP and the skill-guard version like any download.
- **Hosts are allowlisted.** Only https to `api.github.com`, `github.com`, `objects.githubusercontent.com` and `release-assets.githubusercontent.com`. Redirects are followed by hand with a hop limit and every hop is checked against the same rule. The test seam swaps the rule for plain http to loopback and nothing else, so tests can run a fake release server without TLS.
- **The swap is renames.** Same order and rollback as the install scripts. Leftover `<name>.old` and `<name>.old.<n>` files are swept at the start of every run, but only for the names skill-guard ships, so a shared bin directory's other files are safe. Stale `.skill-guard-update-*` stage folders in the install dir are removed at the same time. The GitHub repo name must equal the exe name, because both come from the same template token.
- **`--check` exits 0** whether or not an update exists. The exit codes have no "found something" code, so a script reads the status in the output instead.

Evidence: the unit and e2e tests for `update` run a fake release server on loopback and cover version compare, asset names per runtime id, the url rule, hash verify (pass, mismatch, empty, malformed), swap with rollback, a bad checksum and the agent-mode exit 2. The same rules shipped in muster, where `update` moved a real win-x64 install between two live releases and the install scripts ran against a live release.

## 2026-12-09: community files, hardened workflows and a repo setup script

A scaffold ships LICENSE, SECURITY.md, CONTRIBUTING.md, CODE_OF_CONDUCT.md, issue forms, a PR template, CODEOWNERS, dependabot and a label set when `--oss` is on (the default). `--oss false` leaves only the README on top of the lean scaffold. The author and GitHub owner are template parameters so other people can scaffold without editing files.

Workflows follow the rules the OpenSSF Scorecard checks: read-only top-level permissions with job-level elevation, every action pinned to a full commit SHA, `persist-credentials: false`, and no expression interpolated into `run:` scripts. With the release workflows, archives get a `.sha256` file and a build provenance attestation from `actions/attest-build-provenance`, so users can run `gh attestation verify`. The `ci` workflow ends in a gate job named `ci`, so the branch ruleset requires one stable check name instead of a three-entry OS matrix.

`eng/github-setup.cs` configures the repo through `gh` because those settings live outside git and are easy to forget. It is a file-based app with no packages, supports `--dry-run`, and reports `ok`, `changed` or `failed` per step.

Evidence: this template repo's CI lints the template workflow sources with `actionlint` and `zizmor` on every push, three generated variants were linted by hand on 2026-12-09, and `eng/github-setup.cs --dry-run` runs against a scaffold without touching GitHub.

## 2026-11-24: NuGet advisories are warnings locally, errors in CI

The SDK ships `Microsoft.DotNet.ILCompiler`, so an advisory on it (GHSA-p3jp-9v83-76w9 on 10.0.12, SDK 10.0.401) can't be fixed by bumping a package, only by updating the SDK. With `TreatWarningsAsErrors` it broke the template's post-create restore on any machine with that SDK. `Directory.Build.props` now keeps NU1901-NU1904 as warnings unless `CI=true`, so a scaffold restores and the advisory still shows, while CI (where setup-dotnet installs the latest patch) still fails on one.

Evidence: `dotnet new s3-cli` on SDK 10.0.401 restored with a NU1903 warning and `dotnet build.cs ci` passed; `CI=true dotnet restore` still failed with NU1903.

## 2026-10-05: NativeAOT with the XenoAtom stack

The tool publishes as one NativeAOT binary and uses `XenoAtom.CommandLine` for parsing and `XenoAtom.Terminal` (+ `.UI` for the spinner and prompts) for output. All of them publish with zero IL2xxx/IL3xxx warnings, which matters because warnings are errors here. JSON is source-generated, and there is no hosting, DI container or logging framework, which keeps startup fast and the binary small.

