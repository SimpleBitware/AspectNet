using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

/// <summary>
/// This class helps with testing IoC dependant aspects.
/// Benchmark attribute requires ILogger which is injected by the IoC container.
/// When IoC not registered with AspectNet, ILogger is not available and Benchmark attribute will throw an exception.
/// </summary>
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
