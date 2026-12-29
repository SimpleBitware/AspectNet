using SimpleBitware.AspectNet.Tests.End2End.Helpers;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;

namespace SimpleBitware.AspectNet.Tests.End2End.Attributes;

/// <summary>
/// Tests logging from woven log attributes.
/// </summary>
public class LogAttributeTests
{
    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        AspectTestContext.Initialize();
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
            Assert.That(AspectTestContext.CapturedLogs.Count(entry => entry.Message == "failed LoggedFailure parameter=42"), Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Log_Should_Log_Selected_Events_When_Woven_Method_Is_Async()
    {
        //when
        var result = await IoCAspectClass.LoggedAsync(42);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.EqualTo(42));
            Assert.That(AspectTestContext.CapturedLogs.Count(entry => entry.Message == "async LoggedAsync parameter=42"), Is.EqualTo(2));
        }
    }
}
