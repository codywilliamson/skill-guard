namespace SkillGuard.Features.Check;

// pure logic: one folder in, every entry and finding out, in a stable order
public static class Checker
{
    public static async Task<CheckResult> RunAsync(string displayDir, string root, CancellationToken ct)
    {
        var config = GuardConfig.Load(root);
        var repo = await RepoFiles.ListAsync(root, config, ct);
        var layout = Layout.From(repo.Files);
        var findings = new List<Finding>();
        var entries = new List<Entry>();
        var scanned = 0;
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var file in repo.Files)
        {
            ct.ThrowIfCancellationRequested();
            var text = repo.ReadText(file);
            if (text is null)
            {
                continue;
            }

            scanned++;
            texts[file] = text;
            ContentScanner.Scan(file, text, layout, findings);
        }

        foreach (var target in layout.Targets)
        {
            if (texts.TryGetValue(target.File, out var text) && SkillLinter.Lint(target, text, findings) is { } entry)
            {
                entries.Add(entry);
            }
        }

        foreach (var file in SettingsPolicy.Files)
        {
            if (texts.TryGetValue(file, out var text))
            {
                SettingsPolicy.Check(file, text, findings);
            }
        }

        SkillFolders(repo, layout, config, findings);

        var ordered = findings
            .OrderBy(f => f.File, StringComparer.Ordinal)
            .ThenBy(f => f.Line)
            .ThenBy(f => f.Rule, StringComparer.Ordinal)
            .ToArray();
        var rows = entries
            .OrderByDescending(e => e.Listing)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .ToArray();
        return new CheckResult(displayDir, scanned, rows, ordered);
    }

    // a folder under skills/ with no SKILL.md, or a SKILL.md git ignores, is invisible to anyone cloning.
    // claude-config shipped for months with skills/debug/ silently gitignored
    static void SkillFolders(RepoFiles repo, Layout layout, GuardConfig config, List<Finding> findings)
    {
        foreach (var root in layout.Roots)
        {
            var skillsDir = Path.Combine(repo.Root, root, "skills");
            if (!Directory.Exists(skillsDir))
            {
                continue;
            }

            foreach (var dir in Directory.EnumerateDirectories(skillsDir).Order(StringComparer.Ordinal))
            {
                var relative = $"{root}skills/{Path.GetFileName(dir)}";
                var skillFile = $"{relative}/SKILL.md";
                if (config.IsExcluded(skillFile) || config.IsExcluded(relative + "/"))
                {
                    continue;
                }

                if (!File.Exists(Path.Combine(dir, "SKILL.md")))
                {
                    // a folder git doesn't know about at all is someone's local scratch, not a broken skill
                    if (!repo.FromGit || repo.Files.Any(f => f.StartsWith(relative + "/", StringComparison.Ordinal)))
                    {
                        findings.Add(Rules.MissingSkillFile.At(relative, 1, "directory has no SKILL.md"));
                    }
                }
                else if (repo.FromGit && !repo.Tracked.Contains(skillFile))
                {
                    findings.Add(Rules.UntrackedSkill.At(skillFile, 1, "exists on disk but git ignores it", "check .gitignore for a pattern that matches this folder"));
                }
            }
        }
    }
}
