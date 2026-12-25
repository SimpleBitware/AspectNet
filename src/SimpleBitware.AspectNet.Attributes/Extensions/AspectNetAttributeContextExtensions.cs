using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext context)
    {
        public CancellationToken GetCancellationToken(out string? paramName)
        {
            paramName = null;

            if (context?.Parameters is null || context.Parameters.Count == 0)
                return CancellationToken.None;

            foreach (var entry in context.Parameters)
            {
                var info = entry.Value;
                if (info is null)
                    continue;

                var isCancellationToken =
                    info.Type == typeof(CancellationToken) ||
                    info.ParameterValue is CancellationToken;

                if (!isCancellationToken)
                    continue;

                paramName = entry.Key;
                return info.ParameterValue is CancellationToken token ? token : CancellationToken.None;
            }

            return CancellationToken.None;
        }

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
            var declaringType = FormatTypeIdentity(context.ClassType);
            var returnType = FormatTypeIdentity(context.ReturnType);
            var memberName = context.MemberName;

            var parameters = string.Join(",",
                context.Parameters.Select((entry, index) =>
                {
                    var info = entry.Value;
                    var paramType = info?.Type ?? info?.ParameterValue?.GetType();
                    var formattedType = FormatTypeIdentity(paramType);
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

    private static string FormatTypeIdentity(Type? type)
    {
        if (type is null)
            return "<null>";

        if (type.IsByRef)
        {
            var elementType = type.GetElementType();
            return $"ref {FormatTypeIdentity(elementType)}";
        }

        if (type.IsGenericParameter)
            return $"`{type.GenericParameterPosition}:{type.Name}";

        if (!type.IsGenericType)
            return type.FullName ?? type.AssemblyQualifiedName ?? type.Name;

        var definition = type.IsConstructedGenericType
            ? type.GetGenericTypeDefinition()
            : type;
        var baseName = definition.FullName ?? definition.Name;
        var args = string.Join(",", type.GetGenericArguments().Select(FormatTypeIdentity));
        return $"{baseName}[{args}]";
    }
}
