using Microsoft.Extensions.Logging;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Benchmark;

internal sealed class BenchmarkTestLogger : ILogger<BenchmarkAttributeTests>, IServiceProvider, IDisposable
{
    private readonly ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
    private readonly ILogger logger;

    public BenchmarkTestLogger()
    {
        logger = loggerFactory.CreateLogger<BenchmarkAttributeTests>();
    }

    public string Message { get; private set; } = string.Empty;
    public IReadOnlyList<KeyValuePair<string, object?>> Properties { get; private set; } = [];
    public object? RequestedServiceType { get; private set; }
    public object? GetService(Type serviceType)
    {
        RequestedServiceType = serviceType;
        return serviceType == typeof(ILogger<BenchmarkAttributeTests>) ? this : null;
    }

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
        logger.Log(logLevel, eventId, state, exception, formatter);
    }

    public void Dispose() => loggerFactory.Dispose();
}
