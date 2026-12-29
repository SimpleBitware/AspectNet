using System.Text.RegularExpressions;
using SimpleBitware.AspectNet.Tests.End2End.Helpers;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

/// <summary>
/// Tests logging from woven benchmark attributes.
/// </summary>
public partial class BenchmarkAttributeTests
{
    private const string BenchmarkModifiedLogPattern =
        @"^SimpleBitware\.AspectNet\.Tests\.Library\.TestClasses\.IoCAspectClass\.MethodAsync run for " +
        @"(?<days>\d{2}):(?<hours>(?:[01]\d|2[0-3])):(?<minutes>[0-5]\d):(?<seconds>[0-5]\d)\.(?<micro>\d{2})$";

    [GeneratedRegex(BenchmarkModifiedLogPattern)]
    private static partial Regex BenchmarkModifiedLogRegex();

    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        AspectTestContext.Initialize();
    }

    [Test]
    public async Task OnExit_Should_LogSpecifiedTimeFormat_When_MethodIsAsync()
    {
        //when
        await IoCAspectClass.MethodAsync(Guid.NewGuid().ToString());

        //then
        Assert.That(AspectTestContext.CapturedLogs.Any(log => BenchmarkModifiedLogRegex().IsMatch(log.Message)), Is.True);
    }

    [Test]
    public void OnExit_Should_LogAllPlaceholders_When_LocalFormatIsSet()
    {
        //when
        IoCAspectClass.MethodWithPattern("{memberName}", null);

        //then
        var (message, properties) = AspectTestContext.CapturedLogs.Single(entry => entry.Message.StartsWith(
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
}
