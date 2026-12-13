using System.Text.Json;
using SkillGuard.Shared.Json;
using SkillGuard.Shared.Output;
using XenoAtom.Terminal;

namespace SkillGuard.Features.Check;

public sealed record EntryLine(string Type, string Kind, string Name, string File, int Listing, int Body);

public sealed record FindingLine(string Type, string Rule, Severity Severity, string File, int Line, string Message, string? Detail);

public sealed record SummaryLine(string Type, bool Ok, int Files, int Entries, int Errors, int Warnings, int ListingChars, int BodyChars);

static class CheckWriters
{
    public static IResultWriter<CheckResult> For(OutputMode mode, bool strict) => mode switch
    {
        OutputMode.Json => new CheckJsonWriter(strict),
        OutputMode.Pretty => new CheckPrettyWriter(strict),
        // agents get findings and the footer, not the budget table
        OutputMode.Agent => new CheckPlainWriter(strict, budget: false),
        _ => new CheckPlainWriter(strict, budget: true),
    };

    // chars to rough tokens, the usual 4:1 for english prose
    public static int Tokens(int chars) => (int)Math.Round(chars / 4.0, MidpointRounding.AwayFromZero);
}

sealed class CheckJsonWriter(bool strict) : IResultWriter<CheckResult>
{
    public void Write(CheckResult result, TimeSpan elapsed)
    {
        foreach (var e in result.Entries)
        {
            Console.Out.WriteLine(JsonSerializer.Serialize(new EntryLine("entry", e.Kind, e.Name, e.File, e.Listing, e.Body), SkillGuardJson.Readable.EntryLine));
        }

        foreach (var f in result.Findings)
        {
            Console.Out.WriteLine(JsonSerializer.Serialize(new FindingLine("finding", f.Rule, f.Severity, f.File, f.Line, f.Message, f.Detail), SkillGuardJson.Readable.FindingLine));
        }

        var summary = new SummaryLine("summary", !CheckCommand.Fails(result, strict), result.FilesScanned, result.Entries.Count,
            result.Errors, result.Warnings, result.ListingChars, result.BodyChars);
        Console.Out.WriteLine(JsonSerializer.Serialize(summary, SkillGuardJson.Readable.SummaryLine));
    }
}

// greppable: every line starts with what it is
sealed class CheckPlainWriter(bool strict, bool budget) : IResultWriter<CheckResult>
{
    public void Write(CheckResult result, TimeSpan elapsed)
    {
        if (budget)
        {
            foreach (var e in result.Entries)
            {
                Console.Out.WriteLine($"entry {e.Kind} {ControlChars.Clean(e.Name)} listing {e.Listing} body {e.Body}");
            }
            Console.Out.WriteLine($"budget listing {result.ListingChars} chars (~{CheckWriters.Tokens(result.ListingChars)} tokens) always loaded, bodies {result.BodyChars} chars (~{CheckWriters.Tokens(result.BodyChars)} tokens) on invoke");
        }

        foreach (var f in result.Findings)
        {
            var label = f.Severity == Severity.Error ? "error" : "warning";
            Console.Out.WriteLine($"{label} {ControlChars.Clean(f.File)}:{f.Line} {f.Rule} {ControlChars.Clean(f.Message)}");
            if (f.Detail is { } detail)
            {
                Console.Out.WriteLine($"  {ControlChars.Clean(detail)}");
            }
        }

        var verdict = CheckCommand.Fails(result, strict) ? "FAILED" : "ok";
        Console.Out.WriteLine($"{verdict} {result.FilesScanned} files, {result.Entries.Count} entries, {result.Errors} errors, {result.Warnings} warnings ({Durations.Format(elapsed)})");
    }
}

sealed class CheckPrettyWriter(bool strict) : IResultWriter<CheckResult>
{
    const int NAME_WIDTH = 28;
    const int KIND_WIDTH = 8;
    const int NUMBER_WIDTH = 8;

    public void Write(CheckResult result, TimeSpan elapsed)
    {
        if (result.Entries.Count > 0)
        {
            var rule = new string('─', KIND_WIDTH + NAME_WIDTH + (NUMBER_WIDTH * 2) + 1);
            Terminal.WriteMarkupLine($"[dim]{"kind",-KIND_WIDTH}{"name",-NAME_WIDTH}{"listing",NUMBER_WIDTH}{"body",NUMBER_WIDTH}[/]");
            Terminal.WriteMarkupLine($"[dim]{rule}[/]");
            foreach (var e in result.Entries)
            {
                var name = TextFit.KeepEnd(ControlChars.Clean(e.Name), NAME_WIDTH - 1);
                Terminal.WriteMarkupLine($"[dim]{e.Kind,-KIND_WIDTH}[/][cyan]{name.PadRight(NAME_WIDTH)}[/]{e.Listing,NUMBER_WIDTH}{e.Body,NUMBER_WIDTH}");
            }
            Terminal.WriteMarkupLine($"[dim]{rule}[/]");
            Terminal.WriteMarkupLine($"always loaded [bold]~{CheckWriters.Tokens(result.ListingChars)} tokens[/] [dim]({result.ListingChars} chars of names and descriptions)[/]");
            Terminal.WriteMarkupLine($"on invoke     ~{CheckWriters.Tokens(result.BodyChars)} tokens [dim]({result.BodyChars} chars of bodies)[/]");
            Terminal.WriteLine();
        }

        foreach (var f in result.Findings)
        {
            var mark = f.Severity == Severity.Error ? "[red]✗[/]" : "[yellow]![/]";
            var where = ControlChars.Clean($"{f.File}:{f.Line}");
            Terminal.WriteMarkup(mark);
            Terminal.WriteMarkupLine($" {where}  {ControlChars.Clean(f.Message)}  [dim]{f.Rule}[/]");
            if (f.Detail is { } detail)
            {
                Terminal.WriteMarkupLine($"    [dim]{ControlChars.Clean(detail)}[/]");
            }
        }

        if (result.Findings.Count > 0)
        {
            Terminal.WriteLine();
        }

        var counts = $"{Durations.Plural(result.FilesScanned, "file")}, {Durations.Plural(result.Entries.Count, "entry", "entries")}";
        if (CheckCommand.Fails(result, strict))
        {
            Terminal.WriteMarkupLine($"[red]✗[/] [bold]{Durations.Plural(result.Errors, "error")}[/], {Durations.Plural(result.Warnings, "warning")} in {counts} [dim]{Durations.Format(elapsed)}[/]");
        }
        else
        {
            var warnings = result.Warnings > 0 ? $", {Durations.Plural(result.Warnings, "warning")}" : "";
            Terminal.WriteMarkupLine($"[green]✓[/] [bold]{counts} clean[/]{warnings} [dim]in {Durations.Format(elapsed)}[/]");
        }
    }
}
