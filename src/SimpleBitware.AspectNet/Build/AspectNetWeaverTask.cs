using Microsoft.Build.Framework;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Debugging;
using SimpleBitware.AspectNet.Extensions;
using SimpleBitware.AspectNet.Cecil.Runtime;
using SimpleBitware.AspectNet.Helpers;

namespace SimpleBitware.AspectNet.Build;

/// <summary>
/// MSBuild task for weaving AspectNet aspects into assemblies.
/// </summary>
/// <remarks>This task applies aspect transformations to the target assembly during the build process.</remarks>
public class AspectNetWeaverTask : Microsoft.Build.Utilities.Task
{
    private TaskLogger? logger;
    private readonly CecilWeaver cecilWeaver = new();
    private LogLevel logLevel = Microsoft.Extensions.Logging.LogLevel.Error;

    /// <summary>
    /// Gets or sets the path to the assembly to be woven.
    /// </summary>
    [Required]
    public required string AssemblyPath { get; set; }

    /// <summary>
    /// Gets or sets the array of reference assemblies needed for weaving.
    /// </summary>
    [Required]
    public required ITaskItem[] References { get; set; }

    /// <summary>
    /// Gets or sets the logging level for diagnostic output.
    /// </summary>
    /// <remarks>Valid values are Debug, Information, Warning, Error, and None. Invalid values are ignored.</remarks>
    /// <value>Defaults to <see cref="Microsoft.Extensions.Logging.LogLevel.Error"/>.</value>
    public string? LogLevel
    {
        get => logLevel.ToString();
        set
        {
            if (!string.IsNullOrWhiteSpace(value) && Enum.TryParse<LogLevel>(value, ignoreCase: true, out var parsed))
                logLevel = parsed;
        }
    }

    /// <summary>
    /// Executes the weaving task on the specified assembly.
    /// </summary>
    /// <returns>true if weaving completed successfully; false if an error occurred.</returns>
    public override bool Execute()
    {
        logger = new TaskLogger(Log, logLevel);

        try
        {
            if (string.IsNullOrWhiteSpace(AssemblyPath))
                throw new ArgumentNullException(nameof(AssemblyPath));

            if (!File.Exists(AssemblyPath))
                throw new FileNotFoundException($"File not found: {AssemblyPath}", AssemblyPath);

            logger.LogInformation("Starting to weave assembly {0}", AssemblyPath);

            var targetAssemblyDirectory = FileHelper.GetTargetAssemblyDirectory(AssemblyPath);
            var taskDllDirectory = Path.GetDirectoryName(GetType().Assembly.Location) ?? throw new DirectoryNotFoundException($"{GetType().Name} location not found.");
            string[] dllSearchDirectories = [taskDllDirectory, targetAssemblyDirectory];
            var pdbFilePath = FileHelper.GetPdbFilePath(AssemblyPath);
            var references = GetReferences();
            var generateDebugFiles = logLevel == Microsoft.Extensions.Logging.LogLevel.Trace;

            logger.LogDebug("Searching dlls in {0} folders", string.Join(",", dllSearchDirectories));
            var result = cecilWeaver.ProcessAssembly(dllSearchDirectories, references, AssemblyPath, pdbFilePath, generateDebugFiles);

            logger.Log(result);
            logger.LogInformation("Weaving completed.");
            return true;
        }
        catch (Exception ex)
        {
            logger.LogErrorFromException(ex);
            logger.LogError("An error occurred while weaving assembly {0}", AssemblyPath);
            return false;
        }
    }

    private string[] GetReferences()
    {
        var references = References
            .Select(x => x.ItemSpec)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .ToArray();

        logger?.LogInformation("Using {0} external assemblies.", references.Length);
        foreach (var reference in references)
            logger?.LogDebug("External assembly: {0}", reference);

        return references;
    }
}
