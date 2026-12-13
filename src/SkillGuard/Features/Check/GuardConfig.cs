using System.Text.Json;
using System.Text.RegularExpressions;
using SkillGuard.Shared;

namespace SkillGuard.Features.Check;

public sealed record GuardConfigFile(IReadOnlyList<string>? Exclude);

// .skill-guard.json at the repo root. today it only holds exclude globs
public sealed class GuardConfig(IReadOnlyList<Regex> excludes)
{
    public const string FILE_NAME = ".skill-guard.json";

    public static readonly GuardConfig Empty = new([]);

    public bool IsExcluded(string relativePath) => excludes.Any(e => e.IsMatch(relativePath));

    public static GuardConfig Load(string root)
    {
        var path = Path.Combine(root, FILE_NAME);
        if (!File.Exists(path))
        {
            return Empty;
        }

        GuardConfigFile? file;
        try
        {
            file = JsonSerializer.Deserialize(File.ReadAllText(path), CheckJson.Default.GuardConfigFile);
        }
        catch (JsonException e)
        {
            throw new SkillGuardException($"{FILE_NAME} is not valid json: {e.Message}", $"fix {FILE_NAME} or delete it", ExitCode.Usage);
        }

        return new GuardConfig((file?.Exclude ?? []).Select(Glob).ToArray());
    }

    // ** spans folders, * and ? stay inside one segment. matched against the whole relative path
    public static Regex Glob(string pattern)
    {
        var text = Regex.Escape(pattern.Replace('\\', '/').TrimStart('/'))
            .Replace(@"\*\*/", "(.*/)?")
            .Replace(@"\*\*", ".*")
            .Replace(@"\*", "[^/]*")
            .Replace(@"\?", "[^/]");
        return new Regex($"^{text}$", RegexOptions.CultureInvariant);
    }
}
