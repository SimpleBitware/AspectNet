using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class SingleFlightTestContextFactory
{
    public static AspectNetAttributeContext Create(
        Type? returnType,
        string memberName,
        params (string Name, AspectNetParameterInfo Value)[] parameters)
    {
        return new AspectNetAttributeContext
        {
            ClassType = typeof(SingleFlightTestContextFactory),
            MemberName = memberName,
            ReturnType = returnType,
            Parameters = parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)
        };
    }
}
