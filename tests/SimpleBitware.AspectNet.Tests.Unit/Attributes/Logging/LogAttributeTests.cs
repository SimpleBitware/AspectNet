using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Attributes.Logging;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Logging;

/// <summary>
/// Tests lifecycle logging, configuration and message formatting.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class LogAttributeTests
{
    private readonly LogTestLogger logger = new();

    [TearDown]
    public void TearDown() => logger.Dispose();

    [Test]
    public void Lifecycle_Should_Use_Global_Settings_And_Local_Overrides_When_Configured()
    {
        //given
        var oldFormat = LogAttribute.DefaultFormat;
        var oldEvents = LogAttribute.DefaultEvents;
        try
        {
            var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>(logger);
            var attribute = new LogAttribute();

            //when
            attribute.OnEntry(context);
            attribute.OnException(context);
            attribute.OnExit(context);
            LogAttribute.DefaultFormat = "global {memberName}";
            LogAttribute.DefaultEvents = LogEvents.OnExit;
            attribute.OnEntry(context);
            attribute.OnExit(context);
            attribute.Format = string.Empty;
            attribute.Events = LogEvents.OnEntry;
            attribute.OnExit(context);
            attribute.OnEntry(context);
            LogAttribute.DefaultFormat = "changed";
            LogAttribute.DefaultEvents = LogEvents.None;
            attribute.OnEntry(context);

            //then
            using (Assert.EnterMultipleScope())
            {
                Assert.That(oldEvents, Is.EqualTo(LogEvents.OnEntry | LogEvents.OnException | LogEvents.OnExit));
                Assert.That(logger.Entries.Select(entry => entry.Message),
                    Is.EqualTo([
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        $"{typeof(LogAttributeTests).FullName}.Method executed",
                        "global Method", "", ""
                    ]));
                Assert.That(attribute.Events, Is.EqualTo(LogEvents.OnEntry));
                Assert.That(logger.RequestedServiceType, Is.EqualTo(typeof(ILogger<LogAttributeTests>)));
                Assert.Throws<ArgumentNullException>(() => LogAttribute.DefaultFormat = null!);
            }
        }
        finally
        {
            LogAttribute.DefaultFormat = oldFormat;
            LogAttribute.DefaultEvents = oldEvents;
        }
    }

    [Test]
    public void Lifecycle_Should_Log_Selected_Events_And_Exception_When_Enabled()
    {
        //given
        var attribute = new LogAttribute { Format = "message", Events = LogEvents.OnEntry | LogEvents.OnException | LogEvents.OnExit };
        var exception = new InvalidOperationException("failure");
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>(logger);
        context.Exception = exception;

        //when
        attribute.OnEntry(context);
        attribute.OnException(context);
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Entries.Select(entry => entry.Level), Is.EqualTo([LogLevel.Information, LogLevel.Error, LogLevel.Information]));
            Assert.That(logger.Entries.Select(entry => entry.Exception), Is.EqualTo(new Exception?[] { null, exception, null }));
        }
    }

    [Test]
    public void Lifecycle_Should_Not_Resolve_Logger_When_Events_Are_Disabled()
    {
        //given
        var attribute = new LogAttribute { Format = "message", Events = LogEvents.None };
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>(logger);

        //when
        attribute.OnEntry(context);
        attribute.OnException(context);
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Entries, Is.Empty);
            Assert.That(logger.RequestedServiceType, Is.Null);
        }
    }

    [Test]
    public void OnEntry_Should_Format_Selected_Placeholders_When_Parameters_Are_Present()
    {
        //given
        var attribute = new LogAttribute
        {
            Events = LogEvents.OnEntry,
            Format = "{classFullName}|{className}|{memberName}|{count}|{optional}|{Count}|{unknown}|{runTime}|{count}"
        };
        var context = AspectNetAttributeContextFactory.CreateContext<LogAttributeTests>(logger);
        context.Parameters.Add("count", new AspectNetParameterInfo(typeof(int), 42));
        context.Parameters.Add("optional", new AspectNetParameterInfo(typeof(string)));
        context.Parameters.Add("className", new AspectNetParameterInfo(typeof(string), "ignored"));

        //when
        attribute.OnEntry(context);

        //then
        var entry = logger.Entries.Single();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(entry.Message, Is.EqualTo($"{typeof(LogAttributeTests).FullName}|LogAttributeTests|Method|count=42|optional=null|{{Count}}|{{unknown}}|{{runTime}}|count=42"));
            Assert.That(entry.Properties.Select(property => property.Key),
                Is.EqualTo(["classFullName", "className", "memberName", "count", "optional", "count", "{OriginalFormat}"]));
            Assert.That(entry.Properties[3].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(entry.Properties[4].Value, Is.Null);
            Assert.That(entry.Properties[6].Value, Is.EqualTo("{classFullName}|{className}|{memberName}|count={count}|optional={optional}|{{Count}}|{{unknown}}|{{runTime}}|count={count}"));
        }
    }

    [Test]
    public void OnEntry_Should_Throw_When_Decorated_Class_Logger_Is_Unavailable()
    {
        //given
        var attribute = new LogAttribute { Events = LogEvents.OnEntry, Format = "message" };
        var context = new AspectNetAttributeContext { ClassType = typeof(string), MemberName = "Method", ServiceProvider = logger };

        //when
        var exception = Assert.Throws<InvalidOperationException>(() => attribute.OnEntry(context));

        //then
        Assert.That(exception!.Message, Does.Contain(nameof(LogAttribute)));
    }
}
