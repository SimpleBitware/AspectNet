using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection;
using SimpleBitware.AspectNet.Aspects;
using SimpleBitware.AspectNet.Aspects.Logging;
using SimpleBitware.AspectNet.Aspects.Logging.Runtime;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Aspects.Logging;

/// <summary>
/// Tests lifecycle logging, configuration and message formatting.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class LogAttributeTests
{
    private readonly Mock<ILogger<LogAttributeTests>> logger = new();
    private readonly Mock<IServiceProvider> serviceProvider = new();
    private readonly List<(LogLevel Level, string Message, Exception? Exception, IReadOnlyList<KeyValuePair<string, object?>> Properties)> entries = [];
    private IServiceScope? scope;

    public LogAttributeTests()
    {
        logger.Setup(x => x.Log(
                It.IsAny<LogLevel>(),
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception, string>>()!))
            .Callback((LogLevel level, EventId eventId, object state, Exception? exception, Delegate formatter) =>
                entries.Add((level, (string)formatter.DynamicInvoke(state, exception)!, exception,
                    (IReadOnlyList<KeyValuePair<string, object?>>)state)));
        serviceProvider.Setup(provider => provider.GetService(typeof(ILogger<LogAttributeTests>)))
            .Returns(logger.Object);
    }

    [SetUp]
    public void SetUp()
    {
        var scopeMock = new Mock<IServiceScope>();
        scopeMock.SetupGet(candidate => candidate.ServiceProvider).Returns(serviceProvider.Object);
        scope = scopeMock.Object.UseWithAspectNet();
    }

    [TearDown]
    public void TearDown() => scope?.Dispose();

    [Test]
    public void Lifecycle_Should_Use_Global_Settings_And_Local_Overrides_When_Configured()
    {
        //given
        var oldFormat = LogDefaults.Format;
        var oldEvents = LogDefaults.Events;
        try
        {
            var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>();
            var attribute = new LogAttribute();

            //when
            attribute.OnEntry(context);
            attribute.OnException(context);
            attribute.OnExit(context);
            LogDefaults.Format = "global {memberName}";
            LogDefaults.Events = LogEvents.OnExit;
            attribute.OnEntry(context);
            attribute.OnExit(context);
            attribute.Format = string.Empty;
            attribute.Events = LogEvents.OnEntry;
            attribute.OnExit(context);
            attribute.OnEntry(context);
            LogDefaults.Format = "changed";
            LogDefaults.Events = LogEvents.None;
            attribute.OnEntry(context);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(oldEvents, Is.EqualTo(LogEvents.OnEntry | LogEvents.OnSuccess | LogEvents.OnException | LogEvents.OnExit));
                Assert.That(entries.Select(entry => entry.Message),
                    Is.EqualTo([
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        "global Method", "", ""
                    ]));
                Assert.That(attribute.Events, Is.EqualTo(LogEvents.OnEntry));
                serviceProvider.Verify(provider => provider.GetService(typeof(ILogger<LogAttributeTests>)), Times.AtLeastOnce);
                Assert.Throws<ArgumentNullException>(() => LogDefaults.Format = null!);
            }
        }
        finally
        {
            LogDefaults.Format = oldFormat;
            LogDefaults.Events = oldEvents;
        }
    }

    [Test]
    public void Lifecycle_Should_Log_Selected_Events_And_Exception_When_Enabled()
    {
        //given
        var attribute = new LogAttribute { Format = "message", Events = LogEvents.OnEntry | LogEvents.OnException | LogEvents.OnExit };
        var exception = new InvalidOperationException("failure");
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>();
        context.Exception = exception;

        //when
        attribute.OnEntry(context);
        attribute.OnException(context);
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(entries.Select(entry => entry.Level), Is.EqualTo([LogLevel.Information, LogLevel.Error, LogLevel.Information]));
            Assert.That(entries.Select(entry => entry.Exception), Is.EqualTo(new Exception?[] { null, exception, null }));
            serviceProvider.Verify(provider => provider.GetService(typeof(ILogger<LogAttributeTests>)), Times.Exactly(3));
        }
    }

    [Test]
    public void Lifecycle_Should_Log_Only_Exception_When_OnException_Is_Selected()
    {
        //given
        var attribute = new LogAttribute { Format = "message", Events = LogEvents.OnException };
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>();

        //when
        attribute.OnEntry(context);
        attribute.OnSuccess(context);
        attribute.OnException(context);
        attribute.OnExit(context);

        //then
        Assert.That(entries.Select(entry => entry.Level), Is.EqualTo([LogLevel.Error]));
    }

    [Test]
    public void Lifecycle_Should_Not_Resolve_Logger_When_Events_Are_Disabled()
    {
        //given
        var attribute = new LogAttribute { Format = "message", Events = LogEvents.None };
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>();

        //when
        attribute.OnEntry(context);
        attribute.OnException(context);
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(entries, Is.Empty);
            serviceProvider.Verify(provider => provider.GetService(It.IsAny<Type>()), Times.Never);
        }
    }

    [Test]
    public void OnEntry_Should_Format_Selected_Placeholders_When_Parameters_Are_Present()
    {
        //given
        var attribute = new LogAttribute
        {
            Events = LogEvents.OnEntry,
            Format = "{classFullName}|{className}|{memberName}|{count}|{optional}|{Count}|{unknown}|{runTime}|count={count}"
        };
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>();
        context.Parameters.Add("count", new AspectNetParameterInfo(typeof(int), 42));
        context.Parameters.Add("optional", new AspectNetParameterInfo(typeof(string)));
        context.Parameters.Add("className", new AspectNetParameterInfo(typeof(string), "ignored"));

        //when
        attribute.OnEntry(context);

        //then
        var entry = entries.Single();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.Message, Is.EqualTo($"{typeof(LogAttributeTests).FullName}|LogAttributeTests|Method|42|null|{{Count}}|{{unknown}}|{{runTime}}|count=42"));
            Assert.That(entry.Properties.Select(property => property.Key),
                Is.EqualTo(["classFullName", "className", "memberName", "count", "optional", "count", "{OriginalFormat}"]));
            Assert.That(entry.Properties[3].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(entry.Properties[4].Value, Is.Null);
            Assert.That(entry.Properties[6].Value, Is.EqualTo("{classFullName}|{className}|{memberName}|{count}|{optional}|{{Count}}|{{unknown}}|{{runTime}}|count={count}"));
        }
    }

    [Test]
    public void OnEntry_Should_Throw_When_Decorated_Class_Logger_Is_Unavailable()
    {
        //given
        var attribute = new LogAttribute { Events = LogEvents.OnEntry, Format = "message" };
        var context = AspectNetAttributeContextFactory.CreateContext<string>();

        //when
        var exception = Assert.Throws<InvalidOperationException>(() => attribute.OnEntry(context));

        //then
        Assert.That(exception!.Message, Does.Contain(nameof(LogAttribute)));
    }
}
