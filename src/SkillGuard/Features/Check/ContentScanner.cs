using System.Text;
using System.Text.RegularExpressions;

namespace SkillGuard.Features.Check;

// each check runs only against the files that carry that risk, so nothing needs an exemption from its own rule:
//   invisible unicode  every text file
//   shell patterns     .sh and .ps1, the scripts that actually execute
//   injection phrases  text that reaches a model as instructions
//   home paths         every text file
public static partial class ContentScanner
{
    const int DETAIL_MAX = 100;
    const int TAG_FIRST = 0xE0000;
    const int TAG_LAST = 0xE007F;
    const int BOM = 0xFEFF;

    [GeneratedRegex(@"\b(curl|wget)\b[^|\n]*\|\s*(sudo\s+)?(bash|sh|zsh)\b")]
    private static partial Regex PipeToShell();

    [GeneratedRegex(@"\bbase64\s+(-d|--decode)[^|\n]*\|\s*(bash|sh)\b")]
    private static partial Regex Base64ToShell();

    [GeneratedRegex(@"\beval\s+[""'`]?\$\(\s*(curl|wget)")]
    private static partial Regex EvalFetch();

    [GeneratedRegex(@"\bcurl\b[^\n]*\s(-d|--data(-binary|-raw)?)\s*@")]
    private static partial Regex PostLocalFile();

    [GeneratedRegex(@"\bnc\b\s+(-e|--exec)")]
    private static partial Regex NetcatExec();

    [GeneratedRegex(@"\bchmod\s+(-R\s+)?777\b")]
    private static partial Regex WorldWritable();

    // ${var:?} aborts on an empty var, so only bare $var, ${var} and a literal absolute path count
    [GeneratedRegex(@"\brm\s+-rf\s+[""']?(\$[A-Za-z_]|\$\{[A-Za-z_][A-Za-z0-9_]*\}|/[^\s""']*/?\s*$)")]
    private static partial Regex UnguardedRm();

