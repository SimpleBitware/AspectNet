namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Provides context information for aspect method executions.
/// </summary>
/// <remarks>
/// Contains details about the current member invocation and allows an aspect to modify its return value,
/// exception, or execution.
/// </remarks>
public sealed class AspectNetAttributeContext
{
    private Dictionary<ServiceCacheKey, object>? serviceCache = new(ServiceCacheKeyComparer.Instance);
    
    /// <summary>
    /// Gets or sets the service provider for this invocation context.
    /// </summary>
    /// <remarks>
    /// It falls back to the global provider registered via <see cref="SimpleBitware.AspectNet.Abstractions.Extensions.DependencyInjection.ServiceProviderExtensions.UseAspectNet"/>.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/> if no provider has been registered.</value>
    public IServiceProvider? ServiceProvider
    {
        get => field ?? AspectNetDependencyInjection.ServiceProvider;
        set;
    }
    
    /// <summary>
    /// Gets the instance containing the decorated member.
    /// </summary>
    /// <remarks>This value is <see langword="null"/> when the decorated member is static.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public object? Instance { get; init; }
    
    /// <summary>
    /// Gets the type containing the decorated member.
    /// </summary>
    public required Type ClassType { get; init; }
    
    /// <summary>
    /// Gets the name of the decorated method, property, or constructor.
    /// </summary>
    public required string MemberName { get; init; }
    
    /// <summary>
    /// Gets the return type of the decorated member.
    /// </summary>
    /// <remarks>This value is <see langword="null"/> for constructors and members that return <see langword="void"/>.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public Type? ReturnType { get; init; }
    
    /// <summary>
    /// Gets the parameters, their declared types, and their values.
    /// </summary>
    /// <value>Defaults to an empty dictionary.</value>
    public Dictionary<string, AspectNetParameterInfo> Parameters { get; init; } = [];
    
    /// <summary>
    /// Gets or sets the exception associated with the decorated member.
    /// </summary>
    /// <remarks>
    /// Set this property to a different exception to replace the original exception, or to <see langword="null"/>
    /// to suppress it.
    /// </remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public Exception? Exception { get; set; }
    
    /// <summary>
    /// Gets or sets the return value of the decorated member.
    /// </summary>
    /// <remarks>If this property is <see langword="null"/>, the member returns the default value of its return type.</remarks>
    /// <value>Defaults to <see langword="null"/>.</value>
    public object? ReturnValue { get; set; }
    
    /// <summary>
    /// Gets or sets a value indicating whether to skip the execution of the decorated member's body.
    /// </summary>
    /// <remarks>
    /// This property is effective only when set during <see cref="AbstractAspectNetAttribute.OnEntry"/>.
    /// When it is <see langword="true"/>, <see cref="ReturnValue"/> is used, or the member's default return value
    /// is returned when <see cref="ReturnValue"/> is <see langword="null"/>.
    /// </remarks>
    /// <value>Defaults to <see langword="false"/>.</value>
    public bool SkipMethodExecution { get; set; }
    
    /// <summary>
    /// Gets data bag shared between aspect lifecycle calls for the same execution.
    /// </summary>
    /// <remarks>
    /// Use this collection to pass state between <see cref="AbstractAspectNetAttribute.OnEntry"/>,
    /// <see cref="AbstractAspectNetAttribute.OnSuccess"/>, <see cref="AbstractAspectNetAttribute.OnException"/>,
    /// and <see cref="AbstractAspectNetAttribute.OnExit"/>.
    /// </remarks>
    /// <value>Defaults to an empty dictionary.</value>
    public Dictionary<string, object?> Data { get; init; } = [];
    
    /// <summary>
    /// Attempts to resolve an optional service of type <typeparamref name="T"/> from
    /// <see cref="ServiceProvider"/>, caching non-null results for this context and provider instance.
    /// </summary>
    /// <typeparam name="T">The type of service to resolve.</typeparam>
    /// <returns>The cached or resolved service, or <see langword="null"/> if it is unavailable.</returns>
    public T? GetCachedService<T>() where T : class
    {
        var provider = ServiceProvider;
        if (provider is null)
            return null;

        var cache = serviceCache;
        var key = new ServiceCacheKey(typeof(T), provider);

        if (cache is not null && cache.TryGetValue(key, out var cached) && cached is T cachedService)
            return cachedService;

        var resolved = provider.GetService(typeof(T));
        if (resolved is null)
            return null;

        serviceCache ??= new Dictionary<ServiceCacheKey, object>(ServiceCacheKeyComparer.Instance);
        serviceCache[key] = resolved;

        return (T)resolved;
    }

    /// <summary>
    /// Clears cached service entries, optionally only for a specific <see cref="IServiceProvider"/>.
    /// </summary>
    /// <param name="provider">The provider whose entries are cleared, or <see langword="null"/> to clear all entries.</param>
    public void ClearServiceCache(IServiceProvider? provider = null)
    {
        if (serviceCache is null)
            return;

        if (provider is null)
        {
            serviceCache.Clear();
            return;
        }

        var keysToRemove = serviceCache
            .Where(entry => ReferenceEquals(entry.Key.Provider, provider))
            .Select(x => x.Key)
            .ToArray();

        foreach (var key in keysToRemove)
            serviceCache.Remove(key);
    }
}
