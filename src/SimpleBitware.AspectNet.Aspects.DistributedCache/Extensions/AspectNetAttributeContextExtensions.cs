using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Aspects.DistributedCache.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext context)
    {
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

        public string GetDistributedCacheKey(string keyPrefix)
        {
            var keyContents = new StringBuilder();
            keyContents.AppendKeyPart(context.GetMemberUniqueIdentifier());

            foreach (var parameter in context.Parameters.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                var info = parameter.Value;
                if (info?.Type == typeof(CancellationToken))
                    continue;

                var parameterType = info?.Type ?? info?.ParameterValue?.GetType() ?? typeof(object);
                var parameterValue = info?.ParameterValue;
                var runtimeTypeName = parameterValue?.GetType().AssemblyQualifiedName ?? string.Empty;

                keyContents.AppendKeyPart(parameter.Key);
                keyContents.AppendKeyPart(parameterType.AssemblyQualifiedName ?? parameterType.FullName ?? parameterType.Name);
                keyContents.AppendKeyPart(runtimeTypeName);
                keyContents.AppendKeyPart(((int)(info?.Kind ?? ParameterKind.Value)).ToString(CultureInfo.InvariantCulture));
                keyContents.AppendKeyPart(JsonSerializer.Serialize(parameterValue, parameterType));
            }

            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(keyContents.ToString()));
            var keyHash = string.Concat(hash.Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
            return keyPrefix + keyHash;
        }
    }
}
