using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;

namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests an aspect package's analyzer and its dependencies.
/// </summary>
public abstract class AnalyzerPackageTestsBase : AspectPackageTestsBase
{
    protected abstract string AspectName { get; }
    protected abstract string InvalidMember { get; }
    protected abstract string DiagnosticId { get; }

    [Test]
    public async Task Pack_Should_IncludeResolvedAnalyzerDependencies_AndRejectMissingOutputs()
    {
        // given
        var root = FindRepositoryRoot();
        var temporaryDirectory = Path.Join(Path.GetTempPath(), $"aspectnet-package-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var analyzerName = $"SimpleBitware.AspectNet.Analyzers.{AspectName}";
            var aspectName = $"SimpleBitware.AspectNet.Aspects.{AspectName}";
            var analyzerProject = Path.Join(root, "src", analyzerName, $"{analyzerName}.csproj");
            var aspectProject = Path.Join(root, "src", aspectName, $"{aspectName}.csproj");
            var abstractionsProject = Path.Join(root, "src", "SimpleBitware.AspectNet.Abstractions", "SimpleBitware.AspectNet.Abstractions.csproj");
            var analyzerDll = Path.Join(Path.GetDirectoryName(analyzerProject)!, "bin", Configuration, "netstandard2.0", $"{analyzerName}.dll");
            var version = $"0.0.0-package-test.{Guid.NewGuid():N}";
            var feed = Path.Join(temporaryDirectory, "feed");
            var package = Path.Join(feed, $"{aspectName}.{version}.nupkg");

            // when
            var packAbstractions = await RunDotnetAsync(root, "pack", abstractionsProject, "-c", Configuration, "--no-build", "--no-restore", "-o", feed, $"-p:MinVerVersionOverride={version}");
            var packAspect = await RunDotnetAsync(root, "pack", aspectProject, "-c", Configuration, "--no-build", "--no-restore", "-o", feed, $"-p:MinVerVersionOverride={version}");

            // then
            Assert.That(packAbstractions.ExitCode, Is.Zero, packAbstractions.Output);
            Assert.That(packAspect.ExitCode, Is.Zero, packAspect.Output);
            await using (var archive = await ZipFile.OpenReadAsync(package))
            {
                Assert.That(archive.GetEntry($"analyzers/dotnet/cs/{analyzerName}.dll"), Is.Not.Null);
                Assert.That(archive.GetEntry("analyzers/dotnet/cs/SimpleBitware.AspectNet.Analyzers.Abstractions.dll"), Is.Not.Null);
                Assert.That(archive.GetEntry("analyzers/dotnet/cs/Microsoft.CodeAnalysis.dll"), Is.Null);
            }
            var analyzerItems = await RunDotnetAsync(root, "msbuild", aspectProject, "-t:PackAspectAnalyzers",
                $"-p:Configuration={Configuration}", "-getItem:_AspectAnalyzerDlls", "-nologo", "-v:quiet");
            Assert.That(analyzerItems.ExitCode, Is.Zero, analyzerItems.Output);
            using (var result = JsonDocument.Parse(analyzerItems.Output))
            {
                var files = result.RootElement.GetProperty("Items").GetProperty("_AspectAnalyzerDlls").EnumerateArray()
                    .Select(item => Path.GetFileName(item.GetProperty("Identity").GetString())).ToArray();
                Assert.That(files.Count(file => file == $"{analyzerName}.dll"), Is.EqualTo(1));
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
                    {{InvalidMember}}
                }
                """);
            var globalPackages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
                ?? Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
            var restoreArguments = new List<string>
            {
                "restore", "--source", feed, "--source", "https://api.nuget.org/v3/index.json",
                "--packages", Path.Join(temporaryDirectory, "packages")
            };
            if (Directory.Exists(globalPackages))
                restoreArguments.Add($"-p:RestoreAdditionalProjectFallbackFolders={globalPackages}");
            var restore = await RunDotnetAsync(consumer, [.. restoreArguments]);
            Assert.That(restore.ExitCode, Is.Zero, restore.Output);
            var consumerBuild = await RunDotnetAsync(consumer, "build", "--no-restore");
            Assert.That(consumerBuild.ExitCode, Is.Not.Zero, consumerBuild.Output);
            Assert.That(consumerBuild.Output, Does.Contain($"error {DiagnosticId}"), consumerBuild.Output);
            Assert.That(consumerBuild.Output, Does.Not.Contain("AD0001").And.Not.Contain("CS8032"), consumerBuild.Output);

            var missingOutput = Path.Join(temporaryDirectory, "missing");
            Directory.CreateDirectory(missingOutput);
            var missingAnalyzer = await GetAnalyzerFilesAsync(root, analyzerProject, missingOutput);
            Assert.That(missingAnalyzer.ExitCode, Is.Not.Zero, missingAnalyzer.Output);
            Assert.That(missingAnalyzer.Output, Does.Contain("Analyzer package file not found").And.Contain($"{analyzerName}.dll"));
            File.Copy(analyzerDll, Path.Join(missingOutput, Path.GetFileName(analyzerDll)));
            var missingDependency = await GetAnalyzerFilesAsync(root, analyzerProject, missingOutput);
            Assert.That(missingDependency.ExitCode, Is.Not.Zero, missingDependency.Output);
            Assert.That(missingDependency.Output, Does.Contain("Analyzer package file not found").And.Contain("SimpleBitware.AspectNet.Analyzers.Abstractions.dll"));

            var extraDependency = Path.Join(temporaryDirectory, "dependency");
            Directory.CreateDirectory(extraDependency);
            var extraProject = Path.Join(extraDependency, "AdditionalDependency.csproj");
            await File.WriteAllTextAsync(extraProject, """
                <Project Sdk="Microsoft.NET.Sdk">
                    <PropertyGroup><TargetFramework>netstandard2.0</TargetFramework></PropertyGroup>
                </Project>
                """);
            var extraBuild = await RunDotnetAsync(extraDependency, "build", "-c", Configuration);
            Assert.That(extraBuild.ExitCode, Is.Zero, extraBuild.Output);
            var targets = Path.Join(temporaryDirectory, "extra-dependency.targets");
            await File.WriteAllTextAsync(targets, $$"""
                <Project>
                    <ItemGroup Condition="'$(MSBuildProjectName)' == '{{analyzerName}}'">
                        <ProjectReference Include="$(ExtraAnalyzerDependency)" />
                    </ItemGroup>
                </Project>
                """);
            var extraFeed = Path.Join(temporaryDirectory, "extra-feed");
            var packExtra = await RunDotnetAsync(root, "pack", aspectProject, "-c", Configuration, "--no-build", "--no-restore", "-o", extraFeed,
                $"-p:MinVerVersionOverride={version}", $"-p:CustomAfterMicrosoftCommonTargets={targets}", $"-p:ExtraAnalyzerDependency={extraProject}");
            Assert.That(packExtra.ExitCode, Is.Zero, packExtra.Output);
            await using var extraArchive = await ZipFile.OpenReadAsync(Path.Join(extraFeed, Path.GetFileName(package)));
            Assert.That(extraArchive.GetEntry("analyzers/dotnet/cs/AdditionalDependency.dll"), Is.Not.Null);
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Test]
    public async Task Pack_Should_IncludeTransitiveNuGetRuntimeDependencies_When_AnalyzerReferencesPackage()
    {
        // given
        var root = FindRepositoryRoot();
        var temporaryDirectory = Path.Join(Path.GetTempPath(), $"aspectnet-package-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporaryDirectory);
        try
        {
            var suffix = Guid.NewGuid().ToString("N");
            var analyzerName = $"SimpleBitware.AspectNet.Analyzers.{AspectName}";
            var aspectName = $"SimpleBitware.AspectNet.Aspects.{AspectName}";
            var leafName = $"AnalyzerDependencyLeaf{suffix}";
            var packageName = $"AnalyzerDependency{suffix}";
            var feed = Path.Join(temporaryDirectory, "feed");
            var packages = Path.Join(temporaryDirectory, "packages");
            Directory.CreateDirectory(feed);
            var leaf = await CreateDependencyProjectAsync(temporaryDirectory, leafName, null);
            var leafRestore = await RestoreAsync(leaf, feed, packages);
            Assert.That(leafRestore.ExitCode, Is.Zero, leafRestore.Output);
            var leafPack = await RunDotnetAsync(leaf, "pack", "-c", Configuration, "--no-restore", "-o", feed);
            Assert.That(leafPack.ExitCode, Is.Zero, leafPack.Output);
            var dependency = await CreateDependencyProjectAsync(temporaryDirectory, packageName, leafName);
            var dependencyRestore = await RestoreAsync(dependency, feed, packages);
            Assert.That(dependencyRestore.ExitCode, Is.Zero, dependencyRestore.Output);
            var dependencyPack = await RunDotnetAsync(dependency, "pack", "-c", Configuration, "--no-restore", "-o", feed);
            Assert.That(dependencyPack.ExitCode, Is.Zero, dependencyPack.Output);

            var src = Path.Join(temporaryDirectory, "src");
            foreach (var project in new[]
                     {
                         "SimpleBitware.AspectNet.Abstractions",
                         "SimpleBitware.AspectNet.Analyzers.Abstractions",
                         analyzerName,
                         aspectName
                     })
                CopyProject(Path.Join(root, "src", project), Path.Join(src, project));

            File.Copy(Path.Join(root, "README.md"), Path.Join(temporaryDirectory, "README.md"));
            Directory.CreateDirectory(Path.Join(temporaryDirectory, "resources"));
            File.Copy(Path.Join(root, "resources", "logo.png"), Path.Join(temporaryDirectory, "resources", "logo.png"));
            var analyzerProject = Path.Join(src, analyzerName, $"{analyzerName}.csproj");
            var analyzerXml = await File.ReadAllTextAsync(analyzerProject);
            await File.WriteAllTextAsync(analyzerProject, analyzerXml.Replace("</Project>",
                $"""<ItemGroup><PackageReference Include="{packageName}" Version="1.0.0" PrivateAssets="all" /></ItemGroup></Project>"""));
            var analyzerSource = Path.Join(Path.GetDirectoryName(analyzerProject)!, $"{AspectName}Analyzer.cs");
            var source = await File.ReadAllTextAsync(analyzerSource);
            var metadataName = $"protected override string TargetAttributeMetadataName => \"SimpleBitware.AspectNet.Aspects.{AspectName}Attribute\";";
            Assert.That(source, Does.Contain(metadataName));
            await File.WriteAllTextAsync(analyzerSource, source.Replace(metadataName,
                $"""protected override string TargetAttributeMetadataName => global::PackageProbe.Ready ? "SimpleBitware.AspectNet.Aspects.{AspectName}Attribute" : string.Empty;"""));
            var aspect = Path.Join(src, aspectName);
            var restore = await RestoreAsync(aspect, feed, packages);
            Assert.That(restore.ExitCode, Is.Zero, restore.Output);

            // when
            // non-zero numbers distinguish a MinVer version from the SDK default (1.0.0)
            var version = $"7.8.9-package-test.{suffix}";
            var build = await RunDotnetAsync(aspect, "build", "-c", Configuration, "--no-restore",
                $"-p:MinVerVersionOverride={version}", "-p:RunAnalyzers=false", "-p:UseSharedCompilation=false");

            // then
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            Assert.That(build.Output, Does.Not.Contain("CS8032"), build.Output);
            var package = Path.Join(aspect, "bin", Configuration, $"{aspectName}.{version}.nupkg");
            await using var archive = await ZipFile.OpenReadAsync(package);
            Assert.That(archive.GetEntry($"analyzers/dotnet/cs/{packageName}.dll"), Is.Not.Null);
            Assert.That(archive.GetEntry($"analyzers/dotnet/cs/{leafName}.dll"), Is.Not.Null);
            Assert.That(archive.GetEntry("analyzers/dotnet/cs/Microsoft.CodeAnalysis.dll"), Is.Null);
            foreach (var entry in new[]
                     {
                         $"analyzers/dotnet/cs/{analyzerName}.dll",
                         "analyzers/dotnet/cs/SimpleBitware.AspectNet.Analyzers.Abstractions.dll",
                         $"lib/netstandard2.0/{aspectName}.dll"
                     })
                await AssertDllVersionAsync(archive, entry, version, temporaryDirectory);

            var abstractionPackage = Path.Join(src, "SimpleBitware.AspectNet.Abstractions", "bin", Configuration,
                $"SimpleBitware.AspectNet.Abstractions.{version}.nupkg");
            File.Copy(abstractionPackage, Path.Join(feed, Path.GetFileName(abstractionPackage)));
            File.Copy(package, Path.Join(feed, Path.GetFileName(package)));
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
                    {{InvalidMember}}
                }
                """);
            var consumerRestore = await RestoreAsync(consumer, feed, packages);
            Assert.That(consumerRestore.ExitCode, Is.Zero, consumerRestore.Output);
            var consumerBuild = await RunDotnetAsync(consumer, "build", "--no-restore");
            Assert.That(consumerBuild.ExitCode, Is.Not.Zero, consumerBuild.Output);
            Assert.That(consumerBuild.Output, Does.Contain($"error {DiagnosticId}"), consumerBuild.Output);
            Assert.That(consumerBuild.Output, Does.Not.Contain("AD0001").And.Not.Contain("CS8032"), consumerBuild.Output);

            var analyzerAbstractions = Path.Join(src, "SimpleBitware.AspectNet.Analyzers.Abstractions", "bin", Configuration,
                "netstandard2.0", "SimpleBitware.AspectNet.Analyzers.Abstractions.dll");
            File.Delete(analyzerAbstractions);
            var missingPack = await RunDotnetAsync(aspect, "pack", "-c", Configuration, "--no-build", "--no-restore",
                "-o", Path.Join(temporaryDirectory, "missing-feed"), $"-p:MinVerVersionOverride={version}");
            Assert.That(missingPack.ExitCode, Is.Not.Zero, missingPack.Output);
            Assert.That(missingPack.Output, Does.Contain("Analyzer package file not found").And.Contain("SimpleBitware.AspectNet.Analyzers.Abstractions.dll"));
            Assert.That(File.Exists(analyzerAbstractions), Is.False);
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    private static async Task AssertDllVersionAsync(ZipArchive archive, string entryName, string version, string directory)
    {
        var entry = archive.GetEntry(entryName);
        Assert.That(entry, Is.Not.Null, entryName);
        var path = Path.Join(directory, Path.GetFileName(entryName));
        await entry!.ExtractToFileAsync(path, overwrite: true);

        var numericVersion = Version.Parse(version.Split('-')[0]);
        var fileVersion = FileVersionInfo.GetVersionInfo(path);
        Assert.That(fileVersion.ProductVersion, Does.StartWith(version), entryName);
        Assert.That(fileVersion.FileVersion, Is.EqualTo($"{numericVersion}.0"), entryName);
        Assert.That(AssemblyName.GetAssemblyName(path).Version, Is.EqualTo(new Version(numericVersion.Major, 0, 0, 0)), entryName);
    }

    private static async Task<string> CreateDependencyProjectAsync(string root, string name, string? dependency)
    {
        var directory = Path.Join(root, name);
        Directory.CreateDirectory(directory);
        var reference = dependency is null ? "" : $"""<ItemGroup><PackageReference Include="{dependency}" Version="1.0.0" /></ItemGroup>""";
        await File.WriteAllTextAsync(Path.Join(directory, $"{name}.csproj"), $"""
            <Project Sdk="Microsoft.NET.Sdk">
                <PropertyGroup><TargetFramework>netstandard2.0</TargetFramework><Version>1.0.0</Version></PropertyGroup>
                {reference}
            </Project>
            """);
        await File.WriteAllTextAsync(Path.Join(directory, "Probe.cs"), dependency is null
            ? "public static class LeafProbe { public static bool Ready => true; }"
            : "public static class PackageProbe { public static bool Ready => LeafProbe.Ready; }");
        return directory;
    }

    private static void CopyProject(string source, string destination)
    {
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(source, path);
            if (relativePath.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj")
                || Path.GetExtension(path) is not (".cs" or ".csproj" or ".targets"))
                continue;

            var target = Path.Join(destination, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }
    }

    private static Task<(int ExitCode, string Output)> GetAnalyzerFilesAsync(string root, string project, string outputPath) =>
        RunDotnetAsync(root, "msbuild", project, "-t:GetAnalyzerPackageFiles", $"-p:Configuration={Configuration}",
            "-p:BuildProjectReferences=false", "-p:CopyLocalLockFileAssemblies=true", $"-p:OutputPath={outputPath}{Path.DirectorySeparatorChar}");

}
