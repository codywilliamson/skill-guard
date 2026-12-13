using System.Text;
using SkillGuard.Shared.Processes;

namespace SkillGuard.Features.Check;

// the files a check looks at: what git would commit (tracked plus untracked-but-not-ignored)
// when there is a repo, else everything on disk
public sealed class RepoFiles
{
    const long MAX_TEXT_BYTES = 2_000_000;
    const int BINARY_SNIFF_BYTES = 8000;

    static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    static readonly HashSet<string> SkippedDirs = [".git", "node_modules", "bin", "obj"];

    RepoFiles(string root, IReadOnlyList<string> files, bool fromGit)
    {
        Root = root;
        Files = files;
        FromGit = fromGit;
        Tracked = files.ToHashSet(StringComparer.Ordinal);
    }

    public string Root { get; }

    // relative, forward slashes, sorted ordinally, excludes removed
    public IReadOnlyList<string> Files { get; }

    public bool FromGit { get; }

    public IReadOnlySet<string> Tracked { get; }

    public static async Task<RepoFiles> ListAsync(string root, GuardConfig config, CancellationToken ct)
    {
        var git = await ProcessRunner.RunAsync("git", ["-C", root, "ls-files", "-z", "--cached", "--others", "--exclude-standard"], ct, workingDirectory: root);
        var fromGit = git.Succeeded;
        var all = fromGit
            ? git.Stdout.Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(f => f.Trim('\r', '\n'))
            : Walk(root);

        var files = all
            .Where(f => f.Length > 0 && !config.IsExcluded(f) && File.Exists(Path.Combine(root, f)))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
        return new RepoFiles(root, files, fromGit);
    }

    // null when the file is binary or too big to be instructions
    public string? ReadText(string relativePath)
    {
        var full = Path.Combine(Root, relativePath);
        try
        {
            if (new FileInfo(full).Length > MAX_TEXT_BYTES)
            {
                return null;
            }

            var bytes = File.ReadAllBytes(full);
            if (bytes.AsSpan(0, Math.Min(bytes.Length, BINARY_SNIFF_BYTES)).Contains((byte)0))
            {
                return null;
            }

            // git checks files out with crlf on windows, which breaks anything anchored on "---\n"
            return Utf8.GetString(bytes).Replace("\r\n", "\n");
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static IEnumerable<string> Walk(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(dir);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                var info = new FileInfo(entry);
                if (info.Attributes.HasFlag(FileAttributes.Directory))
                {
                    // junctions and symlinks can loop
                    if (!info.Attributes.HasFlag(FileAttributes.ReparsePoint) && !SkippedDirs.Contains(info.Name))
                    {
                        pending.Push(entry);
                    }
                    continue;
                }

                yield return Path.GetRelativePath(root, entry).Replace('\\', '/');
            }
        }
    }
}
