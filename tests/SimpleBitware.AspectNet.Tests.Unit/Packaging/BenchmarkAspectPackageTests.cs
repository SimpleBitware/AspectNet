namespace SimpleBitware.AspectNet.Tests.Unit.Packaging;

[TestFixture]
public sealed class BenchmarkAspectPackageTests : NonAnalyzerAspectPackageTestsBase
{
    protected override string AspectName => "Benchmark";
    protected override string AttributeName => "Benchmark";
}
