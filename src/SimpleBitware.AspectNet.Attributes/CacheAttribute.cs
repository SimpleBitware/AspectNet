using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using CommunityToolkit.Diagnostics;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Attributes.Extensions;

namespace SimpleBitware.AspectNet.Attributes;

/// <summary>
/// Caches the results of methods and property getters.
/// </summary>
/// <remarks>
/// Cache entries are keyed by exact parameter values and expire after the configured duration.
/// <see cref="CancellationToken"/> parameter values are ignored.
/// </remarks>
/// <example>
/// <code>
/// [Cache(Duration = "00:05:00", SizeLimit = 100, MemoryLimit = 1024 * 1024)]
/// public Product GetProduct(int id) => LoadProduct(id);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class CacheAttribute : AbstractAspectNetAttribute
{
    private static readonly ConcurrentDictionary<string, BoundedCache> SharedCaches = new();
    private static readonly ConditionalWeakTable<object, ConcurrentDictionary<string, BoundedCache>> InstanceCaches = new();
    private const string PendingCacheWriteDataKey = nameof(CacheAttribute);
    private TimeSpan duration = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Gets or sets the cache entry lifetime.
    /// </summary>
    /// <remarks>The duration is parsed using the invariant culture and applied as an absolute expiration.</remarks>
    /// <value>Defaults to <c>00:15:00</c>.</value>
    public string Duration
    {
        get => field;
        set
        {
            duration = TimeSpan.Parse(value, CultureInfo.InvariantCulture);
            Guard.IsGreaterThan(duration, TimeSpan.Zero, nameof(value));

            field = value;
        }
    } = "00:15:00";

    /// <summary>
    /// Gets or sets the maximum number of cached entries for each decorated method or property.
    /// </summary>
    /// <remarks>When exceeded, the oldest entries are evicted. <see cref="int.MaxValue"/> disables the count limit.</remarks>
    /// <value>Defaults to <see cref="int.MaxValue"/>.</value>
    public int SizeLimit
    {
        get => field;
        set
        {
            Guard.IsGreaterThan(value, 0);

            field = value;
        }
    } = int.MaxValue;

    /// <summary>
    /// Gets or sets the cache policy.
    /// </summary>
    /// <remarks>
    /// Use <see cref="Cache.CachePolicy.PerClass"/> to share the member cache limits across all instances.
    /// Use <see cref="Cache.CachePolicy.PerInstance"/> to enforce the member cache limits per instance. It works only for non-static members.
    /// </remarks>
    public CachePolicy CachePolicy { get; set; } = CachePolicy.PerClass;

    /// <summary>
    /// Gets or sets the maximum estimated memory footprint (in bytes) of cached entries
    /// for each decorated method or property.
    /// </summary>
    /// <remarks>
    /// When exceeded, the oldest entries are evicted. If a single entry exceeds this limit,
    /// an <see cref="InvalidOperationException"/> is thrown.
    /// <see cref="long.MaxValue"/> disables the memory limit.
    /// </remarks>
    /// <value>Defaults to <see cref="long.MaxValue"/>.</value>
    public long MemoryLimit
    {
        get => field;
        set
        {
            Guard.IsGreaterThan(value, 0);

            field = value;
        }
    } = long.MaxValue;

    /// <summary>
    /// Looks up the invocation in the cache and skips execution on a hit.
    /// </summary>
    /// <remarks>
    /// The in-process cache identifies entries by the declaring class, member name, return type,
    /// parameter signature, and parameter values. Values are compared using their equality implementations;
    /// <see cref="CancellationToken"/> values are excluded, although their declarations remain part
    /// of the member signature.
    /// <see cref="Cache.CachePolicy.PerClass"/> shares entries across instances, whereas
    /// <see cref="Cache.CachePolicy.PerInstance"/> separates them by object identity for instance members.
    /// On a miss, a successful result is stored for the configured <see cref="Duration"/>, subject to
    /// <see cref="SizeLimit"/> and <see cref="MemoryLimit"/>. Void and non-generic <see cref="Task"/>
    /// return types are not cached.
    /// </remarks>
    /// <param name="context">The context containing the member and its arguments.</param>
    public override void OnEntry(AspectNetAttributeContext context)
    {
        if (!context.IsCacheable())
            return;

        var cache = GetCache(context);
        var cacheKey = context.GetUniqueMethodExecutionReference(CachePolicy);
        if (cache.TryGetValue(cacheKey, out var cachedValue))
        {
            context.ReturnValue = cachedValue;
            context.SkipMethodExecution = true;
            return;
        }

        context.Data[PendingCacheWriteDataKey] = new PendingCacheWrite(cache, cacheKey, duration, context.ReturnType!);
    }

    /// <summary>
    /// Stores the successful invocation result in the cache when a write is pending.
    /// </summary>
    /// <param name="context">The context containing the result to cache.</param>
    public override void OnSuccess(AspectNetAttributeContext context)
    {
        if (!context.Data.TryGetValue(PendingCacheWriteDataKey, out var pendingValue) || pendingValue is not PendingCacheWrite pending)
            return;

        var returnValue = context.ReturnValue;

        if (returnValue is Task task && pending.ReturnType.IsGenericTask())
        {
            if (task.Status == TaskStatus.RanToCompletion)
            {
                Store(pending, returnValue);
            }
            else if (!task.IsCompleted)
            {
                task.ContinueWith(
                    completedTask =>
                    {
                        if (completedTask.Status == TaskStatus.RanToCompletion)
                            Store(pending, completedTask);
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.OnlyOnRanToCompletion | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }

            return;
        }

        Store(pending, returnValue);
    }

    /// <summary>
    /// Discards the pending cache write when the invocation fails.
    /// </summary>
    /// <param name="context">The context containing the pending cache write.</param>
    public override void OnException(AspectNetAttributeContext context)
    {
        context.Data.Remove(PendingCacheWriteDataKey);
    }

    /// <summary>
    /// Removes any remaining pending cache write from the invocation context.
    /// </summary>
    /// <param name="context">The context containing the pending cache write.</param>
    public override void OnExit(AspectNetAttributeContext context)
    {
        context.Data.Remove(PendingCacheWriteDataKey);
    }

    private BoundedCache GetCache(AspectNetAttributeContext context)
    {
        var memberUniqueIdentifier = context.GetMemberUniqueIdentifier();

        if (CachePolicy != CachePolicy.PerInstance || context.Instance is null)
            return SharedCaches.GetOrAdd(memberUniqueIdentifier, _ => new BoundedCache(SizeLimit, MemoryLimit));
        
        var perInstanceCaches = InstanceCaches.GetValue(
            context.Instance,
            static _ => new ConcurrentDictionary<string, BoundedCache>());

        return perInstanceCaches.GetOrAdd(
            memberUniqueIdentifier,
            _ => new BoundedCache(SizeLimit, MemoryLimit));
    }

    private static void Store(PendingCacheWrite pending, object? value)
    {
        pending.Cache.Set(pending.Key, value, pending.Duration);
    }
}
