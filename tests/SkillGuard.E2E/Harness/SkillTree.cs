namespace SkillGuard.E2E.Harness;

// one clean skill and one broken one, in a temp folder that isn't a git repo
public sealed class SkillTree : IDisposable
{
    SkillTree(string root) => Root = root;

    public string Root { get; }

    public static SkillTree Create(bool broken = true)
    {
        var root = Path.Combine(Path.GetTempPath(), "skill-guard-e2e-" + Guid.NewGuid().ToString("N"));
        Write(root, "skills/tidy/SKILL.md", "---\nname: tidy\ndescription: Use when the room is messy.\n---\nFold things.\n");
        if (broken)
        {
            Write(root, "skills/typo/SKILL.md", "---\nname: typo\ndescription: x\ncolour: red\n---\nbody\n");
        }
        return new SkillTree(root);
    }

    static void Write(string root, string relative, string content)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
