using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Analyzers;

namespace SimpleBitware.AspectNet.Tests.Unit.Analyzers;

[TestFixture]
public sealed class CacheAttributeAnalyzerTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Threading.Tasks;
        using SimpleBitware.AspectNet.Attributes;
        """;

    // =========================================================================
    // Valid usages (no diagnostics expected)
    // =========================================================================

    [Test]
    public Task Valid_Sync_Method_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache(Duration = "00:00:30", SizeLimit = 100)]
                public string GetValue(int id) => id.ToString();
            }
            """;

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_TaskOfT_Method_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public Task<string> GetValueAsync() => Task.FromResult("ok");
            }
            """;

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_Read_Only_Property_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public int Count => 42;
            }
            """;

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_Property_With_Getter_And_Setter_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public string Name { get; set; } = string.Empty;
            }
            """;

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_In_Parameter_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public int Compute(in int value) => value * 2;
            }
            """;

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source);
    }

    // =========================================================================
    // SBAN011: Unsupported member kind
    // =========================================================================

    [Test]
    public Task Write_Only_Property_Should_Report_SBAN011()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public string Secret { set { } }
            }
            """;

        var expected = new DiagnosticResult("SBAN011", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "a write-only property");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN012: Unsupported return type
    // =========================================================================

    [Test]
    public Task Void_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public void DoWork() { }
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "DoWork", "void", "no return value");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task By_Ref_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                private int _value;

                [Cache]
                public ref int GetRef() => ref _value;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(11, 6, 11, 11)
            .WithArguments("CacheAttribute", "GetRef", "int", "by-ref returns cannot be cached or shared");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Ref_Struct_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public Span<byte> GetSpan() => Span<byte>.Empty;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "GetSpan", "Span<byte>", "ref struct types cannot be boxed or stored on the heap");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Pointer_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public unsafe int* GetPointer() => null;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "GetPointer", "int*", "pointer types cannot be boxed");

        var test = new CSharpAnalyzerTest<CacheAttributeAnalyzer, DefaultVerifier>
        {
            TestCode = source,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            SolutionTransforms =
            {
                (solution, projectId) =>
                {
                    var project = solution.GetProject(projectId)!;
                    var options = ((CSharpCompilationOptions)project.CompilationOptions!)
                        .WithAllowUnsafe(true);
                    return project.WithCompilationOptions(options).Solution;
                }
            }
        };

        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(typeof(CacheAttribute).Assembly.Location));
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(typeof(AbstractAspectNetAttribute).Assembly.Location));
        test.ExpectedDiagnostics.Add(expected);

        return test.RunAsync();
    }

    [Test]
    public Task Non_Generic_Task_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public Task DoWorkAsync() => Task.CompletedTask;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "DoWorkAsync", "Task", "non-generic Task has no result value");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Non_Generic_Value_Task_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public ValueTask DoWorkAsync() => ValueTask.CompletedTask;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "DoWorkAsync", "ValueTask", "non-generic ValueTask has no result value");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Generic_Value_Task_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public ValueTask<int> GetValueAsync() => ValueTask.FromResult(1);
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "GetValueAsync", "ValueTask<int>", "ValueTask<T> cannot be awaited more than once");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Async_Enumerable_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public IAsyncEnumerable<int> StreamAsync() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "StreamAsync", "IAsyncEnumerable<int>", "streaming async iterators are not supported");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Enumerator_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public IEnumerator<int> GetEnumerator() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "GetEnumerator", "IEnumerator<int>", "enumerators are single-use cursors");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Async_Enumerator_Return_Should_Report_SBAN012()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public IAsyncEnumerator<int> GetAsyncEnumerator() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN012", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "GetAsyncEnumerator", "IAsyncEnumerator<int>", "enumerators are single-use cursors");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN013: By-ref parameters (ref / out)
    // =========================================================================

    [Test]
    public Task Ref_Parameter_Should_Report_SBAN013()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public int Compute(ref int value) => value;
            }
            """;

        var expected = new DiagnosticResult("SBAN013", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "Compute", "ref", "value");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Out_Parameter_Should_Report_SBAN013()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public bool TryGet(int id, out string result)
                {
                    result = id.ToString();
                    return true;
                }
            }
            """;

        var expected = new DiagnosticResult("SBAN013", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "TryGet", "out", "result");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN014: Disposable return type (Warning)
    // =========================================================================

    [Test]
    public Task I_Disposable_Return_Should_Report_SBAN014_Warning()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [Cache]
                public MemoryStream OpenStream() => new MemoryStream();
            }
            """;

        var expected = new DiagnosticResult("SBAN014", DiagnosticSeverity.Warning)
            .WithSpan(9, 6, 9, 11)
            .WithArguments("CacheAttribute", "OpenStream", "MemoryStream", "IAsyncDisposable");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Sync_Only_I_Disposable_Return_Should_Report_SBAN014_Warning()
    {
        const string source = $$"""
            {{Header}}

            public sealed class Handle : IDisposable
            {
                public void Dispose() { }
            }

            public class Service
            {
                [Cache]
                public Handle GetHandle() => new Handle();
            }
            """;

        var expected = new DiagnosticResult("SBAN014", DiagnosticSeverity.Warning)
            .WithSpan(14, 6, 14, 11)
            .WithArguments("CacheAttribute", "GetHandle", "Handle", "IDisposable");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Task_Of_I_Disposable_Return_Should_Report_SBAN014_Warning()
    {
        const string source = $$"""
            {{Header}}

            public sealed class Handle : IDisposable
            {
                public void Dispose() { }
            }

            public class Service
            {
                [Cache]
                public Task<Handle> GetHandleAsync() => Task.FromResult(new Handle());
            }
            """;

        var expected = new DiagnosticResult("SBAN014", DiagnosticSeverity.Warning)
            .WithSpan(14, 6, 14, 11)
            .WithArguments("CacheAttribute", "GetHandleAsync", "Handle", "IDisposable");

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN015: Invalid Duration string
    // =========================================================================

    [TestCase("\"00:00:00\"")]
    [TestCase("\"-00:05:00\"")]
    [TestCase("\"not-a-timespan\"")]
    public Task Invalid_Duration_Argument_Should_Report_SBAN015(string invalidValue)
    {
        var source = $$"""
            {{Header}}

            public class Service
            {
                [Cache(Duration = {{invalidValue}})]
                public int Compute() => 42;
            }
            """;

        var rawValue = invalidValue.Trim('"');
        var expected = new DiagnosticResult("SBAN015", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 6 + $"Cache(Duration = {invalidValue})".Length)
            .WithArguments("CacheAttribute", "Compute", "Duration", rawValue);

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN016: Invalid SizeLimit
    // =========================================================================

    [TestCase("0")]
    [TestCase("-10")]
    public Task Invalid_Cache_Size_Argument_Should_Report_SBAN016(string invalidValue)
    {
        var source = $$"""
            {{Header}}

            public class Service
            {
                [Cache(SizeLimit = {{invalidValue}})]
                public int Compute() => 42;
            }
            """;

        var expected = new DiagnosticResult("SBAN016", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 6 + $"Cache(SizeLimit = {invalidValue})".Length)
            .WithArguments("CacheAttribute", "Compute", "SizeLimit", int.Parse(invalidValue));

        return AnalyzerVerifier<CacheAttributeAnalyzer>.VerifyAsync(source, expected);
    }
}


