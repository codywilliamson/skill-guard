using System.Text.RegularExpressions;

namespace SkillGuard.Features.Check;

public sealed record Frontmatter(IReadOnlyList<KeyValuePair<string, string>> Fields, string Body)
{
    public string? this[string key] =>
        Fields.Where(f => f.Key == key).Select(f => f.Value).LastOrDefault();
}

// deliberately not a yaml library: only top-level keys matter, and a parser dependency
// would be supply-chain surface in a tool whose pitch is "you can audit this"
public static partial class FrontmatterParser
{
    const string FENCE = "---\n";
    const string CLOSE = "\n---";

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_-]*):\s?(.*)$")]
    private static partial Regex KeyLine();

    public enum Outcome { Parsed, Missing, Unclosed }

    // text must already be lf-normalised
    public static (Outcome Outcome, Frontmatter? Value) Parse(string text)
    {
        if (!text.StartsWith(FENCE, StringComparison.Ordinal))
        {
            return (Outcome.Missing, null);
        }

        var end = text.IndexOf(CLOSE, 3, StringComparison.Ordinal);
        if (end == -1)
        {
            return (Outcome.Unclosed, null);
        }

        var fields = new List<KeyValuePair<string, string>>();
        foreach (var line in text[FENCE.Length..end].Split('\n'))
        {
            if (line.Trim().Length == 0 || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var match = KeyLine().Match(line);
            if (match.Success)
            {
                fields.Add(new(match.Groups[1].Value, match.Groups[2].Value.Trim()));
            }
            else if (fields.Count > 0 && char.IsWhiteSpace(line[0]))
            {
                // continuation or list item folds into the previous key
                var last = fields[^1];
                fields[^1] = new(last.Key, $"{last.Value} {line.Trim()}".Trim());
            }
        }

        return (Outcome.Parsed, new Frontmatter(fields, text[(end + CLOSE.Length)..]));
    }
}
