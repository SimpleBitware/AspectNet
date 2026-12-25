using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class CacheTestContextFactory
{
    public static AspectNetAttributeContext Create(
        Type? returnType,
        string memberName,
        object? instance = null,
        params (string Name, AspectNetParameterInfo Value)[] parameters)
    {
        return new AspectNetAttributeContext
        {
            Instance = instance,
            ClassType = typeof(CacheTestContextFactory),
            MemberName = memberName,
            ReturnType = returnType,
            Parameters = parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value)
        };
    }
}
