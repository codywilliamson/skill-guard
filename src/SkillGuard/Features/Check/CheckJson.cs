using System.Text.Json.Serialization;

namespace SkillGuard.Features.Check;

// sarif and the config file are other people's formats, so they get camelCase and their own context
[JsonSerializable(typeof(GuardConfigFile))]
[JsonSerializable(typeof(SarifLog))]
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    WriteIndented = true)]
public partial class CheckJson : JsonSerializerContext;
