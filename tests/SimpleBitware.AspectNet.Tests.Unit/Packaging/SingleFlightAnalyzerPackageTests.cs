namespace SimpleBitware.AspectNet.Tests.Unit.Packaging;

[TestFixture]
public sealed class SingleFlightAnalyzerPackageTests : AnalyzerPackageTestsBase
{
    protected override string AspectName => "SingleFlight";
    protected override string InvalidMember => "[SingleFlight] public int Value(ref int value) => value;";
    protected override string DiagnosticId => "SBAN023";
}
