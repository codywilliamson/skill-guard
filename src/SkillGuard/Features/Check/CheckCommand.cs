using SkillGuard.Shared;
using SkillGuard.Shared.Output;

namespace SkillGuard.Features.Check;

public sealed record CheckOptions(string Dir, string? SarifPath, bool Strict);

public sealed class CheckCommand(RunContext run)
{
    public async Task<ExitCode> RunAsync(CheckOptions options, CancellationToken ct)
    {
        var root = Path.GetFullPath(options.Dir, run.Env.CurrentDirectory);
        if (!Directory.Exists(root))
        {
            throw SkillGuardException.Usage($"directory '{options.Dir}' does not exist", $"try: {AppInfo.NAME} check .");
        }

        var result = await Checker.RunAsync(options.Dir, root, ct);
        CheckWriters.For(run.Mode, options.Strict).Write(result, run.Elapsed);

        if (options.SarifPath is { } sarif)
        {
            var path = Path.GetFullPath(sarif, run.Env.CurrentDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, Sarif.Write(result, run.Env.Version), ct);
        }

        if (run.Env.GetVariable("GITHUB_ACTIONS") == "true" && run.Mode != OutputMode.Json)
        {
            GitHubOutput.Annotate(result);
            GitHubOutput.AppendSummary(run.Env.GetVariable("GITHUB_STEP_SUMMARY"), result);
        }

        run.Summary = $"{result.FilesScanned} files, {result.Entries.Count} entries, {result.Errors} errors, {result.Warnings} warnings";
        return Fails(result, options.Strict) ? ExitCode.Failed : ExitCode.Success;
    }

    public static bool Fails(CheckResult result, bool strict) => result.Errors > 0 || (strict && result.Warnings > 0);
}
