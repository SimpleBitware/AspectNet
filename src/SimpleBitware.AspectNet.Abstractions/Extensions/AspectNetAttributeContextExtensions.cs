using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Abstractions.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    public static AspectNetAttributeContext Clone(this AspectNetAttributeContext context) => new()
    {
        Instance = context.Instance,
        ClassType = context.ClassType,
        MemberName = context.MemberName,
        ReturnType = context.ReturnType,
        Parameters = context.Parameters
    };
}
