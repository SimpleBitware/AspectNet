using System.Text;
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

        public MemberExecutionReference GetUniqueMethodExecutionReference()
        {
            return MemberExecutionReference.Create(
                aspectNetAttributeContext.ClassType, 
                aspectNetAttributeContext.MemberName, 
                aspectNetAttributeContext.ReturnType, 
                aspectNetAttributeContext.Instance, 
                aspectNetAttributeContext.Parameters);
        }
        
        public string GetMemberUniqueIdentifier()
        {
            var type = aspectNetAttributeContext.ClassType;
            var declaringType = type.AssemblyQualifiedName ?? type.FullName ?? type.Name;
            var parameters = string.Join(",", aspectNetAttributeContext.Parameters.Keys);

            return $"{declaringType}::{aspectNetAttributeContext.MemberName}({parameters})";
        }

        public bool IsCacheable()
        {
            if (aspectNetAttributeContext.ReturnType is null || aspectNetAttributeContext.ReturnType == typeof(void))
                return false;

            return aspectNetAttributeContext.ReturnType != typeof(Task);
        }
    }
}
