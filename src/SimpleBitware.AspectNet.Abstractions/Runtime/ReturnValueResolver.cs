namespace SimpleBitware.AspectNet.Abstractions.Runtime;

internal static class ReturnValueResolver
{
    public static TResult ResolveReturnValue<TResult>(object? value)
    {
        if (value is TResult typed)
            return typed;

        return default!;
    }

    public static async Task<TResult> ResolveTaskReturnValueAsync<TResult>(object? value)
    {
        if (value is Task<TResult> taskResult)
            return await taskResult.ConfigureAwait(false);

        return ResolveReturnValue<TResult>(value);
    }

    public static async ValueTask<TResult> ResolveValueTaskReturnValueAsync<TResult>(object? value)
    {
        return value switch
        {
            ValueTask<TResult> valueTaskResult => await valueTaskResult.ConfigureAwait(false),
            Task<TResult> taskResult => await taskResult.ConfigureAwait(false),
            _ => ResolveReturnValue<TResult>(value)
        };
    }
}
