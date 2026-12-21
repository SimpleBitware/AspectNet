using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;

namespace SimpleBitware.AspectNet.Tests.Unit.Extensions;

internal static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext aspectNetAttributeContext)
    {
        public MemberExecutionReference GetUniqueMethodExecutionReference(bool includeInstance = true)
        {
            var instance = includeInstance ? aspectNetAttributeContext.Instance : null;
            return MemberExecutionReference.Create(
                aspectNetAttributeContext.ClassType, 
                aspectNetAttributeContext.MemberName, 
                aspectNetAttributeContext.ReturnType, 
                instance, 
                aspectNetAttributeContext.Parameters);
        }
    }
}
