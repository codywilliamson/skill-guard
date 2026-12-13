using System.Text;

namespace SkillGuard.Features.Check;

// inside github actions: one annotation per finding, and a table in the job summary
static class GitHubOutput
{
    public static void Annotate(CheckResult result)
    {
        foreach (var f in result.Findings)
        {
            var level = f.Severity == Severity.Error ? "error" : "warning";
            var message = f.Detail is null ? f.Message : $"{f.Message}: {f.Detail}";
            Console.Out.WriteLine($"::{level} file={Property(f.File)},line={f.Line},title={Property(f.Rule)}::{Data(message)}");
        }
    }

    public static void AppendSummary(string? path, CheckResult result)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var md = new StringBuilder();
        md.AppendLine("### skill-guard");
        md.AppendLine();
        md.AppendLine($"{result.FilesScanned} files, {result.Entries.Count} entries, **{result.Errors} errors**, {result.Warnings} warnings. Names and descriptions cost ~{CheckWriters.Tokens(result.ListingChars)} tokens on every session.");
        md.AppendLine();
        if (result.Entries.Count > 0)
        {
            md.AppendLine("| kind | name | listing | body |");
            md.AppendLine("|---|---|--:|--:|");
            foreach (var e in result.Entries)
            {
                md.AppendLine($"| {e.Kind} | `{Cell(e.Name)}` | {e.Listing} | {e.Body} |");
            }
            md.AppendLine();
        }

        if (result.Findings.Count > 0)
        {
            md.AppendLine("| | where | rule | finding |");
            md.AppendLine("|---|---|---|---|");
            foreach (var f in result.Findings)
            {
                var mark = f.Severity == Severity.Error ? "✗" : "!";
                md.AppendLine($"| {mark} | `{Cell(f.File)}:{f.Line}` | `{f.Rule}` | {Cell(f.Message)} |");
            }
        }

        File.AppendAllText(path, md.ToString());
    }

    static string Data(string text) => text.Replace("%", "%25").Replace("\r", "%0D").Replace("\n", "%0A");

    static string Property(string text) => Data(text).Replace(":", "%3A").Replace(",", "%2C");

    static string Cell(string text) => text.Replace("|", "\\|").Replace("`", "'").Replace("\n", " ");
}
