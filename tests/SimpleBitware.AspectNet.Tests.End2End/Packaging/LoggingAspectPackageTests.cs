namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests the logging aspect package.
/// </summary>
[TestFixture]
public sealed class LoggingAspectPackageTests : NonAnalyzerAspectPackageTestsBase
{
    protected override string AspectName => "Logging";
    protected override string AttributeName => "Log";
}
