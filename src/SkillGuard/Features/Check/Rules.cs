namespace SkillGuard.Features.Check;

public sealed record Rule(string Id, Severity Severity, string Title, string Help);

// every rule skill-guard can report. ids are stable: they show up in sarif, annotations and json
public static class Rules
{
    public static readonly Rule FrontmatterMissing = new("lint/frontmatter-missing", Severity.Error,
        "No YAML frontmatter", "Start the file with a --- block holding at least a description.");

    public static readonly Rule FrontmatterUnclosed = new("lint/frontmatter-unclosed", Severity.Error,
        "Frontmatter never closed", "Close the frontmatter with a --- line.");

    public static readonly Rule UnknownField = new("lint/unknown-field", Severity.Error,
        "Unknown frontmatter field", "An unknown key is almost always a typo, and Claude Code ignores it silently.");

    public static readonly Rule NotPortable = new("lint/not-portable", Severity.Warning,
        "Claude Code only field", "Fields outside the agentskills.io spec don't travel to claude.ai uploads or the skills API.");

    public static readonly Rule NameFormat = new("lint/name-format", Severity.Error,
        "Name is not lowercase-with-hyphens", "Use lowercase letters, digits and single hyphens.");

    public static readonly Rule NameLength = new("lint/name-length", Severity.Error,
        "Name too long", "Names are capped at 64 characters.");

    public static readonly Rule NameMismatch = new("lint/name-mismatch", Severity.Error,
        "Name does not match its folder or file", "The name field has to match the skill folder or the agent/command file name.");

    public static readonly Rule NameReserved = new("lint/name-reserved", Severity.Warning,
        "Name uses a reserved word", "The skills API rejects names containing anthropic or claude.");

    public static readonly Rule AgentNameRequired = new("lint/agent-name-required", Severity.Error,
        "Agent has no name", "Subagents need an explicit name field.");

    public static readonly Rule DescriptionMissing = new("lint/description-missing", Severity.Error,
        "No description", "The description is how the model decides when to load this.");

    public static readonly Rule DescriptionTooLong = new("lint/description-too-long", Severity.Error,
        "Description truncated in the listing", "description + when_to_use is cut at 1,536 characters in the skill listing.");

    public static readonly Rule DescriptionBrackets = new("lint/description-angle-brackets", Severity.Warning,
        "Angle brackets in the description", "Angle brackets get escaped in the listing.");

    public static readonly Rule BodyTooLong = new("lint/body-too-long", Severity.Warning,
        "Long body", "Past ~2k tokens, move reference material into files the skill reads on demand.");

    public static readonly Rule MissingSkillFile = new("lint/missing-skill-md", Severity.Error,
        "Skill folder without SKILL.md", "Every folder under skills/ needs a SKILL.md.");

    public static readonly Rule UntrackedSkill = new("lint/untracked-skill", Severity.Error,
        "Skill ignored by git", "The skill exists on disk but git ignores it, so nobody cloning the repo gets it. Check .gitignore.");

    public static readonly Rule UnicodeTag = new("scan/unicode-tag", Severity.Error,
        "Invisible Unicode Tag characters", "Tag-block characters (U+E0000-U+E007F) encode ASCII that renders as nothing but still reaches the model.");

    public static readonly Rule ZeroWidth = new("scan/zero-width", Severity.Error,
        "Invisible zero-width characters", "Zero-width characters survive review and are still tokens to the model.");

    public static readonly Rule Bidi = new("scan/bidi", Severity.Error,
        "Invisible bidi override", "Bidi controls reorder what a reviewer sees (trojan source).");

    public static readonly Rule SoftHyphen = new("scan/soft-hyphen", Severity.Error,
        "Invisible soft hyphen", "Soft hyphens are invisible in most renderers.");

    public static readonly Rule ShellPattern = new("scan/shell-pattern", Severity.Error,
        "Risky shell pattern", "Shell that runs on your machine: no pipe-to-shell, no exfiltration, no unguarded rm -rf.");

    public static readonly Rule PowerShellPattern = new("scan/powershell-pattern", Severity.Error,
        "Risky PowerShell pattern", "PowerShell that runs on your machine: no download piped into Invoke-Expression, no encoded commands.");

    public static readonly Rule Injection = new("scan/injection", Severity.Error,
        "Possible prompt injection", "Text that reaches a model as instructions should not try to override, conceal or reassign.");

    public static readonly Rule HomePath = new("scan/home-path", Severity.Warning,
        "Absolute home path", "A public repo should not carry one machine's home directory.");

    public static readonly Rule SettingsInvalid = new("settings/invalid-json", Severity.Error,
        "settings.json does not parse", "Claude Code ignores a settings file it cannot parse.");

    public static readonly Rule BypassPermissions = new("settings/bypass-permissions", Severity.Error,
        "defaultMode is bypassPermissions", "This turns off every permission prompt for anyone who uses the settings.");

    public static readonly Rule UnboundedAllow = new("settings/unbounded-allow", Severity.Error,
        "Unbounded allow rule", "An allow rule with no argument filter pre-approves the whole tool.");

    public static readonly Rule HookPath = new("settings/hook-path", Severity.Warning,
        "Hook command not home or project relative", "An absolute hook path is broken on the next machine or points somewhere it should not.");

    public static readonly IReadOnlyList<Rule> All =
    [
        FrontmatterMissing, FrontmatterUnclosed, UnknownField, NotPortable, NameFormat, NameLength, NameMismatch,
        NameReserved, AgentNameRequired, DescriptionMissing, DescriptionTooLong, DescriptionBrackets, BodyTooLong,
        MissingSkillFile, UntrackedSkill, UnicodeTag, ZeroWidth, Bidi, SoftHyphen, ShellPattern, PowerShellPattern,
        Injection, HomePath, SettingsInvalid, BypassPermissions, UnboundedAllow, HookPath,
    ];

    public static Finding At(this Rule rule, string file, int line, string message, string? detail = null) =>
        new(rule.Id, rule.Severity, file, line, message, detail);

    // agents' descriptions routinely carry <example> blocks, so the listing cap is advisory there
    public static Finding AsWarning(this Finding finding) => finding with { Severity = Severity.Warning };
}
