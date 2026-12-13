using System.Text.Json;
using System.Text.Json.Serialization;

namespace SkillGuard.Features.Check;

public sealed record SarifLog(
    [property: JsonPropertyName("$schema")] string Schema,
    string Version,
    IReadOnlyList<SarifRun> Runs);

public sealed record SarifRun(SarifTool Tool, IReadOnlyList<SarifResult> Results);

public sealed record SarifTool(SarifDriver Driver);

public sealed record SarifDriver(string Name, string Version, string InformationUri, IReadOnlyList<SarifRule> Rules);

public sealed record SarifRule(string Id, string Name, SarifText ShortDescription, SarifText Help, SarifConfiguration DefaultConfiguration);

public sealed record SarifConfiguration(string Level);

public sealed record SarifText(string Text);

public sealed record SarifResult(string RuleId, string Level, SarifText Message, IReadOnlyList<SarifLocation> Locations);

public sealed record SarifLocation(SarifPhysicalLocation PhysicalLocation);

public sealed record SarifPhysicalLocation(SarifArtifact ArtifactLocation, SarifRegion Region);

public sealed record SarifArtifact(string Uri);

public sealed record SarifRegion(int StartLine);

// sarif 2.1.0 for github code scanning: findings show up in the security tab and inline on prs
public static class Sarif
{
    const string SCHEMA = "https://json.schemastore.org/sarif-2.1.0.json";
    const string INFORMATION_URI = "https://github.com/codywilliamson/skill-guard";

    public static string Write(CheckResult result, string version)
    {
        var rules = Rules.All.Select(r => new SarifRule(
            r.Id,
            r.Title,
            new SarifText(r.Title),
            new SarifText(r.Help),
            new SarifConfiguration(Level(r.Severity)))).ToArray();
        var results = result.Findings.Select(f => new SarifResult(
            f.Rule,
            Level(f.Severity),
            new SarifText(f.Detail is null ? f.Message : $"{f.Message}: {f.Detail}"),
            [new SarifLocation(new SarifPhysicalLocation(new SarifArtifact(f.File), new SarifRegion(f.Line)))])).ToArray();
        var log = new SarifLog(SCHEMA, "2.1.0", [new SarifRun(new SarifTool(new SarifDriver("skill-guard", version, INFORMATION_URI, rules)), results)]);
        return JsonSerializer.Serialize(log, CheckJson.Default.SarifLog);
    }

    static string Level(Severity severity) => severity == Severity.Error ? "error" : "warning";
}
