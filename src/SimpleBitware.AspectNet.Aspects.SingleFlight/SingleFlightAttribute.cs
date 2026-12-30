using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.SingleFlight.Runtime;
using SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

namespace SimpleBitware.AspectNet.Aspects;

/// <summary>
/// Ensures equivalent concurrent invocations share one execution and outcome.
/// </summary>
/// <remarks>
/// Calls are considered equivalent when they target the same method with the same argument values.
/// Supports synchronous methods and methods returning <see cref="Task"/> or <see cref="Task{TResult}"/>.
/// <see cref="ValueTask"/> return types are not supported because they are designed to be awaited only once.
/// </remarks>
/// <example>
/// <code>
/// [SingleFlight]
/// public Task&lt;int&gt; GetProductAsync(int id) => LoadProductAsync(id);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class SingleFlightAttribute : AbstractAspectNetAttribute
{
    private const string HandlerDataKey = nameof(SingleFlightAttribute);

    /// <summary>
    /// Starts or joins the in-flight execution associated with the method and its arguments.
    /// </summary>
    /// <param name="context">The context containing the method metadata and arguments.</param>
    public override void OnEntry(AspectNetAttributeContext context)
    {
        var returnType = context.ReturnType ?? typeof(void);
        var kind = returnType.ClassifyReturnType();
        var taskResultType = kind == ReturnKind.GenericTask
            ? returnType.GetGenericArguments()[0]
            : null;
        var callerCancellationToken = context.GetCancellationToken(out var cancellationTokenParamName);
        var memberExecutionReference = context.GetUniqueMethodExecutionReference();

        ISingleFlightHandler singleFlightHandler = kind == ReturnKind.Sync
            ? new SyncFlightHandler(memberExecutionReference, callerCancellationToken)
            : new AsyncFlightHandler(memberExecutionReference, taskResultType, callerCancellationToken, cancellationTokenParamName);

        context.Data[HandlerDataKey] = singleFlightHandler;
        singleFlightHandler.OnEntry(context);
    }

    /// <summary>
    /// Publishes the successful outcome of the leader invocation to its waiting callers.
    /// </summary>
    /// <param name="context">The context containing the successful return value.</param>
    public override void OnSuccess(AspectNetAttributeContext context)
        => GetHandler(context)?.OnSuccess(context);

    /// <summary>
    /// Publishes the leader invocation's exception to its waiting callers.
    /// </summary>
    /// <param name="context">The context containing the exception.</param>
    public override void OnException(AspectNetAttributeContext context)
        => GetHandler(context)?.OnException(context);

    /// <summary>
    /// Performs cleanup for an in-flight execution that did not complete successfully or exceptionally.
    /// </summary>
    /// <param name="context">The context for the method invocation.</param>
    public override void OnExit(AspectNetAttributeContext context)
        => GetHandler(context)?.OnExit(context);

    private static ISingleFlightHandler? GetHandler(AspectNetAttributeContext context)
        => context.Data.TryGetValue(HandlerDataKey, out var handler) ? handler as ISingleFlightHandler : null;
}
