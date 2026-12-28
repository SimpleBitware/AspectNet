using Microsoft.Extensions.Logging;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Logging;

internal sealed class LogTestLogger : ILogger<LogAttributeTests>, IServiceProvider, IDisposable
{
    private readonly ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
    private readonly ILogger logger;

    public LogTestLogger()
    {
        logger = loggerFactory.CreateLogger<LogAttributeTests>();
    }

    public List<(LogLevel Level, string Message, Exception? Exception, IReadOnlyList<KeyValuePair<string, object?>> Properties)> Entries { get; } = [];
    public Type? RequestedServiceType { get; private set; }

    public object? GetService(Type serviceType)
    {
        RequestedServiceType = serviceType;
        return serviceType == typeof(ILogger<LogAttributeTests>) ? this : null;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        Entries.Add((logLevel, message, exception, (IReadOnlyList<KeyValuePair<string, object?>>)state!));
        logger.Log(logLevel, eventId, state, exception, formatter);
    }

    public void Dispose() => loggerFactory.Dispose();
}
