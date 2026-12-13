using System.Text.Json;
using SkillGuard.E2E.Harness;

namespace SkillGuard.E2E.Cli;

// drives the published native exe, docs/specs/cli.md is the contract
public class CliTests
{
    const byte ESCAPE = 0x1b;

    [Test]
    public async Task Help_exits_zero_and_lists_check()
    {
        var run = await SkillGuardProcess.RunAsync("--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains("check");
        await Assert.That(run.Stdout).Contains("Exit codes: 0 ok, 1 failed, 2 usage");
        await Assert.That(run.Lines.Length).IsLessThan(40);
    }

    [Test]
    public async Task Version_prints_a_version()
    {
        var run = await SkillGuardProcess.RunAsync("--version");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout.Trim()).Matches(@"^\d+\.\d+\.\d+ \([a-z0-9.-]+\)$");
    }

    [Test]
    public async Task Clean_tree_exits_zero_without_escape_bytes()
    {
        using var tree = SkillTree.Create(broken: false);
        var run = await SkillGuardProcess.RunAsync("check", tree.Root, "--plain");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Lines[^1]).StartsWith("ok 1 files, 1 entries, 0 errors, 0 warnings");
        await Assert.That(run.StdoutBytes.Contains(ESCAPE)).IsFalse();
    }

    [Test]
    public async Task Broken_tree_exits_one_and_names_the_rule()
    {
        using var tree = SkillTree.Create();
        var run = await SkillGuardProcess.RunAsync("check", tree.Root);

        await Assert.That(run.ExitCode).IsEqualTo(1);
        await Assert.That(run.Lines).Contains("error skills/typo/SKILL.md:4 lint/unknown-field unknown skill frontmatter field \"colour\"");
    }

    [Test]
    public async Task Json_is_one_object_per_line_ending_in_a_summary()
    {
        using var tree = SkillTree.Create();
        var run = await SkillGuardProcess.RunAsync("check", tree.Root, "--json");

        var lines = run.Lines.Select(l => JsonDocument.Parse(l).RootElement).ToArray();
        await Assert.That(lines.Select(l => l.GetProperty("type").GetString()!)).IsEquivalentTo(["entry", "entry", "finding", "summary"]);
        await Assert.That(lines[^1].GetProperty("ok").GetBoolean()).IsFalse();
    }

    [Test]
    public async Task Sarif_file_is_written_and_parses()
    {
        using var tree = SkillTree.Create();
        var sarif = Path.Combine(tree.Root, "out.sarif");
        await SkillGuardProcess.RunAsync("check", tree.Root, "--sarif", sarif);

        using var json = JsonDocument.Parse(File.ReadAllText(sarif));
        await Assert.That(json.RootElement.GetProperty("runs")[0].GetProperty("results").GetArrayLength()).IsEqualTo(1);
    }

    [Test]
    public async Task Missing_directory_is_a_usage_error_with_a_hint()
    {
        var run = await SkillGuardProcess.RunAsync("check", "definitely-not-a-directory");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        await Assert.That(run.Stdout).IsEmpty();
        await Assert.That(run.Stderr).Contains("  try: skill-guard check .");
    }

    [Test]
    public async Task Json_errors_are_json_on_stderr()
    {
        var run = await SkillGuardProcess.RunAsync("check", "definitely-not-a-directory", "--json");

        await Assert.That(run.ExitCode).IsEqualTo(2);
        using var json = JsonDocument.Parse(run.Stderr.Trim());
        await Assert.That(json.RootElement.GetProperty("exit_code").GetInt32()).IsEqualTo(2);
    }

    [Test]
    public async Task Unknown_command_is_a_usage_error()
    {
        var run = await SkillGuardProcess.RunAsync("frobnicate");

        await Assert.That(run.ExitCode).IsEqualTo(2);
    }

    [Test]
    public async Task Agent_env_drops_the_budget_table_and_adds_a_footer()
    {
        using var tree = SkillTree.Create();
        var run = await SkillGuardProcess.RunAsync(["check", tree.Root], agent: true);

        await Assert.That(run.Lines.Any(l => l.StartsWith("entry "))).IsFalse();
        await Assert.That(run.Stderr.Trim()).Matches(@"^check: 2 files, 2 entries, 1 errors, 0 warnings, \d+ms$");
    }

    [Test]
    public async Task Help_for_check_has_flags_and_examples()
    {
        var run = await SkillGuardProcess.RunAsync("help", "check");
        var direct = await SkillGuardProcess.RunAsync("check", "--help");

        await Assert.That(run.ExitCode).IsEqualTo(0);
        await Assert.That(run.Stdout).Contains("--sarif");
        await Assert.That(run.Stdout).Contains("Examples:");
        await Assert.That(run.Stdout).IsEqualTo(direct.Stdout);
    }

    [Test]
    public async Task Skill_prints_frontmatter_and_covers_every_command_in_help()
    {
        var skill = await SkillGuardProcess.RunAsync("skill");
        var help = await SkillGuardProcess.RunAsync("--help");

        await Assert.That(skill.ExitCode).IsEqualTo(0);
        await Assert.That(skill.Stdout).StartsWith("---");
        await Assert.That(skill.Stdout).Contains("name: skill-guard");

        // two-space indent plus a name is a command line, option lines start with a dash
        var commands = help.Stdout.Split('\n')
            .Select(line => System.Text.RegularExpressions.Regex.Match(line, @"^  ([a-z][a-z-]*)\s{2,}\S"))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .ToArray();
        await Assert.That(commands).Contains("check");
        foreach (var command in commands)
        {
            await Assert.That(skill.Stdout).Contains($"skill-guard {command}");
        }
    }

    [Test]
    public async Task Skill_guard_passes_its_own_check()
    {
        var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../.."));
        var run = await SkillGuardProcess.RunAsync("check", repo, "--plain");

        await Assert.That(run.ExitCode).IsEqualTo(0);
    }
}
