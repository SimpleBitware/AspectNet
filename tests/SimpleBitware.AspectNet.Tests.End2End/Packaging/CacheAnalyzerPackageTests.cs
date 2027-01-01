namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests packaging and consumption of the cache analyzer.
/// </summary>
[TestFixture]
public sealed class CacheAnalyzerPackageTests : AnalyzerPackageTestsBase
{
    protected override string AspectName => "Cache";
    protected override string InvalidMember => """[Cache(Duration = "00:00:00")] public int Value() => 1;""";
    protected override string DiagnosticId => "SBAN015";
}
