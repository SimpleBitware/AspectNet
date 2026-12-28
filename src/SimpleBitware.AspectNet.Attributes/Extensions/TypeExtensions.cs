using SimpleBitware.AspectNet.Attributes.SingleFlight;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class TypeExtensions
{
    extension(Type type)
    {
        public ReturnKind ClassifyReturnType()
        {
            if (type == typeof(ValueTask) ||
                (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>)))
                throw new NotSupportedException($"ValueTask or ValueTask<T> return types not supported. Return Task or Task<T> instead.");

            if (type == typeof(Task))
                return ReturnKind.Task;

            return type.IsGenericTask() 
                ? ReturnKind.GenericTask 
                : ReturnKind.Sync;
        }
        
        public bool IsGenericTask()
            => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>);
        
        public bool IsDistributedCacheable()
            => type != typeof(void) &&
               type != typeof(Task) &&
               type != typeof(ValueTask);

        public Type GetDistributedCacheValueType()
            => type.IsGenericType &&
               (type.GetGenericTypeDefinition() == typeof(Task<>) ||
                type.GetGenericTypeDefinition() == typeof(ValueTask<>))
                ? type.GetGenericArguments()[0]
                : type;
    }

    extension(Type? type)
    {
        public string FormatTypeIdentity()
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
}
