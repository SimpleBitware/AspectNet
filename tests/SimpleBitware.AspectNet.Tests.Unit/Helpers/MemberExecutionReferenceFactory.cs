using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

namespace SimpleBitware.AspectNet.Tests.Unit.Helpers;

internal static class MemberExecutionReferenceFactory
{
    public static MemberExecutionReference Create(
        object instance,
        Dictionary<string, AspectNetParameterInfo> parameters,
        string memberName = "Execute",
        Type? classType = null,
        Type? returnType = null)
    {
        return MemberExecutionReference.Create(
            classType ?? typeof(MemberExecutionReferenceTests),
            memberName,
            returnType ?? typeof(int),
            instance,
            parameters);
    }
}
