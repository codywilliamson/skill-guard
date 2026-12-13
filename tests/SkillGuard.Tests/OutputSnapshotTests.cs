using System.Text.Json;

namespace SkillGuard.Tests;

// plain and json output of every command, as the exact text an agent or a log would see
public class OutputSnapshotTests
{
    static TempDir Small()
    {
        var dir = TempDir.Create();
        dir.Write("skills/tidy/SKILL.md", "---\nname: tidy\ndescription: Use when.\n---\nbody\n");
        dir.Write("skills/typo/SKILL.md", "---\nname: typo\ndescription: x\ncolour: red\n---\nb\n");
        dir.Write("notes.md", "see /home/someone/x\n");
        return dir;
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Check_plain()
    {
        using var dir = Small();
        var run = await InProcess.RunAsync(TestEnv.Create(dir.Path, stdoutRedirected: true), "check");

        await Assert.That(run.ExitCode).IsEqualTo(1);
        await Assert.That(run.Stderr).IsEmpty();
        await Assert.That(Normalize.Text(run.Stdout)).IsEqualTo("""
            entry skill tidy listing 9 body 6
            entry skill typo listing 1 body 3
            budget listing 10 chars (~3 tokens) always loaded, bodies 9 chars (~2 tokens) on invoke
            warning notes.md:1 scan/home-path absolute home path
              /home/someone
            error skills/typo/SKILL.md:4 lint/unknown-field unknown skill frontmatter field "colour"
            FAILED 3 files, 2 entries, 1 errors, 1 warnings (<t>)

            """.Lf());
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Check_json_is_one_object_per_line_ending_in_a_summary()
    {
        using var dir = Small();
        var run = await InProcess.RunAsync(TestEnv.Create(dir.Path, stdoutRedirected: true), "check", "--json");

        var lines = run.Stdout.Replace("\r\n", "\n").TrimEnd().Split('\n');
        await Assert.That(lines[3]).IsEqualTo(
            """{"type":"finding","rule":"lint/unknown-field","severity":"error","file":"skills/typo/SKILL.md","line":4,"message":"unknown skill frontmatter field \"colour\""}""");
        await Assert.That(lines[^1]).IsEqualTo(
            """{"type":"summary","ok":false,"files":3,"entries":2,"errors":1,"warnings":1,"listing_chars":10,"body_chars":9}""");
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Strict_fails_on_warnings()
    {
        using var dir = TempDir.Create();
        dir.Write("notes.md", "see /home/someone/x\n");

        var loose = await InProcess.RunAsync(TestEnv.Create(dir.Path, stdoutRedirected: true), "check");
        var strict = await InProcess.RunAsync(TestEnv.Create(dir.Path, stdoutRedirected: true), "check", "--strict");

        await Assert.That(loose.ExitCode).IsEqualTo(0);
        await Assert.That(strict.ExitCode).IsEqualTo(1);
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Sarif_lists_every_rule_and_each_finding_with_its_location()
    {
        using var dir = Small();
        var sarif = Path.Combine(dir.Path, "out", "x.sarif");
        await InProcess.RunAsync(TestEnv.Create(dir.Path, stdoutRedirected: true), "check", "--sarif", sarif);

        using var json = JsonDocument.Parse(File.ReadAllText(sarif));
        var run = json.RootElement.GetProperty("runs")[0];
        await Assert.That(json.RootElement.GetProperty("version").GetString()).IsEqualTo("2.1.0");
        await Assert.That(run.GetProperty("tool").GetProperty("driver").GetProperty("rules").GetArrayLength()).IsEqualTo(Features.Check.Rules.All.Count);
        var result = run.GetProperty("results")[1];
        await Assert.That(result.GetProperty("ruleId").GetString()).IsEqualTo("lint/unknown-field");
        var location = result.GetProperty("locations")[0].GetProperty("physicalLocation");
        await Assert.That(location.GetProperty("artifactLocation").GetProperty("uri").GetString()).IsEqualTo("skills/typo/SKILL.md");
        await Assert.That(location.GetProperty("region").GetProperty("startLine").GetInt32()).IsEqualTo(4);
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Github_actions_gets_annotations_and_a_job_summary()
    {
        using var dir = Small();
        var summary = Path.Combine(dir.Path, "summary.md");
        var env = TestEnv.Create(dir.Path, stdoutRedirected: true, ("GITHUB_ACTIONS", "true"), ("GITHUB_STEP_SUMMARY", summary));

        var run = await InProcess.RunAsync(env, "check");

        await Assert.That(run.Stdout).Contains("::error file=skills/typo/SKILL.md,line=4,title=lint/unknown-field::unknown skill frontmatter field \"colour\"");
        await Assert.That(run.Stdout).Contains("::warning file=notes.md,line=1,title=scan/home-path::absolute home path: /home/someone");
        await Assert.That(File.ReadAllText(summary)).Contains("| ✗ | `skills/typo/SKILL.md:4` | `lint/unknown-field` |");
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Error_is_one_line_and_a_next_command()
    {
        var run = await InProcess.RunAsync(TestEnv.Create(Path.GetTempPath(), stdoutRedirected: true), "check", "nope");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr.Replace("\r\n", "\n")).IsEqualTo("""
            skill-guard: directory 'nope' does not exist
              try: skill-guard check .

            """.Lf());
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Error_in_json_mode_is_json_on_stderr()
    {
        var run = await InProcess.RunAsync(TestEnv.Create(Path.GetTempPath(), stdoutRedirected: true), "check", "nope", "--json");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stderr.Replace("\r\n", "\n")).IsEqualTo(
            """{"error":"directory 'nope' does not exist","hint":"try: skill-guard check .","exit_code":2}""" + "\n");
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Version_has_the_rid()
    {
        var run = await InProcess.RunAsync(TestEnv.Create(stdoutRedirected: true), "--version");

        await Assert.That(run.Stdout.Trim()).Matches(@"^0\.0\.0 \([a-z0-9.-]+\)$");
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    [Arguments("check")]
    [Arguments("update")]
    public async Task Every_command_help_ends_with_examples_and_exit_codes(string command)
    {
        var run = await InProcess.RunAsync(TestEnv.Create(stdoutRedirected: true), command, "--help");
        var text = run.Stdout.Replace("\r\n", "\n");

        await Assert.That(text).Contains($"Examples:\n  skill-guard {command}");
        await Assert.That(text.TrimEnd()).EndsWith("Exit codes: 0 ok, 1 failed, 2 usage, 3 cancelled, 4 declined");
    }
}
