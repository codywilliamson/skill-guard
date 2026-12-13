using SkillGuard.Features.Check;
using SkillGuard.Shared;
using SkillGuard.Shared.Output;

namespace SkillGuard.Tests;

// pretty output rendered into a fixed-width buffer
public class PrettyOutputTests
{
    static RunContext Run(string dir) =>
        new("check", TestEnv.Create(dir), OutputMode.Pretty, new PrettyReporter(live: false, verbose: false, canPrompt: false));

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Check_at_80_columns()
    {
        using var dir = TempDir.Create();
        dir.Write("skills/tidy/SKILL.md", "---\nname: tidy\ndescription: Use when.\n---\nbody\n");
        dir.Write("skills/typo/SKILL.md", "---\nname: typo\ndescription: x\ncolour: red\n---\nb\n");
        using var terminal = FakeTerminal.Open(80);

        var exit = await new CheckCommand(Run(dir.Path)).RunAsync(new CheckOptions(".", null, false), CancellationToken.None);

        await Assert.That(exit).IsEqualTo(ExitCode.Failed);
        await Assert.That(Normalize.Text(terminal.Out)).IsEqualTo("""
            kind    name                         listing    body
            ─────────────────────────────────────────────────────
            skill   tidy                               9       6
            skill   typo                               1       3
            ─────────────────────────────────────────────────────
            always loaded ~3 tokens (10 chars of names and descriptions)
            on invoke     ~2 tokens (9 chars of bodies)

            ✗ skills/typo/SKILL.md:4  unknown skill frontmatter field "colour"  lint/unknown-field

            ✗ 1 error, 0 warnings in 2 files, 2 entries <t>

            """.Lf());
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Clean_run_is_one_green_line()
    {
        using var dir = TempDir.Create();
        dir.Write("README.md", "hi\n");
        using var terminal = FakeTerminal.Open(80);

        await new CheckCommand(Run(dir.Path)).RunAsync(new CheckOptions(".", null, false), CancellationToken.None);

        await Assert.That(Normalize.Text(terminal.Out)).IsEqualTo("✓ 1 file, 0 entries clean in <t>\n");
        await Assert.That(terminal.RawOut).Contains("32m");
    }

    [Test, NotInParallel(InProcess.CONSOLE)]
    public async Task Brackets_in_paths_and_messages_print_once()
    {
        using var dir = TempDir.Create();
        dir.Write("docs/[draft].md", "see /home/someone/x [ok]\n");
        using var terminal = FakeTerminal.Open(100);

        await new CheckCommand(Run(dir.Path)).RunAsync(new CheckOptions(".", null, false), CancellationToken.None);

        await Assert.That(terminal.Out).Contains("! docs/[draft].md:1  absolute home path");
    }
}
