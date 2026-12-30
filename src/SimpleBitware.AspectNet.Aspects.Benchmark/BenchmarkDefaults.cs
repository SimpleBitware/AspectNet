namespace SimpleBitware.AspectNet.Aspects.Benchmark;

/// <summary>
/// Provides default settings for Benchmark aspect.
/// </summary>
public static class BenchmarkDefaults
{
    private const string DefaultLogFormat = "{classFullName}.{memberName} run for {runTime}";

    /// <summary>
    /// Gets or sets the default benchmark log pattern.
    /// </summary>
    /// <value>Defaults to <c>{classFullName}.{memberName} run for {runTime}</c>.</value>
    /// <exception cref="ArgumentNullException">The value is <see langword="null"/>.</exception>
    public static string Format
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultLogFormat;
}
