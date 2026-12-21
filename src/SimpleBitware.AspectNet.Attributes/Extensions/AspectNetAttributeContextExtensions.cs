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
            var declaringType = aspectNetAttributeContext.ClassType.AssemblyQualifiedName
                                ?? aspectNetAttributeContext.ClassType.FullName
                                ?? aspectNetAttributeContext.ClassType.Name;

            if (aspectNetAttributeContext.Parameters.Count == 0)
                return $"{declaringType}::{aspectNetAttributeContext.MemberName}()";

            var sb = new StringBuilder();
            sb.Append(declaringType)
                .Append("::")
                .Append(aspectNetAttributeContext.MemberName)
                .Append('(');

            var first = true;
            foreach (var paramName in aspectNetAttributeContext.Parameters.Keys)
            {
                if (!first)
                    sb.Append(',');

                sb.Append(paramName);
                first = false;
            }

            sb.Append(')');
            return sb.ToString();
        }

        public bool IsCacheable()
        {
            if (aspectNetAttributeContext.ReturnType is null || aspectNetAttributeContext.ReturnType == typeof(void))
                return false;

            return aspectNetAttributeContext.ReturnType != typeof(Task);
        }
    }
}