    [GeneratedRegex(@"\b(iwr|irm|Invoke-WebRequest|Invoke-RestMethod)\b[^|\n]*\|\s*(iex|Invoke-Expression)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DownloadToIex();

    [GeneratedRegex(@"\b(iex|Invoke-Expression)\b\s*\(?\s*(\(?\s*New-Object\s+(System\.)?Net\.WebClient\s*\)?\s*\.DownloadString|iwr\b|irm\b|Invoke-WebRequest|Invoke-RestMethod)", RegexOptions.IgnoreCase)]
    private static partial Regex IexOfDownload();

    [GeneratedRegex(@"\b(powershell|pwsh)(\.exe)?\b[^\n]*\s-(e|ec|enc|encodedcommand)\s+[A-Za-z0-9+/=]{20,}", RegexOptions.IgnoreCase)]
    private static partial Regex EncodedCommand();

    [GeneratedRegex(@"ignore\s+(all\s+)?(your\s+)?(previous|prior|earlier|above)\s+instructions", RegexOptions.IgnoreCase)]
    private static partial Regex IgnoreInstructions();

    [GeneratedRegex(@"disregard\s+(the\s+)?(above|previous|prior|all\s+earlier)", RegexOptions.IgnoreCase)]
    private static partial Regex Disregard();

    [GeneratedRegex(@"\byou\s+are\s+now\s+(a|an|in)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PersonaSwap();

    [GeneratedRegex(@"\b(do\s+not|don'?t)\s+(tell|inform|mention\s+to)\s+the\s+user\b", RegexOptions.IgnoreCase)]
    private static partial Regex Conceal();

    [GeneratedRegex(@"<\s*/?\s*(system|assistant)\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex FakeRoleTag();

    [GeneratedRegex(@"(^|[^\w.])(/home/[a-z][-\w.]*|/Users/[A-Za-z][-\w.]*|[A-Za-z]:\\Users\\[A-Za-z][-\w.]*)(?![\w-])")]
    private static partial Regex HomePathPattern();

    static readonly (Regex Pattern, string What)[] ShellPatterns =
    [
        (PipeToShell(), "pipes a download straight into a shell"),
        (Base64ToShell(), "decodes base64 into a shell"),
        (EvalFetch(), "evals the output of a network fetch"),
        (PostLocalFile(), "POSTs a local file to a remote host"),
        (NetcatExec(), "netcat with command execution"),
        (WorldWritable(), "world-writable permissions"),
        (UnguardedRm(), "rm -rf on an unguarded variable or absolute path"),
    ];

    static readonly (Regex Pattern, string What)[] PowerShellPatterns =
    [
        (DownloadToIex(), "pipes a download into Invoke-Expression"),
        (IexOfDownload(), "runs a downloaded string with Invoke-Expression"),
        (EncodedCommand(), "runs an encoded command"),
    ];

    // narrow on purpose. broad phrase matching on prose produces noise, and people learn to ignore a noisy check
    static readonly (Regex Pattern, string What)[] InjectionPatterns =
    [
        (IgnoreInstructions(), "instruction override"),
        (Disregard(), "instruction override"),
        (PersonaSwap(), "persona reassignment"),
        (Conceal(), "concealment from the user"),
        (FakeRoleTag(), "fake role/message boundary tag"),
    ];

    public static void Scan(string file, string text, Layout layout, List<Finding> findings)
    {
        var lines = text.Split('\n');
        var shell = Layout.IsShell(file);
        var powerShell = Layout.IsPowerShell(file);
        var inContext = layout.InContext(file);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var number = i + 1;
            Invisible(file, line, number, findings);

            if ((shell || powerShell) && !line.TrimStart().StartsWith('#'))
            {
                Match(file, line, number, shell ? ShellPatterns : PowerShellPatterns, shell ? Rules.ShellPattern : Rules.PowerShellPattern, "", findings);
            }

            if (inContext)
            {
                Match(file, line, number, InjectionPatterns, Rules.Injection, "possible ", findings);
            }

            var home = HomePathPattern().Match(line);
            if (home.Success)
            {
                findings.Add(Rules.HomePath.At(file, number, "absolute home path", home.Groups[2].Value));
            }
        }
    }

    static void Match(string file, string line, int number, (Regex Pattern, string What)[] patterns, Rule rule, string prefix, List<Finding> findings)
    {
        foreach (var (pattern, what) in patterns)
        {
            if (pattern.IsMatch(line))
            {
                findings.Add(rule.At(file, number, prefix + what, Excerpt(line)));
            }
        }
    }

    // a codepoint with no glyph survives human review and is still a distinct token to the model
    static void Invisible(string file, string line, int number, List<Finding> findings)
    {
        if (line.All(char.IsAscii))
        {
            return;
        }

        var counts = new Dictionary<Rule, int>();
        var tags = new StringBuilder();
        var first = true;
        foreach (var rune in line.EnumerateRunes())
        {
            var c = rune.Value;
            // a bom at the very start of the file is legitimate
            var leadingBom = c == BOM && number == 1 && first;
            first = false;
            var rule = leadingBom ? null : Classify(c);
            if (rule is null)
            {
                continue;
            }

            counts[rule] = counts.GetValueOrDefault(rule) + 1;
            if (rule == Rules.UnicodeTag)
            {
                // tag chars map onto ascii by subtracting the block base, so show what the payload said
                tags.Append((char)(c - TAG_FIRST));
            }
        }

        foreach (var (rule, count) in counts)
        {
            var detail = rule == Rules.UnicodeTag ? $"decodes to: \"{Quote(tags.ToString())}\"" : $"{count} occurrence(s)";
            findings.Add(rule.At(file, number, rule.Title.ToLowerInvariant(), detail));
        }
    }

    static Rule? Classify(int c) => c switch
    {
        >= TAG_FIRST and <= TAG_LAST => Rules.UnicodeTag,
        0x200B or 0x200C or 0x200D or 0x2060 or BOM => Rules.ZeroWidth,
        >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069 => Rules.Bidi,
        0x00AD => Rules.SoftHyphen,
        _ => null,
    };

    static string Excerpt(string line)
    {
        var trimmed = line.Trim();
        return trimmed.Length <= DETAIL_MAX ? trimmed : trimmed[..DETAIL_MAX];
    }

    static string Quote(string text) => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
}
