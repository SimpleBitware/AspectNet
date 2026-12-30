using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.Cache;
using SimpleBitware.AspectNet.Aspects.Cache.Runtime;

namespace SimpleBitware.AspectNet.Aspects.Cache.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext context)
    {
        public MemberExecutionReference GetUniqueMethodExecutionReference(CachePolicy cachePolicy = CachePolicy.PerClass)
        {
            var instance = cachePolicy == CachePolicy.PerInstance
                ? context.Instance
                : null;

            return MemberExecutionReference.Create(
                context.ClassType,
                context.MemberName,
                context.ReturnType,
                instance,
                context.Parameters);
        }

        public string GetMemberUniqueIdentifier()
        {
            var declaringType = context.ClassType.FormatTypeIdentity();
            var returnType = context.ReturnType.FormatTypeIdentity();
            var memberName = context.MemberName;

            var parameters = string.Join(",",
                context.Parameters.Select((entry, index) =>
                {
                    var info = entry.Value;
                    var paramType = info?.Type ?? info?.ParameterValue?.GetType();
                    var formattedType = paramType.FormatTypeIdentity();
                    var name = string.IsNullOrEmpty(entry.Key) ? $"arg{index}" : entry.Key;
                    var kindPrefix = info?.Kind switch
                    {
                        ParameterKind.Out => "out ",
                        ParameterKind.Ref => "ref ",
                        ParameterKind.In => "in ",
                        _ => string.Empty
                    };

                    return $"{index}:{kindPrefix}{formattedType} {name}";
                }));

            return $"{declaringType}::{returnType} {memberName}({parameters})";
        }

        public bool IsCacheable()
        {
            if (context.ReturnType is null || context.ReturnType == typeof(void))
                return false;

            return context.ReturnType != typeof(Task);
        }
    }
}
