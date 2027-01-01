using System.Globalization;
using System.Text;
using System.Text.Json;
using CommunityToolkit.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Aspects.DistributedCache.Runtime;
using SimpleBitware.AspectNet.Aspects.DistributedCache.Extensions;

namespace SimpleBitware.AspectNet.Aspects;

/// <summary>
/// Caches method and property getter results in the configured distributed cache.
/// </summary>
/// <remarks>
/// Cache entries are keyed by the member and its parameter values, serialized as JSON, and expire after the configured duration.
/// Configure AspectNet with a service provider that supplies an <see cref="IDistributedCache"/>.
/// <see cref="CancellationToken"/> parameter values are ignored.
/// </remarks>
/// <example>
/// <code>
/// [DistributedCache(Duration = "00:05:00", KeyPrefix = "products:")]
/// public Product GetProduct(int id) => LoadProduct(id);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property)]
public sealed class DistributedCacheAttribute : AbstractAspectNetAttribute
{
    private const string DefaultKeyPrefix = "SimpleBitware_AspectNet:";
    private const string PendingCacheWriteDataKey = nameof(DistributedCacheAttribute);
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
    /// Gets or sets the prefix prepended to distributed cache keys.
    /// </summary>
    /// <value>Defaults to <c>AspectNet:</c>.</value>
    public string KeyPrefix
    {
        get => field;
        set => field = value ?? throw new ArgumentNullException(nameof(value));
    } = DefaultKeyPrefix;

    /// <summary>
    /// Reads the distributed cache and skips execution when a result is found.
    /// </summary>
    /// <remarks>
    /// The cache key combines <see cref="KeyPrefix"/> with a hash of the declaring class, member name,
    /// return type, parameter signature, and parameter values serialized as JSON. Parameter names,
    /// declared and runtime types, and passing kinds are included; <see cref="CancellationToken"/>
    /// values are excluded, although their declarations remain part of the member signature.
    /// The object instance is not included, so matching calls on different instances share entries.
    /// On a cache miss, a successful result is stored for the configured <see cref="Duration"/>.
    /// </remarks>
    /// <param name="context">The context containing the member and its arguments.</param>
    /// <exception cref="InvalidOperationException">No <see cref="IDistributedCache"/> is registered.</exception>
    public override void OnEntry(AspectNetAttributeContext context)
    {
        if (context.ReturnType is not { } returnType || !returnType.IsDistributedCacheable())
            return;

        var cache = context.ServiceProvider?.GetService(typeof(IDistributedCache)) as IDistributedCache
            ?? throw new InvalidOperationException($"No {nameof(IDistributedCache)} is available from the AspectNet service provider.");
        var valueType = returnType.GetDistributedCacheValueType();
        var key = context.GetDistributedCacheKey(KeyPrefix);
        var cachedBytes = cache.Get(key);

        if (cachedBytes is not null)
        {
            context.ReturnValue = JsonSerializer.Deserialize(Encoding.UTF8.GetString(cachedBytes), valueType);
            context.SkipMethodExecution = true;
            return;
        }

        context.Data[PendingCacheWriteDataKey] = new PendingDistributedCacheWrite(cache, key, duration, valueType);
    }

    /// <summary>
    /// Serializes and stores the successful invocation result.
    /// </summary>
    /// <param name="context">The context containing the result to cache.</param>
    public override void OnSuccess(AspectNetAttributeContext context)
    {
        if (!context.Data.TryGetValue(PendingCacheWriteDataKey, out var pendingValue) ||
            pendingValue is not PendingDistributedCacheWrite pending)
        {
            return;
        }

        var serializedValue = JsonSerializer.Serialize(context.ReturnValue, pending.ValueType);
        pending.Cache.Set(
            pending.Key,
            Encoding.UTF8.GetBytes(serializedValue),
            new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = pending.Duration });
    }

    /// <summary>
    /// Discards the pending cache write when the invocation fails.
    /// </summary>
    /// <param name="context">The context containing the pending cache write.</param>
    public override void OnException(AspectNetAttributeContext context) => context.Data.Remove(PendingCacheWriteDataKey);

    /// <summary>
    /// Removes any remaining pending cache write from the invocation context.
    /// </summary>
    /// <param name="context">The context containing the pending cache write.</param>
    public override void OnExit(AspectNetAttributeContext context) => context.Data.Remove(PendingCacheWriteDataKey);
}
