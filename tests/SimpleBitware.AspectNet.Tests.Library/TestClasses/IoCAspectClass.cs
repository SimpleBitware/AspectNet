using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

/// <summary>
/// Provides methods for testing aspects that depend on dependency injection.
/// </summary>
/// <remarks>The benchmark aspect requires an <see cref="Microsoft.Extensions.Logging.ILogger{TCategoryName}"/> service from the configured container.</remarks>
public static class IoCAspectClass
{
    [Benchmark(Format = @"dd\:hh\:mm\:ss\.ff")]
    public static async Task<string> MethodAsync(string parameter)
    {
        await Task.Delay(100);
        return parameter;
    }
    
    [Benchmark]
    public static string Method(string parameter)
    {
        return parameter;
    }
}
