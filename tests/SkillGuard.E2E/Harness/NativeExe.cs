using System.Diagnostics;

namespace SkillGuard.E2E.Harness;

// set SKILL_GUARD_EXE to reuse an existing build instead of publishing
public static class NativeExe
{
    public static string Path { get; private set; } = "";

    [Before(TestSession)]
    public static async Task Publish()
    {
        if (Environment.GetEnvironmentVariable("SKILL_GUARD_EXE") is { Length: > 0 } existing)
        {
            Path = System.IO.Path.GetFullPath(existing);
            return;
        }

        var repo = RepoRoot();
        var output = System.IO.Path.Combine(repo, "artifacts", "e2e");
        var psi = new ProcessStartInfo("dotnet", ["publish", System.IO.Path.Combine(repo, "src", "SkillGuard"), "-c", "Release", "-o", output])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // aot link needs vswhere.exe on PATH
        var vsInstaller = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
        if (OperatingSystem.IsWindows() && Directory.Exists(vsInstaller))
        {
            psi.Environment["PATH"] = Environment.GetEnvironmentVariable("PATH") + System.IO.Path.PathSeparator + vsInstaller;
        }

        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"native publish failed ({process.ExitCode}):\n{await stdout}\n{await stderr}");
        }

        Path = System.IO.Path.Combine(output, OperatingSystem.IsWindows() ? "skill-guard.exe" : "skill-guard");
    }

    public static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(dir.FullName, "SkillGuard.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("cannot find SkillGuard.slnx above " + AppContext.BaseDirectory);
    }
}
