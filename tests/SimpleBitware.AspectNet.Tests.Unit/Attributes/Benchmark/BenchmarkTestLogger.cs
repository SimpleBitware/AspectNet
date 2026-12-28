using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Benchmark;

internal sealed class BenchmarkTestLogger : ILogger<BenchmarkAttribute>, IServiceProvider
{
    public string Message { get; private set; } = string.Empty;
    public IReadOnlyList<KeyValuePair<string, object?>> Properties { get; private set; } = [];
    public object? GetService(Type serviceType) => serviceType == typeof(ILogger<BenchmarkAttribute>) ? this : null;
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Message = formatter(state, exception);
        Properties = (IReadOnlyList<KeyValuePair<string, object?>>)state!;
    }
}
