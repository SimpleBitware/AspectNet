namespace SimpleBitware.AspectNet.Aspects.Cache.Extensions;

internal static class TypeExtensions
{
    extension(Type type)
    {
        public bool IsGenericTask()
            => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>);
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
