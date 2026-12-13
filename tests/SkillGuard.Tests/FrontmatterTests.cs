using SkillGuard.Features.Check;

namespace SkillGuard.Tests;

public class FrontmatterTests
{
    [Test]
    public async Task Continuation_lines_fold_into_the_previous_key()
    {
        var (outcome, value) = FrontmatterParser.Parse("---\nname: x\ndescription: one\n  two\n  - three\n# comment\n---\nbody");

        await Assert.That(outcome).IsEqualTo(FrontmatterParser.Outcome.Parsed);
        await Assert.That(value!["description"]).IsEqualTo("one two - three");
        await Assert.That(value.Body).IsEqualTo("\nbody");
    }

    [Test]
    [Arguments("no fence\n", FrontmatterParser.Outcome.Missing)]
    [Arguments("---\nname: x\n", FrontmatterParser.Outcome.Unclosed)]
    [Arguments("---\nname: x\n---\n", FrontmatterParser.Outcome.Parsed)]
    public async Task Outcomes(string text, FrontmatterParser.Outcome expected)
    {
        await Assert.That(FrontmatterParser.Parse(text).Outcome).IsEqualTo(expected);
    }

    [Test]
    [Arguments("plugins/**", "plugins/a/b/c.md", true)]
    [Arguments("plugins/**", "src/plugins/a.md", false)]
    [Arguments("**/fixtures/*.md", "tests/x/fixtures/a.md", true)]
    [Arguments("**/fixtures/*.md", "fixtures/a.md", true)]
    [Arguments("**/fixtures/*.md", "fixtures/deep/a.md", false)]
    [Arguments("docs/?.md", "docs/a.md", true)]
    public async Task Globs(string glob, string path, bool matches)
    {
        await Assert.That(GuardConfig.Glob(glob).IsMatch(path)).IsEqualTo(matches);
    }
}
