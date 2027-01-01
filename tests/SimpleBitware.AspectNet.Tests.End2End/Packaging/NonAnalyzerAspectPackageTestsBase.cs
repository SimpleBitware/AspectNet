using System.IO.Compression;

namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests packaging and consumption of an aspect without an analyzer.
/// </summary>
public abstract class NonAnalyzerAspectPackageTestsBase : AspectPackageTestsBase
{
    protected abstract string AspectName { get; }
    protected abstract string AttributeName { get; }

    [Test]
    public async Task Pack_Should_IncludeAspectAndAllowConsumerToBuild()
    {
        var root = FindRepositoryRoot();
        var temporaryDirectory = Path.Join(Path.GetTempPath(), $"aspectnet-package-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var aspectName = $"SimpleBitware.AspectNet.Aspects.{AspectName}";
            var aspectProject = Path.Join(root, "src", aspectName, $"{aspectName}.csproj");
            var abstractionsProject = Path.Join(root, "src", "SimpleBitware.AspectNet.Abstractions", "SimpleBitware.AspectNet.Abstractions.csproj");
            var version = $"0.0.0-package-test.{Guid.NewGuid():N}";
            var feed = Path.Join(temporaryDirectory, "feed");
            var packAbstractions = await RunDotnetAsync(root, "pack", abstractionsProject, "-c", Configuration, "--no-build", "--no-restore", "-o", feed, $"-p:MinVerVersionOverride={version}");
            Assert.That(packAbstractions.ExitCode, Is.Zero, packAbstractions.Output);
            var packAspect = await RunDotnetAsync(root, "pack", aspectProject, "-c", Configuration, "--no-build", "--no-restore", "-o", feed, $"-p:MinVerVersionOverride={version}");
            Assert.That(packAspect.ExitCode, Is.Zero, packAspect.Output);

            var package = Path.Join(feed, $"{aspectName}.{version}.nupkg");
            await using (var archive = await ZipFile.OpenReadAsync(package))
            {
                Assert.That(archive.GetEntry($"lib/netstandard2.0/{aspectName}.dll"), Is.Not.Null);
                Assert.That(archive.Entries.Any(entry => entry.FullName.StartsWith("analyzers/", StringComparison.OrdinalIgnoreCase)), Is.False);
            }

            var consumer = Path.Join(temporaryDirectory, "consumer");
            Directory.CreateDirectory(consumer);
            await File.WriteAllTextAsync(Path.Join(consumer, "Consumer.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                    <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
                    <ItemGroup><PackageReference Include="{aspectName}" Version="{version}" /></ItemGroup>
                </Project>
                """);
            await File.WriteAllTextAsync(Path.Join(consumer, "Example.cs"), $$"""
                using SimpleBitware.AspectNet.Aspects;
                public class Example
                {
                    [{{AttributeName}}]
                    public int Value() => 1;
                }
                """);
            var restore = await RestoreAsync(consumer, feed, Path.Join(temporaryDirectory, "packages"));
            Assert.That(restore.ExitCode, Is.Zero, restore.Output);
            var build = await RunDotnetAsync(consumer, "build", "--no-restore");
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Output, Does.Not.Contain("AD0001").And.Not.Contain("CS8032"), build.Output);
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }
}
