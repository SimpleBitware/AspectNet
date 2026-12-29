using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using SimpleBitware.AspectNet.Analyzers;

namespace SimpleBitware.AspectNet.Tests.Unit.Analyzers;

[TestFixture]
public sealed class DistributedCacheAfterSingleFlightAnalyzerTests
{
    private const string Header = """
        using System.Threading.Tasks;
        using SimpleBitware.AspectNet.Aspects;
        """;

    [Test]
    public Task Higher_Priority_DistributedCache_Declared_Before_SingleFlight_Should_Report_SBAN041()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache(Priority = 10)]
                [SingleFlight(Priority = 5)]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN041", DiagnosticSeverity.Warning)
                .WithSpan(6, 6, 6, 37)
            .WithArguments("GetValue", "Priority 10 > 5");

        return AnalyzerVerifier<DistributedCacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Same_Priority_DistributedCache_After_SingleFlight_Should_Report_SBAN041()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                [DistributedCache]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN041", DiagnosticSeverity.Warning)
                .WithSpan(7, 6, 7, 22)
            .WithArguments("GetValue", $"same Priority ({Constants.Attribute.DefaultPriority}), declared after SingleFlightAttribute");

        return AnalyzerVerifier<DistributedCacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Same_Priority_DistributedCache_Before_SingleFlight_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache]
                [SingleFlight]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<DistributedCacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Lower_Priority_DistributedCache_Declared_After_SingleFlight_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight(Priority = 10)]
                [DistributedCache(Priority = 1)]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<DistributedCacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }
}
