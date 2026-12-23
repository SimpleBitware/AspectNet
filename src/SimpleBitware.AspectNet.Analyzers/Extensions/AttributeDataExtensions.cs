using Microsoft.CodeAnalysis;

namespace SimpleBitware.AspectNet.Analyzers.Extensions;

internal static class AttributeDataExtensions
{
    private const string PriorityPropertyName = "Priority";
    private const int DefaultPriority = int.MaxValue;
    
    extension(AttributeData attributeData)
    {
        public Location GetSourceCodeLocation(ISymbol fallbackSymbol, CancellationToken cancellationToken)
            => attributeData.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation()
               ?? fallbackSymbol.Locations.FirstOrDefault()
               ?? Location.None;

        public int GetPriority()
        {
            foreach (var namedArg in attributeData.NamedArguments)
            {
                if (namedArg is { Key: PriorityPropertyName, Value.Value: int priority })
                {
                    return priority;
                }
            }

            return DefaultPriority;
        }
        
        public bool IsDeclaredAfter(AttributeData secondAttributeData)
        {
            var firstRef = attributeData.ApplicationSyntaxReference;
            var secondRef = secondAttributeData.ApplicationSyntaxReference;

            return firstRef is not null
                   && secondRef is not null
                   && ReferenceEquals(firstRef.SyntaxTree, secondRef.SyntaxTree)
                   && firstRef.Span.Start > secondRef.Span.Start;
        }
    }
}
