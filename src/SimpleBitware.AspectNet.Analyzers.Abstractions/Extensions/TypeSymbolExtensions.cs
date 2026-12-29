using Microsoft.CodeAnalysis;

namespace SimpleBitware.AspectNet.Analyzers.Extensions;

internal static class TypeSymbolExtensions
{
    public static bool IsIteratorReturnType(this ITypeSymbol returnType, out string reason)
    {
        if (returnType is INamedTypeSymbol named)
        {
            var originalDef = named.OriginalDefinition.ToDisplayString();

            switch (originalDef)
            {
                // Catch IAsyncEnumerable<T>
                case "System.Collections.Generic.IAsyncEnumerable<T>":
                    reason = "IAsyncEnumerable<T> uses deferred async iteration; materialize into Task<List<T>> or Task<T[]> instead";
                    return true;
                // Catch IEnumerable<T> / IEnumerable / IEnumerator<T> / IEnumerator
                case "System.Collections.Generic.IEnumerable<T>" or
                    "System.Collections.IEnumerable" or
                    "System.Collections.Generic.IEnumerator<T>" or
                    "System.Collections.IEnumerator":
                    reason = "deferred sequences cannot be safely cached or coalesced; materialize into List<T>, T[], or IReadOnlyList<T> instead";
                    return true;
            }
        }

        reason = string.Empty;
        return false;
    }
}
