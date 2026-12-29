namespace SimpleBitware.AspectNet.Tests.Unit.Packaging;

[TestFixture]
public sealed class LoggingAspectPackageTests : NonAnalyzerAspectPackageTestsBase
{
    protected override string AspectName => "Logging";
    protected override string AttributeName => "Log";
}
