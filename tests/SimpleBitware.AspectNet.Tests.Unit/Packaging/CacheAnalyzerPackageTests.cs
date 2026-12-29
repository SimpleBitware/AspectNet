namespace SimpleBitware.AspectNet.Tests.Unit.Packaging;

[TestFixture]
public sealed class CacheAnalyzerPackageTests : AnalyzerPackageTestsBase
{
    protected override string AspectName => "Cache";
    protected override string InvalidMember => """[Cache(Duration = "00:00:00")] public int Value() => 1;""";
    protected override string DiagnosticId => "SBAN015";
}
