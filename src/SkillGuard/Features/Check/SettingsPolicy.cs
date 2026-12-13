using System.Text.Json;
using System.Text.RegularExpressions;

namespace SkillGuard.Features.Check;

// settings.json decides what claude may do without asking, so a permission change is a security change
public static partial class SettingsPolicy
{
    const int DETAIL_MAX = 80;

    public static readonly string[] Files = ["settings.json", ".claude/settings.json"];

    [GeneratedRegex(@"^Bash$|^Bash\(\s*\*\s*\)$|^Write$|^Edit$")]
    private static partial Regex UnboundedRule();

    // $HOME for a synced user config, the project dir or plugin root for a shared one
    [GeneratedRegex(@"^\s*(bash|sh|node|pwsh)?\s*""?\$(HOME|\{HOME\}|CLAUDE_PROJECT_DIR|\{CLAUDE_PROJECT_DIR\}|\{CLAUDE_PLUGIN_ROOT\}|CLAUDE_PLUGIN_ROOT)")]
    private static partial Regex RelativeHook();

    public static void Check(string file, string text, List<Finding> findings)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            findings.Add(Rules.SettingsInvalid.At(file, (int)(e.LineNumber ?? 0) + 1, "invalid JSON", e.Message));
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (root.TryGetProperty("permissions", out var permissions) && permissions.ValueKind == JsonValueKind.Object)
            {
                if (permissions.TryGetProperty("defaultMode", out var mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() == "bypassPermissions")
                {
                    findings.Add(Rules.BypassPermissions.At(file, LineOf(text, "bypassPermissions"), "defaultMode is bypassPermissions",
                        "disables every permission prompt for anyone who uses this"));
                }

                if (permissions.TryGetProperty("allow", out var allow) && allow.ValueKind == JsonValueKind.Array)
                {
                    foreach (var rule in allow.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.String).Select(r => r.GetString()!))
                    {
                        if (UnboundedRule().IsMatch(rule))
                        {
                            findings.Add(Rules.UnboundedAllow.At(file, LineOf(text, $"\"{rule}\""), $"unbounded allow rule \"{rule}\"",
                                "pre-approves an entire tool with no argument filter"));
                        }
                    }
                }
            }

            if (root.TryGetProperty("hooks", out var hooks))
            {
                WalkHooks(file, text, hooks, findings);
            }
        }
    }

    static void WalkHooks(string file, string text, JsonElement node, List<Finding> findings)
    {
        switch (node.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in node.EnumerateArray())
                {
                    WalkHooks(file, text, item, findings);
                }
                break;
            case JsonValueKind.Object:
                foreach (var property in node.EnumerateObject())
                {
                    if (property.Name == "command" && property.Value.ValueKind == JsonValueKind.String)
                    {
                        var command = property.Value.GetString()!;
                        if (!RelativeHook().IsMatch(command))
                        {
                            var detail = command.Length <= DETAIL_MAX ? command : command[..DETAIL_MAX];
                            findings.Add(Rules.HookPath.At(file, LineOf(text, command), "hook command is not $HOME or project relative", detail));
                        }
                    }
                    WalkHooks(file, text, property.Value, findings);
                }
                break;
        }
    }

    // json escapes some characters, so fall back to line 1 when the raw value isn't found
    static int LineOf(string text, string needle)
    {
        var index = text.IndexOf(needle, StringComparison.Ordinal);
        return index < 0 ? 1 : text.AsSpan(0, index).Count('\n') + 1;
    }
}
