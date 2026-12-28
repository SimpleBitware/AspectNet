using System.Globalization;
using Microsoft.Extensions.Logging;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Attributes.Logging;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Benchmark;

/// <summary>
/// Tests benchmark log formatting and structured properties.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class BenchmarkAttributeTests
{
    private readonly BenchmarkTestLogger logger = new();

    [TearDown]
    public void TearDown() => logger.Dispose();

    [Test]
    public void OnEntry_Should_Log_Parameter_Value_When_Parameter_Is_Named_RunTime()
    {
        //given
        var attribute = new LogAttribute { Events = LogEvents.OnEntry, Format = "{runTime}|{runTime:ss}|{runTime}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        context.Parameters.Add("runTime", new AspectNetParameterInfo(typeof(int), 42));

        //when
        attribute.OnEntry(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("runTime=42|{runTime:ss}|runTime=42"));
            Assert.That(logger.Properties.Select(property => property.Key), Is.EqualTo(["runTime", "runTime", "{OriginalFormat}"]));
            Assert.That(logger.Properties[0].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[1].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[2].Value, Is.EqualTo("runTime={runTime}|{{runTime:ss}}|runTime={runTime}"));
        }
    }
    
    [Test]
    public void OnExit_Should_LogAllPlaceholders_When_LocalFormatIsSet()
    {
        //given
        var attribute = new BenchmarkAttribute
        {
            Format = "local {classFullName}|{className}|{memberName}|{parameter}|{optional}|{runTime}|{unknown}|{parameter}"
        };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        context.Parameters.Add("parameter", new AspectNetParameterInfo(typeof(string), "{memberName}"));
        context.Parameters.Add("optional", new AspectNetParameterInfo(typeof(string)));
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        var properties = logger.Properties;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(properties.Select(property => property.Key),
                Is.EqualTo(["classFullName", "className", "memberName", "parameter", "optional", "runTime", "parameter", "{OriginalFormat}"]));
            Assert.That(properties[0].Value, Is.EqualTo(typeof(BenchmarkAttributeTests).FullName));
            Assert.That(properties[1].Value, Is.EqualTo(nameof(BenchmarkAttributeTests)));
            Assert.That(properties[2].Value, Is.EqualTo("Method"));
            Assert.That(properties[3].Value, Is.EqualTo("{memberName}"));
            Assert.That(properties[4].Value, Is.Null);
            Assert.That(properties[5].Value, Is.InstanceOf<TimeSpan>());
            Assert.That(logger.RequestedServiceType, Is.EqualTo(typeof(ILogger<BenchmarkAttributeTests>)));
        }

        var elapsed = (TimeSpan)properties[5].Value!;
        var runtime = elapsed.ToString(@"dd\:hh\:mm\:ss\.ffffff", CultureInfo.InvariantCulture);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(properties[6].Value, Is.EqualTo(properties[3].Value));
            Assert.That(properties[7].Value, Is.EqualTo(
                @"local {classFullName}|{className}|{memberName}|parameter={parameter}|optional={optional}|{runTime:dd\:hh\:mm\:ss\.ffffff}|{{unknown}}|parameter={parameter}"));
            Assert.That(logger.Message, Is.EqualTo(
                $"local {typeof(BenchmarkAttributeTests).FullName}|{nameof(BenchmarkAttributeTests)}|Method|parameter={{memberName}}|optional=null|{runtime}|{{unknown}}|parameter={{memberName}}"));
        }
    }

    [Test]
    public void OnExit_Should_UseEmptyLocalFormat_When_Set()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = string.Empty };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        Assert.That(logger.Message, Is.Empty);
    }

    [Test]
    public void OnExit_Should_PreserveParameterPlaceholder_When_MemberHasNoParameters()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "no parameters: {parameters}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("no parameters: {parameters}"));
            Assert.That(logger.Properties.Single().Value, Is.EqualTo("no parameters: {{parameters}}"));
        }
    }

    [Test]
    public void OnExit_Should_PreserveParameterTypes_When_LoggingParameters()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "arguments: {count}, {enabled}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        context.Parameters.Add("count", new AspectNetParameterInfo(typeof(int), 42));
        context.Parameters.Add("enabled", new AspectNetParameterInfo(typeof(bool), true));
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("arguments: count=42, enabled=True"));
            Assert.That(logger.Properties[0].Key, Is.EqualTo("count"));
            Assert.That(logger.Properties[0].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[1].Key, Is.EqualTo("enabled"));
            Assert.That(logger.Properties[1].Value, Is.EqualTo(true).And.TypeOf<bool>());
            Assert.That(logger.Properties[2].Value, Is.EqualTo("arguments: count={count}, enabled={enabled}"));
        }
    }

    [Test]
    public void OnExit_Should_LogOnlySelectedParameters_When_FormatContainsTheirNames()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "{selected}|{missing}|{Selected}|{parameters}|{selected}" };
        var context = new AspectNetAttributeContext
        {
            ClassType = typeof(BenchmarkAttributeTests),
            MemberName = "Method",
            ServiceProvider = logger,
            Parameters = new Dictionary<string, AspectNetParameterInfo>(StringComparer.OrdinalIgnoreCase)
            {
                { "selected", new AspectNetParameterInfo(typeof(int), 42) },
                { "secret", new AspectNetParameterInfo(typeof(string), "not logged") },
                { "parameters", new AspectNetParameterInfo(typeof(string), "value") }
            }
        };
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("selected=42|{missing}|{Selected}|parameters=value|selected=42"));
            Assert.That(logger.Properties.Select(property => property.Key), Is.EqualTo(["selected", "parameters", "selected", "{OriginalFormat}"]));
            Assert.That(logger.Properties[0].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[1].Value, Is.EqualTo("value"));
            Assert.That(logger.Properties[3].Value, Is.EqualTo("selected={selected}|{{missing}}|{{Selected}}|parameters={parameters}|selected={selected}"));
        }
    }

    [Test]
    public void OnExit_Should_UseBuiltInPlaceholders_When_ParameterNamesConflict()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "{classFullName}|{className}|{memberName}|{runTime}|{runTime:ss}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        foreach (var name in new[] { "classFullName", "className", "memberName", "runTime" })
            context.Parameters.Add(name, new AspectNetParameterInfo(typeof(string), "parameter value"));
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        var properties = logger.Properties;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(properties.Select(property => property.Key), Is.EqualTo(["classFullName", "className", "memberName", "runTime", "runTime", "{OriginalFormat}"]));
            Assert.That(properties[0].Value, Is.EqualTo(typeof(BenchmarkAttributeTests).FullName));
            Assert.That(properties[1].Value, Is.EqualTo(nameof(BenchmarkAttributeTests)));
            Assert.That(properties[2].Value, Is.EqualTo("Method"));
            Assert.That(properties[3].Value, Is.InstanceOf<TimeSpan>());
            Assert.That(properties[4].Value, Is.InstanceOf<TimeSpan>());
            Assert.That(logger.Message, Does.Not.Contain("parameter value"));
        }
    }

    [TestCase("d", "%d")]
    [TestCase("f", "%f")]
    [TestCase("s", "%s")]
    [TestCase("g", "g")]
    [TestCase("dd:hh", @"dd\:hh")]
    [TestCase("mm:ss:ffffff", @"mm\:ss\:ffffff")]
    [TestCase(@"mm\:ss\.fff", @"mm\:ss\.fff")]
    [TestCase("mm':'ss'.'fff", "mm':'ss'.'fff")]
    public void OnExit_Should_RenderTimeSpanUsingInlineFormat_When_FormatIsSpecified(string format, string timeFormat)
    {
        //given
        var attribute = new BenchmarkAttribute { Format = $"elapsed {{runTime:{format}}}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        var properties = logger.Properties;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(properties[0].Key, Is.EqualTo("runTime"));
            Assert.That(properties[0].Value, Is.InstanceOf<TimeSpan>());
        }

        var elapsed = (TimeSpan)properties[0].Value!;
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo($"elapsed {elapsed.ToString(timeFormat, CultureInfo.InvariantCulture)}"));
            Assert.That(properties[1].Value, Is.EqualTo($"elapsed {{runTime:{timeFormat}}}"));
        }
    }

    [Test]
    public void OnExit_Should_UseEachTimeFormat_When_RuntimePlaceholderIsRepeated()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = @"{runTime:dd:hh:mm:ss.ffffff}|{runTime:dd\:hh\:mm\:ss\.ffffff}|{runTime}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        var elapsed = (TimeSpan)logger.Properties[0].Value!;
        var runtime = elapsed.ToString(@"dd\:hh\:mm\:ss\.ffffff", CultureInfo.InvariantCulture);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo($"{runtime}|{runtime}|{runtime}"));
            Assert.That(logger.Properties.Take(3).Select(property => property.Value), Is.EqualTo(new object[] { elapsed, elapsed, elapsed }));
        }
    }

    [Test]
    public void OnExit_Should_PreserveLiteralBraces_When_FormatContainsUnknownOrUnmatchedPlaceholders()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "{memberName} {unknown} {unfinished" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("Method {unknown} {unfinished"));
            Assert.That(logger.Properties.Select(property => property.Key), Is.EqualTo(["memberName", "{OriginalFormat}"]));
            Assert.That(logger.Properties[1].Value, Is.EqualTo("{memberName} {{unknown}} {{unfinished"));
        }
    }

    [Test]
    public void OnExit_Should_ThrowFormatException_When_RuntimeFormatIsInvalid()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "{runTime:invalid}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //then
        Assert.Throws<FormatException>(() => attribute.OnExit(context));
    }
}
