using SimpleBitware.AspectNet.Aspects;
using SimpleBitware.AspectNet.Aspects.Logging.Runtime;

namespace SimpleBitware.AspectNet.Tests.Library.TestClasses;

public static class IoCAspectClass
{
    [Benchmark(Format = "{classFullName}.{memberName} run for {runTime:dd:hh:mm:ss.ff}")]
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

    [Benchmark(Format = "local {classFullName}|{className}|{memberName}|{parameter}|{optional}|{runTime}|{unknown}|{parameter}")]
    public static string MethodWithPattern(string parameter, string? optional)
    {
        return parameter;
    }

    [Log(Events = LogEvents.OnException | LogEvents.OnExit, Format = "failed {memberName} {parameter}")]
    public static void LoggedFailure(int parameter)
    {
        throw new InvalidOperationException("failure");
    }

    [Log(Events = LogEvents.OnEntry | LogEvents.OnExit, Format = "async {memberName} {parameter}")]
    public static async Task<int> LoggedAsync(int parameter)
    {
        await Task.Yield();
        return parameter;
    }
}
