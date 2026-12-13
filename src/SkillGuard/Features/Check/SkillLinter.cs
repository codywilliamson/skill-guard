using System.Text.RegularExpressions;

namespace SkillGuard.Features.Check;

// frontmatter against claude code's real field lists, plus what each entry costs in context
public static partial class SkillLinter
{
    // description + when_to_use is truncated at this length in the skill listing
    public const int DESCRIPTION_CAP = 1536;

    // soft ceiling on a body, ~2k tokens
    public const int BODY_WARN = 8000;

    const int NAME_MAX = 64;

    // https://code.claude.com/docs/en/skills. commands merged into skills, so they share this set
    static readonly HashSet<string> SkillFields =
    [
        "name", "description", "when_to_use", "argument-hint", "arguments",
        "disable-model-invocation", "user-invocable", "allowed-tools",
        "disallowed-tools", "model", "effort", "context", "agent", "background",
        "hooks", "paths", "shell", "metadata", "license", "compatibility",
    ];

    // https://code.claude.com/docs/en/sub-agents. tools, not allowed-tools, and color is valid here only
    static readonly HashSet<string> AgentFields =
    [
        "name", "description", "tools", "disallowedTools", "model", "permissionMode",
        "maxTurns", "skills", "mcpServers", "hooks", "memory", "background", "effort",
        "isolation", "color", "initialPrompt",
    ];

    // the agentskills.io spec. anything else stays behind in claude code
    static readonly HashSet<string> PortableFields = ["name", "description", "license", "compatibility", "metadata", "allowed-tools"];

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex NameShape();

    [GeneratedRegex(@"\b(anthropic|claude)\b")]
    private static partial Regex ReservedWord();

    public static Entry? Lint(LintTarget target, string text, List<Finding> findings)
    {
        var file = target.File;
        var kind = target.Kind.ToString().ToLowerInvariant();
        var (outcome, parsed) = FrontmatterParser.Parse(text);
        if (outcome == FrontmatterParser.Outcome.Unclosed)
        {
            findings.Add(Rules.FrontmatterUnclosed.At(file, 1, "frontmatter opened with --- but never closed"));
            return null;
        }

        if (parsed is null)
        {
            findings.Add(Rules.FrontmatterMissing.At(file, 1, "missing YAML frontmatter (--- block at the top)"));
            return null;
        }

        var isAgent = target.Kind == EntryKind.Agent;
        var known = isAgent ? AgentFields : SkillFields;
        foreach (var key in parsed.Fields.Select(f => f.Key).Distinct())
        {
            var line = LineOf(text, key);
            if (!known.Contains(key))
            {
                findings.Add(Rules.UnknownField.At(file, line, $"unknown {kind} frontmatter field \"{key}\""));
            }
            else if (!isAgent && !PortableFields.Contains(key))
            {
                findings.Add(Rules.NotPortable.At(file, line, $"\"{key}\" is claude-code-only, won't travel to claude.ai uploads"));
            }
        }

        // name is optional for skills and commands: it defaults to the folder or file name
        var name = parsed["name"];
        if (isAgent && string.IsNullOrEmpty(name))
        {
            findings.Add(Rules.AgentNameRequired.At(file, 1, "agents require an explicit name field"));
        }

        if (!string.IsNullOrEmpty(name))
        {
            var line = LineOf(text, "name");
            if (!NameShape().IsMatch(name))
            {
                findings.Add(Rules.NameFormat.At(file, line, $"name \"{name}\" must be lowercase-with-hyphens"));
            }

            if (name.Length > NAME_MAX)
            {
                findings.Add(Rules.NameLength.At(file, line, $"name is {name.Length} chars, max {NAME_MAX}"));
            }

            if (target.ExpectedName.Length > 0 && name != target.ExpectedName)
            {
                findings.Add(Rules.NameMismatch.At(file, line, $"name \"{name}\" does not match \"{target.ExpectedName}\""));
            }

            if (ReservedWord().IsMatch(name))
            {
                findings.Add(Rules.NameReserved.At(file, line, "name contains a reserved word, rejected by the skills api"));
            }
        }

        var description = parsed["description"] ?? "";
        var listing = description.Length + (parsed["when_to_use"]?.Length ?? 0);
        var descriptionLine = LineOf(text, "description");
        if (description.Length == 0)
        {
            findings.Add(Rules.DescriptionMissing.At(file, 1, "no description, claude uses it to decide when to load this"));
        }
        else if (listing > DESCRIPTION_CAP)
        {
            var finding = Rules.DescriptionTooLong.At(file, descriptionLine, $"description + when_to_use is {listing} chars, listing truncates at {DESCRIPTION_CAP}");
            findings.Add(isAgent ? finding.AsWarning() : finding);
        }

        if (!isAgent && description.AsSpan().IndexOfAny('<', '>') >= 0)
        {
            findings.Add(Rules.DescriptionBrackets.At(file, descriptionLine, "description contains angle brackets, which get escaped in the listing"));
        }

        if (parsed.Body.Length > BODY_WARN)
        {
            findings.Add(Rules.BodyTooLong.At(file, 1, $"body is {parsed.Body.Length} chars, consider splitting into references/"));
        }

        var entryName = string.IsNullOrEmpty(name) ? target.ExpectedName : name;
        return new Entry(kind, entryName, file, listing, parsed.Body.Length);
    }

    // 1-based line of a top-level key, so annotations land on the field and not the file
    static int LineOf(string text, string key)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(key + ":", StringComparison.Ordinal))
            {
                return i + 1;
            }
        }
        return 1;
    }
}
