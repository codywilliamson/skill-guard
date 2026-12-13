using SkillGuard.Shared;

namespace SkillGuard.Cli;

public sealed record SkillOptions;

// prints the agent skill embedded from skills/skill-guard/SKILL.md
public sealed class SkillCommand
{
    const string RESOURCE_NAME = "SKILL.md";

    public Task<ExitCode> RunAsync(SkillOptions options, CancellationToken ct)
    {
        using var stream = typeof(SkillCommand).Assembly.GetManifestResourceStream(RESOURCE_NAME)
            ?? throw new SkillGuardException("the skill is not embedded in this build");
        using var reader = new StreamReader(stream);
        Console.Out.Write(reader.ReadToEnd());
        return Task.FromResult(ExitCode.Success);
    }
}
