namespace SimpleBitware.AspectNet.Tests.Unit.Packaging;

[TestFixture]
public sealed class DistributedCacheAnalyzerPackageTests : AnalyzerPackageTestsBase
{
    protected override string AspectName => "DistributedCache";
    protected override string InvalidMember => """[DistributedCache(Duration = "00:00:00")] public int Value() => 1;""";
    protected override string DiagnosticId => "SBAN055";
}
