namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests the benchmark aspect package.
/// </summary>
[TestFixture]
public sealed class BenchmarkAspectPackageTests : NonAnalyzerAspectPackageTestsBase
{
    protected override string AspectName => "Benchmark";
    protected override string AttributeName => "Benchmark";
}
