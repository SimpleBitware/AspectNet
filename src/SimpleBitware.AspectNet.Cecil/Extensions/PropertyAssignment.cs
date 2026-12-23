using Mono.Cecil;

namespace SimpleBitware.AspectNet.Cecil.Extensions;

internal class PropertyAssignment
{
    public required MethodReference Setter { get; init; }
    public required object Value { get; init; }
}
