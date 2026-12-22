using System.Collections.Concurrent;
using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Attributes.Extensions;

namespace SimpleBitware.AspectNet.Attributes;

/// <summary>
/// Caches the results of methods and property getters.
/// </summary>
/// <remarks>
/// Cache entries are keyed by exact parameter values and expire after the configured duration.
/// <see cref="CancellationToken"/> parameters are ignored.
/// </remarks>
/// <example>
/// <code>
/// [Cache(Duration = "00:05:00")]
/// public Product GetProduct(int id) => LoadProduct(id);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class CacheAttribute : AbstractAspectNetAttribute
{
    private static readonly ConcurrentDictionary<string, MemoryCache> Caches = new();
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
            field = value;
        }
    } = "00:15:00";
    
    /// <summary>
    /// Gets or sets the maximum number of cached entries for each decorated method or property.
    /// </summary>
    /// <remarks>Each cached entry has a size of one; <see cref="int.MaxValue"/> disables the size limit.</remarks>
    /// <value>Defaults to <see cref="int.MaxValue"/>.</value>
    public int SizeLimit 
    {
        get => field;
        set
        {
            if(value <= 0)
                throw new ArgumentException("Limit must be greater than zero.");
                
            field = value;
        }
    } = int.MaxValue;
    
    public override void OnEntry(AspectNetAttributeContext context)
    {
        if (!context.IsCacheable())
            return;

        var memberUniqueIdentifier = context.GetMemberUniqueIdentifier();
        var cache = Caches.GetOrAdd(
            memberUniqueIdentifier,
            _ => new MemoryCache(new MemoryCacheOptions
            {
                SizeLimit = SizeLimit == int.MaxValue ? null : SizeLimit
            }));

        var cacheKey = context.GetUniqueMethodExecutionReference();
        if (cache.TryGetValue(cacheKey, out var cachedValue))
        {
            context.ReturnValue = cachedValue;
            context.SkipMethodExecution = true;
            return;
        }

        context.Data[PendingCacheWriteDataKey] = new PendingCacheWrite(cache, cacheKey, duration, context.ReturnType!);
    }

    public override void OnSuccess(AspectNetAttributeContext context)
    {
        if (!context.Data.TryGetValue(PendingCacheWriteDataKey, out var pendingValue) ||
            pendingValue is not PendingCacheWrite pending)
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

    public override void OnException(AspectNetAttributeContext context)
    {
        context.Data.Remove(PendingCacheWriteDataKey);
    }

    public override void OnExit(AspectNetAttributeContext context)
    {
        context.Data.Remove(PendingCacheWriteDataKey);
    }

    private static void Store(PendingCacheWrite pending, object? value)
    {
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = pending.Duration,
            Size = 1
        };

        pending.Cache.Set(pending.Key, value, options);
    }
}
