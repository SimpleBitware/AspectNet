using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Helpers;

internal static class AspectTestContext
{
    private static readonly ConcurrentQueue<(string Message, IReadOnlyList<KeyValuePair<string, object?>> Properties)> capturedLogs = new();

    static AspectTestContext()
    {
        var loggerMock = new Mock<ILogger>();
        var serviceProviderMock = new Mock<IServiceProvider>();

        loggerMock
            .Setup(x => x.Log(
                It.IsAny<LogLevel>(),
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()!))
            .Callback((LogLevel level, EventId eventId, object state, Exception ex, Delegate formatter) =>
            {
                var properties = (IReadOnlyList<KeyValuePair<string, object?>>)state;
                var message = (string)formatter.DynamicInvoke(state, ex)!;
                capturedLogs.Enqueue((message, properties));
                using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
                var consoleLogger = loggerFactory.CreateLogger(typeof(IoCAspectClass).FullName!);
                consoleLogger.Log(level, eventId, state, ex, (value, exception) =>
                    (string)formatter.DynamicInvoke(value, exception)!);
            });

        serviceProviderMock.Setup(provider => provider.GetService(
                typeof(ILogger<>).MakeGenericType(typeof(IoCAspectClass))))
            .Returns(loggerMock.Object);
        serviceProviderMock.Setup(provider => provider.GetService(typeof(IDistributedCache)))
            .Returns(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
        serviceProviderMock.Object.UseAspectNet();
    }

    public static ConcurrentQueue<(string Message, IReadOnlyList<KeyValuePair<string, object?>> Properties)> CapturedLogs => capturedLogs;

    public static void Initialize() { }
}
