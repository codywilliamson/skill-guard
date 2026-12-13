using System.Text.Json.Serialization;

namespace SkillGuard.Features.Check;

[JsonConverter(typeof(JsonStringEnumConverter<Severity>))]
public enum Severity
{
    [JsonStringEnumMemberName("error")]
    Error,

    [JsonStringEnumMemberName("warning")]
    Warning,
}

// file is repo-relative with forward slashes, line is 1-based
public sealed record Finding(string Rule, Severity Severity, string File, int Line, string Message, string? Detail = null);

// one skill, agent or command and what it costs in context
public sealed record Entry(string Kind, string Name, string File, int Listing, int Body);

public sealed record CheckResult(string Dir, int FilesScanned, IReadOnlyList<Entry> Entries, IReadOnlyList<Finding> Findings)
{
    public int Errors => Findings.Count(f => f.Severity == Severity.Error);

    public int Warnings => Findings.Count(f => f.Severity == Severity.Warning);

    public int ListingChars => Entries.Sum(e => e.Listing);

    public int BodyChars => Entries.Sum(e => e.Body);
}
