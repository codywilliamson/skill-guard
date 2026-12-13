namespace SkillGuard.Cli;

// copy-pasteable examples for agents, kept apart from the wiring
static class HelpText
{
    const string EXIT_CODES = "Exit codes: 0 ok, 1 failed, 2 usage, 3 cancelled, 4 declined";

    public static readonly string[] RootExamples =
    [
        "Examples:",
        "  skill-guard check",
        "  skill-guard check . --sarif skill-guard.sarif",
        "  skill-guard check --json",
        "  skill-guard update                 replace this skill-guard with the latest release",
        "  skill-guard skill > ~/.claude/skills/skill-guard/SKILL.md",
        "",
        EXIT_CODES,
        "More: skill-guard help <command>",
    ];

    static readonly Dictionary<string, string[]> CommandExamples = new()
    {
        ["check"] =
        [
            "skill-guard check                   lint and scan the current folder",
            "skill-guard check plugins/x --strict  warnings fail too",
            "skill-guard check . --sarif out.sarif  also write sarif for code scanning",
            "skill-guard check --json            one json line per entry and finding, then a summary",
        ],
        ["update"] =
        [
            "skill-guard update --check          current and latest version, no download",
            "skill-guard update                  ask, then replace this install with the latest release",
            "skill-guard update --yes --json     no question, one json object with the result",
        ],
        ["skill"] = ["skill-guard skill > ~/.claude/skills/skill-guard/SKILL.md"],
        ["help"] = ["skill-guard help check"],
    };

    // appended under a command's flags, so `skill-guard stats --help` ends with things to paste
    public static IEnumerable<string> CommandHelp(string command)
    {
        if (!CommandExamples.TryGetValue(command, out var lines))
        {
            yield break;
        }

        yield return "";
        yield return "Examples:";
        foreach (var line in lines)
        {
            yield return $"  {line}";
        }

        yield return "";
        yield return EXIT_CODES;
    }
}
