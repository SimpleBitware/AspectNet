namespace SimpleBitware.AspectNet.Tests.End2End.Packaging;

/// <summary>
/// Tests packaging and consumption of the single-flight analyzer.
/// </summary>
[TestFixture]
public sealed class SingleFlightAnalyzerPackageTests : AnalyzerPackageTestsBase
{
    protected override string AspectName => "SingleFlight";
    protected override string InvalidMember => "[SingleFlight] public int Value(ref int value) => value;";
    protected override string DiagnosticId => "SBAN023";
}
