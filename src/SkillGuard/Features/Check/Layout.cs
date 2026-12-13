namespace SkillGuard.Features.Check;

public enum EntryKind { Skill, Agent, Command }

public sealed record LintTarget(string File, EntryKind Kind, string ExpectedName);

// where skills, agents and commands live: the repo root, .claude/, and any plugin root
// (a folder holding .claude-plugin/plugin.json). SKILL.md is a skill wherever it sits.
public sealed class Layout
{
    const string SKILL_FILE = "SKILL.md";
    const string PLUGIN_MANIFEST = ".claude-plugin/plugin.json";

    static readonly HashSet<string> InstructionFiles = ["CLAUDE.md", "AGENTS.md", "GEMINI.md"];

    readonly string[] _contextPrefixes;

    Layout(IReadOnlyList<string> roots, IReadOnlyList<LintTarget> targets, string[] contextPrefixes)
    {
        Roots = roots;
        Targets = targets;
        _contextPrefixes = contextPrefixes;
    }

    // "" for the repo root, otherwise a relative folder ending in /
    public IReadOnlyList<string> Roots { get; }

    public IReadOnlyList<LintTarget> Targets { get; }

    public static Layout From(IReadOnlyList<string> files)
    {
        var roots = new List<string> { "", ".claude/" };
        roots.AddRange(files
            .Where(f => f.EndsWith(PLUGIN_MANIFEST, StringComparison.Ordinal))
            .Select(f => f[..^PLUGIN_MANIFEST.Length])
            .Where(r => r.Length > 0));

        var targets = new List<LintTarget>();
        var skillDirs = new List<string>();
        foreach (var file in files)
        {
            if (Path.GetFileName(file) == SKILL_FILE)
            {
                var dir = Path.GetDirectoryName(file)?.Replace('\\', '/') ?? "";
                skillDirs.Add(dir.Length == 0 ? "" : dir + "/");
                targets.Add(new LintTarget(file, EntryKind.Skill, Path.GetFileName(dir)));
                continue;
            }

            foreach (var root in roots)
            {
                if (IsDirectChild(file, root + "agents/"))
                {
                    targets.Add(new LintTarget(file, EntryKind.Agent, Path.GetFileNameWithoutExtension(file)));
                }
                else if (IsDirectChild(file, root + "commands/"))
                {
                    targets.Add(new LintTarget(file, EntryKind.Command, Path.GetFileNameWithoutExtension(file)));
                }
            }
        }

        var prefixes = roots
            .SelectMany(r => new[] { r + "skills/", r + "agents/", r + "commands/" })
            .Append(".claude/")
            .Concat(skillDirs.Where(d => d.Length > 0))
            .Distinct()
            .ToArray();
        return new Layout(roots, targets, prefixes);
    }

    // anything that reaches a model as instructions, wherever it lives
    public bool InContext(string file) =>
        InstructionFiles.Contains(Path.GetFileName(file))
        || _contextPrefixes.Any(p => file.StartsWith(p, StringComparison.Ordinal));

    public static bool IsShell(string file) => file.EndsWith(".sh", StringComparison.Ordinal) || file.EndsWith(".bash", StringComparison.Ordinal);

    public static bool IsPowerShell(string file) => file.EndsWith(".ps1", StringComparison.Ordinal) || file.EndsWith(".psm1", StringComparison.Ordinal);

    static bool IsDirectChild(string file, string dir) =>
        file.StartsWith(dir, StringComparison.Ordinal)
        && file.EndsWith(".md", StringComparison.Ordinal)
        && file.IndexOf('/', dir.Length) == -1;
}
