using System.Reflection;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext aspectNetAttributeContext)
    {
        public CancellationToken GetCancellationToken(out string? paramName)
        {
            var match = aspectNetAttributeContext.Parameters
                .FirstOrDefault(p => p.Value is CancellationToken);

            if (match.Value is CancellationToken ct)
            {
                paramName = match.Key;
                return ct;
            }

            paramName = null;
            return CancellationToken.None;
        }

        public MemberExecutionReference GetUniqueMethodExecutionReference(CachePolicy cachePolicy = CachePolicy.PerClass)
        {
            var instance = cachePolicy == CachePolicy.PerInstance
                ? aspectNetAttributeContext.Instance
                : null;

            return MemberExecutionReference.Create(
                aspectNetAttributeContext.ClassType,
                aspectNetAttributeContext.MemberName,
                aspectNetAttributeContext.ReturnType,
                instance,
                aspectNetAttributeContext.Parameters);
        }

        public string GetMemberUniqueIdentifier()
        {
            var type = aspectNetAttributeContext.ClassType;
            var declaringType = FormatTypeIdentity(type);
            var returnType = FormatTypeIdentity(aspectNetAttributeContext.ReturnType);
            var memberName = aspectNetAttributeContext.MemberName;

            var method = ResolveMethod(aspectNetAttributeContext);
            if (method is not null)
            {
                var parameters = string.Join(",", method.GetParameters().Select(FormatParameter));
                var genericArgs = method.IsGenericMethod
                    ? $"<{string.Join(",", method.GetGenericArguments().Select(FormatTypeIdentity))}>"
                    : string.Empty;

                return $"{declaringType}::{returnType} {memberName}{genericArgs}({parameters})";
            }

            var fallbackParams = string.Join(",",
                aspectNetAttributeContext.Parameters.Select((p, index) =>
                {
                    var runtimeType = FormatTypeIdentity(p.Value?.GetType());
                    return $"{index}:{runtimeType} {p.Key}";
                }));

            return $"{declaringType}::{returnType} {memberName}({fallbackParams})";
        }

        public bool IsCacheable()
        {
            if (aspectNetAttributeContext.ReturnType is null || aspectNetAttributeContext.ReturnType == typeof(void))
                return false;

            return aspectNetAttributeContext.ReturnType != typeof(Task);
        }
    }

    private static MethodInfo? ResolveMethod(AspectNetAttributeContext context)
    {
        var type = context.ClassType;
        var paramEntries = context.Parameters.ToArray();

        const BindingFlags flags = BindingFlags.Instance
                                   | BindingFlags.Static
                                   | BindingFlags.Public
                                   | BindingFlags.NonPublic
                                   | BindingFlags.DeclaredOnly;

        MethodInfo? bestMatch = null;
        var bestScore = -1;

        for (var currentType = type; currentType is not null; currentType = currentType.BaseType)
        {
            foreach (var candidate in currentType.GetMethods(flags))
            {
                if (!string.Equals(candidate.Name, context.MemberName, StringComparison.Ordinal))
                    continue;

                var parameters = candidate.GetParameters();
                if (parameters.Length != paramEntries.Length)
                    continue;

                var score = 0;
                var compatible = true;

                for (var i = 0; i < parameters.Length; i++)
                {
                    var paramInfo = parameters[i];
                    var entry = paramEntries[i];

                    if (string.Equals(paramInfo.Name, entry.Key, StringComparison.Ordinal))
                        score += 2;

                    var value = entry.Value;
                    if (value is null)
                    {
                        if (paramInfo.ParameterType.IsValueType && Nullable.GetUnderlyingType(paramInfo.ParameterType) is null)
                            compatible = false;
                        else
                            score += 1;
                    }
                    else
                    {
                        var targetType = paramInfo.ParameterType.IsByRef
                            ? paramInfo.ParameterType.GetElementType()!
                            : paramInfo.ParameterType;

                        if (targetType.IsInstanceOfType(value) || paramInfo.ParameterType.IsGenericParameter)
                            score += targetType == value.GetType() ? 4 : 2;
                        else
                            compatible = false;
                    }
                }

                if (!compatible)
                    continue;

                if (context.ReturnType is not null && candidate.ReturnType == context.ReturnType)
                    score += 3;

                if (score <= bestScore)
                    continue;
                
                bestScore = score;
                bestMatch = candidate;
            }

            if (bestMatch is not null)
                break;
        }

        return bestMatch;
    }

    private static string FormatParameter(ParameterInfo parameter)
    {
        var prefix = parameter.IsOut
            ? "out "
            : parameter.ParameterType.IsByRef
                ? "ref "
                : string.Empty;

        return $"{prefix}{FormatTypeIdentity(parameter.ParameterType)} {parameter.Name}";
    }

    private static string FormatTypeIdentity(Type? type)
    {
        if (type is null)
            return "<null>";

        if (type.IsByRef)
            return $"ref {FormatTypeIdentity(type.GetElementType())}";

        if (type.IsGenericParameter)
            return $"`{type.GenericParameterPosition}:{type.Name}";

        if (!type.IsConstructedGenericType) 
            return type.FullName ?? type.AssemblyQualifiedName ?? type.Name;
        
        var definition = type.GetGenericTypeDefinition();
        var baseName = definition.FullName ?? definition.Name;
        var args = string.Join(",", type.GetGenericArguments().Select(FormatTypeIdentity));
        return $"{baseName}[{args}]";
    }
}
