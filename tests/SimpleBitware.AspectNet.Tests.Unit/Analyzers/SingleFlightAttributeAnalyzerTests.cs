using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Analyzers;
using SimpleBitware.AspectNet.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Analyzers;

[TestFixture]
public sealed class SingleFlightAttributeAnalyzerTests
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
                [SingleFlight]
                public string GetValue(int id) => id.ToString();
            }
            """;

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_TaskOfT_Method_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public Task<string> GetValueAsync() => Task.FromResult("ok");
            }
            """;

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_Read_Only_Property_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public int Count => 42;
            }
            """;

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_Property_With_Getter_And_Setter_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public string Name { get; set; } = string.Empty;
            }
            """;

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source);
    }

    [Test]
    public Task Valid_In_Parameter_Should_Report_No_Diagnostics()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public int Compute(in int value) => value * 2;
            }
            """;

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source);
    }

    // =========================================================================
    // SBAN021: Unsupported member kind
    // =========================================================================

    [Test]
    public Task Write_Only_Property_Should_Report_SBAN021()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public string Secret { set { } }
            }
            """;

        var expected = new DiagnosticResult("SBAN021", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "a write-only property");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN022: Unsupported return type
    // =========================================================================

    [Test]
    public Task Void_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public void DoWork() { }
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "DoWork", "void", "no return value");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task By_Ref_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                private int _value;

                [SingleFlight]
                public ref int GetRef() => ref _value;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(11, 6, 11, 18)
            .WithArguments("SingleFlightAttribute", "GetRef", "int", "by-ref returns cannot be cached or shared");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Ref_Struct_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public Span<byte> GetSpan() => Span<byte>.Empty;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "GetSpan", "Span<byte>", "ref struct types cannot be boxed or stored on the heap");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Pointer_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public unsafe int* GetPointer() => null;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "GetPointer", "int*", "pointer types cannot be boxed");

        var test = new CSharpAnalyzerTest<SingleFlightAttributeAnalyzer, DefaultVerifier>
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

        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(typeof(SingleFlightAttribute).Assembly.Location));
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(typeof(AbstractAspectNetAttribute).Assembly.Location));
        test.ExpectedDiagnostics.Add(expected);

        return test.RunAsync();
    }

    [Test]
    public Task Non_Generic_Task_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public Task DoWorkAsync() => Task.CompletedTask;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "DoWorkAsync", "Task", "non-generic Task has no result value");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Non_Generic_Value_Task_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public ValueTask DoWorkAsync() => ValueTask.CompletedTask;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "DoWorkAsync", "ValueTask", "non-generic ValueTask has no result value");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Generic_Value_Task_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public ValueTask<int> GetValueAsync() => ValueTask.FromResult(1);
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "GetValueAsync", "ValueTask<int>", "ValueTask<T> cannot be awaited more than once");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Async_Enumerable_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public IAsyncEnumerable<int> StreamAsync() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "StreamAsync", "IAsyncEnumerable<int>", "streaming async iterators are not supported");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Enumerator_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public IEnumerator<int> GetEnumerator() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "GetEnumerator", "IEnumerator<int>", "enumerators are single-use cursors");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task I_Async_Enumerator_Return_Should_Report_SBAN022()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public IAsyncEnumerator<int> GetAsyncEnumerator() => null!;
            }
            """;

        var expected = new DiagnosticResult("SBAN022", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "GetAsyncEnumerator", "IAsyncEnumerator<int>", "enumerators are single-use cursors");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN023: By-ref parameters (ref / out)
    // =========================================================================

    [Test]
    public Task Ref_Parameter_Should_Report_SBAN023()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public int Compute(ref int value) => value;
            }
            """;

        var expected = new DiagnosticResult("SBAN023", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "Compute", "ref", "value");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Out_Parameter_Should_Report_SBAN023()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public bool TryGet(int id, out string result)
                {
                    result = id.ToString();
                    return true;
                }
            }
            """;

        var expected = new DiagnosticResult("SBAN023", DiagnosticSeverity.Error)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "TryGet", "out", "result");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    // =========================================================================
    // SBAN024: Disposable return type (Warning)
    // =========================================================================

    [Test]
    public Task I_Disposable_Return_Should_Report_SBAN024_Warning()
    {
        const string source = $$"""
            {{Header}}

            public class Service
            {
                [SingleFlight]
                public MemoryStream OpenStream() => new MemoryStream();
            }
            """;

        var expected = new DiagnosticResult("SBAN024", DiagnosticSeverity.Warning)
            .WithSpan(9, 6, 9, 18)
            .WithArguments("SingleFlightAttribute", "OpenStream", "MemoryStream", "IAsyncDisposable");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Sync_Only_I_Disposable_Return_Should_Report_SBAN024_Warning()
    {
        const string source = $$"""
            {{Header}}

            public sealed class Handle : IDisposable
            {
                public void Dispose() { }
            }

            public class Service
            {
                [SingleFlight]
                public Handle GetHandle() => new Handle();
            }
            """;

        var expected = new DiagnosticResult("SBAN024", DiagnosticSeverity.Warning)
            .WithSpan(14, 6, 14, 18)
            .WithArguments("SingleFlightAttribute", "GetHandle", "Handle", "IDisposable");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }

    [Test]
    public Task Task_Of_I_Disposable_Return_Should_Report_SBAN024_Warning()
    {
        const string source = $$"""
            {{Header}}

            public sealed class Handle : IDisposable
            {
                public void Dispose() { }
            }

            public class Service
            {
                [SingleFlight]
                public Task<Handle> GetHandleAsync() => Task.FromResult(new Handle());
            }
            """;

        var expected = new DiagnosticResult("SBAN024", DiagnosticSeverity.Warning)
            .WithSpan(14, 6, 14, 18)
            .WithArguments("SingleFlightAttribute", "GetHandleAsync", "Handle", "IDisposable");

        return AnalyzerVerifier<SingleFlightAttributeAnalyzer>.VerifyAsync(source, expected);
    }
}

