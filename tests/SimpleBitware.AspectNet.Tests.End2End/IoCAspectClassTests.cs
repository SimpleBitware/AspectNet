using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Moq;
using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End;

/// <summary>
/// Tests logging from woven benchmark attributes.
/// </summary>
public partial class IoCAspectClassTests
{
    private readonly Mock<ILogger> loggerMock = new();
    private readonly Mock<IServiceProvider> serviceProviderMock = new();
    private readonly ConcurrentQueue<(string Message, IReadOnlyList<KeyValuePair<string, object?>> Properties)> capturedLogs = new();

    private const string BenchmarkModifiedLogPattern =
        @"^SimpleBitware\.AspectNet\.Tests\.Library\.TestClasses\.IoCAspectClass\.MethodAsync run for " +
        @"(?<days>\d{2}):(?<hours>(?:[01]\d|2[0-3])):(?<minutes>[0-5]\d):(?<seconds>[0-5]\d)\.(?<micro>\d{2})$";

    [GeneratedRegex(BenchmarkModifiedLogPattern)]
    private static partial Regex BenchmarkModifiedLogRegex();

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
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
        serviceProviderMock.Object.UseAspectNet();
    }

    [Test]
    public async Task OnExit_Should_LogSpecifiedTimeFormat_When_MethodIsAsync()
    {
        //when
        await IoCAspectClass.MethodAsync(Guid.NewGuid().ToString());

        //then
        Assert.That(capturedLogs.Any(log => BenchmarkModifiedLogRegex().IsMatch(log.Message)), Is.True);
    }

    [Test]
    public void OnExit_Should_LogAllPlaceholders_When_LocalFormatIsSet()
    {
        //when
        IoCAspectClass.MethodWithPattern("{memberName}", null);

        //then
        var (message, properties) = capturedLogs.Single(entry => entry.Message.StartsWith(
            "local SimpleBitware.AspectNet.Tests.Library.TestClasses.IoCAspectClass|", StringComparison.Ordinal));
        Assert.That(message, Does.Match(
            @"^local SimpleBitware\.AspectNet\.Tests\.Library\.TestClasses\.IoCAspectClass\|IoCAspectClass\|MethodWithPattern\|parameter=\{memberName\}\|optional=null\|\d{2}:\d{2}:\d{2}:\d{2}\.\d{6}\|\{unknown\}\|parameter=\{memberName\}$"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(properties.Select(property => property.Key), Is.EqualTo(["classFullName", "className", "memberName", "parameter", "optional", "runTime", "parameter", "{OriginalFormat}"]));
            Assert.That(properties[0].Value, Is.EqualTo(typeof(IoCAspectClass).FullName));
            Assert.That(properties[1].Value, Is.EqualTo(nameof(IoCAspectClass)));
            Assert.That(properties[2].Value, Is.EqualTo(nameof(IoCAspectClass.MethodWithPattern)));
            Assert.That(properties[3].Value, Is.EqualTo("{memberName}"));
            Assert.That(properties[4].Value, Is.Null);
            Assert.That(properties[5].Value, Is.InstanceOf<TimeSpan>());
            Assert.That(properties[6].Value, Is.EqualTo(properties[3].Value));
            Assert.That(properties[7].Value, Is.EqualTo(@"local {classFullName}|{className}|{memberName}|parameter={parameter}|optional={optional}|{runTime:dd\:hh\:mm\:ss\.ffffff}|{{unknown}}|parameter={parameter}"));
        }
    }

    [Test]
    public void Log_Should_Log_Selected_Events_When_Woven_Method_Throws()
    {
        //when
        var exception = Assert.Throws<InvalidOperationException>(() => IoCAspectClass.LoggedFailure(42));

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(exception!.Message, Is.EqualTo("failure"));
            Assert.That(capturedLogs.Count(entry => entry.Message == "failed LoggedFailure parameter=42"), Is.EqualTo(2));
        }
    }
}
