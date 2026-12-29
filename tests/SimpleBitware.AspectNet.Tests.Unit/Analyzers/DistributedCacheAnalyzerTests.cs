using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using SimpleBitware.AspectNet.Analyzers;

namespace SimpleBitware.AspectNet.Tests.Unit.Analyzers;

[TestFixture]
public sealed class DistributedCacheAnalyzerTests
{
    private const string Header = """
        using System;
        using System.Threading.Tasks;
        using SimpleBitware.AspectNet.Aspects;
        """;

    [Test]
    public Task Valid_Method_And_ValueTask_Result_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache(Duration = "00:00:30", KeyPrefix = "products:")]
                public ValueTask<string> GetValueAsync(int id) => ValueTask.FromResult(id.ToString());
            }
            """;

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Void_Return_Should_Report_SBAN052()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache]
                public void DoWork() { }
            }
            """;

        var expected = new DiagnosticResult("SBAN052", DiagnosticSeverity.Error)
            .WithSpan(7, 6, 7, 22)
            .WithArguments("DistributedCacheAttribute", "DoWork", "void", "no return value");

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Non_Generic_Task_Return_Should_Report_SBAN052()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache]
                public Task DoWorkAsync() => Task.CompletedTask;
            }
            """;

        var expected = new DiagnosticResult("SBAN052", DiagnosticSeverity.Error)
            .WithSpan(7, 6, 7, 22)
            .WithArguments("DistributedCacheAttribute", "DoWorkAsync", "Task", "non-generic Task has no result value");

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Invalid_Duration_Should_Report_SBAN055()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache(Duration = "00:00:00")]
                public int GetValue() => 42;
            }
            """;

        var expected = new DiagnosticResult("SBAN055", DiagnosticSeverity.Error)
            .WithSpan(7, 6, 7, 45)
            .WithArguments("DistributedCacheAttribute", "GetValue", "Duration", "00:00:00");

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Null_Key_Prefix_Should_Report_SBAN056()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [DistributedCache(KeyPrefix = null)]
                public int GetValue() => 42;
            }
            """;

        var expected = new DiagnosticResult("SBAN056", DiagnosticSeverity.Error)
            .WithSpan(7, 6, 7, 40)
            .WithArguments("DistributedCacheAttribute", "GetValue", "KeyPrefix");

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Disposable_Return_Should_Not_Report_Disposal_Warning()
    {
        const string source = $$"""
            {{Header}}
            using System.IO;

            public class Service
            {
                [DistributedCache]
                public MemoryStream GetStream() => new MemoryStream();
            }
            """;

        return AnalyzerVerifier<DistributedCacheAnalyzer>.VerifyAsync(source);
    }
}
