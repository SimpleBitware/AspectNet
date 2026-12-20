using SimpleBitware.AspectNet.Attributes.SingleFlight;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class TypeExtensions
{
    extension(Type returnType)
    {
        public ReturnKind ClassifyReturnType()
        {
            if (returnType == typeof(ValueTask) ||
                (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(ValueTask<>)))
                throw new NotSupportedException($"ValueTask or ValueTask<T> return types not supported. Return Task or Task<T> instead.");

            if (returnType == typeof(Task))
                return ReturnKind.Task;

            if (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
                return ReturnKind.GenericTask;

            return ReturnKind.Sync;
        }
    }
}
