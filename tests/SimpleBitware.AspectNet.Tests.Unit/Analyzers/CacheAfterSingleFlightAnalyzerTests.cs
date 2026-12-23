using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using SimpleBitware.AspectNet.Analyzers;

namespace SimpleBitware.AspectNet.Tests.Unit.Analyzers;

[TestFixture]
public sealed class CacheAfterSingleFlightAnalyzerTests
{
    private const string Header = """
        using System;
        using System.Threading.Tasks;
        using SimpleBitware.AspectNet.Abstractions.Attributes;

        namespace SimpleBitware.AspectNet.Abstractions.Attributes
        {
            [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
            public sealed class CacheAttribute : Attribute
            {
                public int Priority { get; set; } = int.MaxValue;
            }

            [AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
            public sealed class SingleFlightAttribute : Attribute
            {
                public int Priority { get; set; } = int.MaxValue;
            }
        }
        """;

    [Test]
    public Task Same_Priority_Cache_After_SingleFlight_On_Method_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                [Cache]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(23, 6, 23, 11)
            .WithArguments("GetValue", $"same Priority ({Constants.Attribute.DefaultPriority}), declared after SingleFlightAttribute");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Same_Priority_Cache_After_SingleFlight_On_Property_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                [Cache]
                public int Value => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(23, 6, 23, 11)
            .WithArguments("Value", $"same Priority ({Constants.Attribute.DefaultPriority}), declared after SingleFlightAttribute");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Same_Priority_Comma_Separated_Cache_After_SingleFlight_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight, Cache]
                public Task<int> GetValueAsync() => Task.FromResult(1);
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(22, 20, 22, 25)
            .WithArguments("GetValueAsync", $"same Priority ({Constants.Attribute.DefaultPriority}), declared after SingleFlightAttribute");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Higher_Priority_Cache_Declared_Before_SingleFlight_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache(Priority = 10)]
                [SingleFlight(Priority = 5)]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(22, 6, 22, 26)
            .WithArguments("GetValue", "Priority 10 > 5");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Default_Priority_Cache_With_Negative_Priority_SingleFlight_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                [SingleFlight(Priority = -1)]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(22, 6, 22, 11)
            .WithArguments("GetValue", $"Priority {Constants.Attribute.DefaultPriority} > -1");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Same_Priority_Cache_Before_SingleFlight_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                [SingleFlight]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Lower_Priority_Cache_Declared_After_SingleFlight_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight(Priority = 10)]
                [Cache(Priority = 1)]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Explicit_Equal_Priority_Cache_After_SingleFlight_Should_Report_SBAN031()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight(Priority = 5)]
                [Cache(Priority = 5)]
                public int GetValue() => 1;
            }
            """;

        var expected = new DiagnosticResult("SBAN031", DiagnosticSeverity.Warning)
            .WithSpan(23, 6, 23, 25)
            .WithArguments("GetValue", "same Priority (5), declared after SingleFlightAttribute");

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Only_Cache_Attribute_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Only_SingleFlight_Attribute_Should_Not_Report()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public int GetValue() => 1;
            }
            """;

        return AnalyzerVerifier<CacheAfterSingleFlightAnalyzer>.VerifyAsync(source);
    }
}
