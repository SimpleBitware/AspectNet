using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;

namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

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
    }
}
