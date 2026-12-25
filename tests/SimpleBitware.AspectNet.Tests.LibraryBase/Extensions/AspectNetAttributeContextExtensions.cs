using System.Reflection;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.LibraryBase.Attributes;

namespace SimpleBitware.AspectNet.Tests.LibraryBase.Extensions;

public static class AspectNetAttributeContextExtensions
{
    extension(AspectNetAttributeContext context)
    {
        public ActivityKey GetActivityKey() => new(context.ClassType, context.MemberName, context.Parameters?.Count ?? 0);

        public AspectNetAttributeContext PartialDeepCopy()
        {
            return new AspectNetAttributeContext()
            {
                ClassType = context.ClassType,
                MemberName = context.MemberName,
                Parameters = context.Parameters.DeepCopy(),
                ReturnType = GetReturnType(context),
                ReturnValue = context.ReturnValue,
                Exception = context.Exception?.NewInstance(),
                Instance = context.Instance,
                Data = context.Data.ToDictionary(data => data.Key, data => data.Value?.DeepCopy())
            };
        }
    }

    private static Type? GetReturnType(AspectNetAttributeContext context)
    {
        if (context.MemberName is Constants.InstanceConstructorMethodName or Constants.StaticConstructorMethodName)
            return null;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var property = context.ClassType
            .GetProperties(flags)
            .FirstOrDefault(candidate =>
                candidate.GetMethod?.Name == context.MemberName ||
                candidate.SetMethod?.Name == context.MemberName);
        if (property is not null)
            return property.PropertyType;

        var method = context.ClassType
            .GetMethods(flags)
            .FirstOrDefault(candidate =>
                candidate.Name == context.MemberName &&
                candidate.GetParameters().Select(parameter => parameter.Name).SequenceEqual(context.Parameters.Keys));
        if (method is null)
            throw new InvalidOperationException($"Could not find method {context.ClassType.FullName}.{context.MemberName} for the expected return type.");

        return method.ReturnType == typeof(void) ? null : method.ReturnType;
    }
}
