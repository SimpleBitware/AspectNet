using System.Diagnostics;

namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Provides common helpers for aspect package tests.
/// </summary>
public abstract class AspectPackageTestsBase
{
#if DEBUG
    protected const string Configuration = "Debug";
#else
    protected const string Configuration = "Release";
#endif

    protected static Task<(int ExitCode, string Output)> RestoreAsync(string project, string feed, string packages)
    {
        var arguments = new List<string>
        {
            "restore", "--source", feed, "--source", "https://api.nuget.org/v3/index.json",
            "--packages", packages, "--ignore-failed-sources", "-p:NuGetAudit=false"
        };
        var globalPackages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        if (Directory.Exists(globalPackages))
            arguments.Add($"-p:RestoreAdditionalProjectFallbackFolders={globalPackages}");
        return RunDotnetAsync(project, [.. arguments]);
    }

    protected static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Join(directory.FullName, "SimpleBitware.AspectNet.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new DirectoryNotFoundException("Could not locate the repository root.");
    }

    protected static async Task<(int ExitCode, string Output)> RunDotnetAsync(string workingDirectory, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            Environment =
            {
                ["MSBUILDDISABLENODEREUSE"] = "1"
            }
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start dotnet.");
        var standardOutput = process.StandardOutput.ReadToEndAsync();
        var standardError = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, (await standardOutput) + (await standardError));
    }
}
