using Microsoft.CodeAnalysis;

namespace SimpleBitware.AspectNet.Analyzers.Extensions;

internal static class AttributeDataExtensions
{
    public static Location GetAttributeLocation(this AttributeData attribute, ISymbol fallbackSymbol)
        => attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()
           ?? fallbackSymbol.Locations.FirstOrDefault()
           ?? Location.None;
}
