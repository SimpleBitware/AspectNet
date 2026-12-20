using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.SingleFlight;

internal static class SingleFlightTestContextFactory
{
    public static AspectNetAttributeContext Create(
        Type? returnType,
        string? memberName = null,
        params (string Name, object? Value)[] parameters)
    {
        return new AspectNetAttributeContext
        {
            ClassType = typeof(SingleFlightTestContextFactory),
            MemberName = memberName ?? Guid.NewGuid().ToString("N"),
            ReturnType = returnType,
            Parameters = parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)
        };
    }
}
