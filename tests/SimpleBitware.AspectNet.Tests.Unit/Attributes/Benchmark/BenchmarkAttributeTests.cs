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
    public void OnExit_Should_Log_All_Placeholders_When_Local_Format_Is_Set()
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
                @"local {classFullName}|{className}|{memberName}|{parameter}|{optional}|{runTime:dd\:hh\:mm\:ss\.ffffff}|{{unknown}}|{parameter}"));
            Assert.That(logger.Message, Is.EqualTo(
                $"local {typeof(BenchmarkAttributeTests).FullName}|{nameof(BenchmarkAttributeTests)}|Method|{{memberName}}|null|{runtime}|{{unknown}}|{{memberName}}"));
        }
    }

    [Test]
    public void OnExit_Should_Use_Empty_Local_Format_When_Set()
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
    public void OnExit_Should_Preserve_Parameter_Placeholder_When_Member_Has_No_Parameters()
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
    public void OnExit_Should_Preserve_Parameter_Types_When_Logging_Parameters()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "arguments: count={count}, {enabled}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        context.Parameters.Add("count", new AspectNetParameterInfo(typeof(int), 42));
        context.Parameters.Add("enabled", new AspectNetParameterInfo(typeof(bool), true));
        attribute.OnEntry(context);

        //when
        attribute.OnExit(context);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(logger.Message, Is.EqualTo("arguments: count=42, True"));
            Assert.That(logger.Properties[0].Key, Is.EqualTo("count"));
            Assert.That(logger.Properties[0].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[1].Key, Is.EqualTo("enabled"));
            Assert.That(logger.Properties[1].Value, Is.EqualTo(true).And.TypeOf<bool>());
            Assert.That(logger.Properties[2].Value, Is.EqualTo("arguments: count={count}, {enabled}"));
        }
    }

    [Test]
    public void OnExit_Should_Log_Only_Selected_Parameters_When_Format_Contains_Their_Names()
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
            Assert.That(logger.Message, Is.EqualTo("42|{missing}|{Selected}|value|42"));
            Assert.That(logger.Properties.Select(property => property.Key), Is.EqualTo(["selected", "parameters", "selected", "{OriginalFormat}"]));
            Assert.That(logger.Properties[0].Value, Is.EqualTo(42).And.TypeOf<int>());
            Assert.That(logger.Properties[1].Value, Is.EqualTo("value"));
            Assert.That(logger.Properties[3].Value, Is.EqualTo("{selected}|{{missing}}|{{Selected}}|{parameters}|{selected}"));
        }
    }

    [Test]
    public void OnExit_Should_Use_Built_In_Placeholders_When_Parameter_Names_Conflict()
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
    public void OnExit_Should_Render_Time_Span_Using_Inline_Format_When_Format_Is_Specified(string format, string timeFormat)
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
    public void OnExit_Should_Use_Each_TimeFormat_When_Runtime_Placeholder_Is_Repeated()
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
    public void OnExit_Should_Preserve_Literal_Braces_When_Format_Contains_Unknown_Or_Unmatched_Placeholders()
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
    public void OnExit_Should_Throw_Format_Exception_When_Runtime_Format_Is_Invalid()
    {
        //given
        var attribute = new BenchmarkAttribute { Format = "{runTime:invalid}" };
        var context = AspectNetAttributeContextFactory.CreateContext<BenchmarkAttributeTests>(logger);
        attribute.OnEntry(context);

        //then
        Assert.Throws<FormatException>(() => attribute.OnExit(context));
    }
}
