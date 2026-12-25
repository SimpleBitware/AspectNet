using SimpleBitware.AspectNet.Abstractions.Attributes;

namespace SimpleBitware.AspectNet.Abstractions.Extensions;

public static class AspectNetAttributeContextExtensions
{
    /// <summary>
    /// Resolves a required service of type <typeparamref name="T"/> from <see cref="AspectNetAttributeContext.ServiceProvider"/>,
    /// caching the resolved instance in <see cref="AspectNetAttributeContext.Data"/> for the current invocation context.
    /// </summary>
    /// <typeparam name="T">The non-nullable type of the service to resolve.</typeparam>
    /// <param name="context">The current aspect execution context.</param>
    /// <returns>The resolved service instance of type <typeparamref name="T"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <typeparamref name="T"/> does not have a valid <see cref="Type.FullName"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <see cref="AspectNetAttributeContext.ServiceProvider"/> is <see langword="null"/>
    /// or when no service of type <typeparamref name="T"/> is registered.
    /// </exception>
    public static T GetCachedService<T>(this AspectNetAttributeContext context) 
        where T : notnull
    {
        var keyName = typeof(T).FullName
                      ?? throw new ArgumentNullException(nameof(T));

        if (context.Data.TryGetValue(keyName, out var cached) && cached is T cachedService)
            return cachedService;

        var provider = context.ServiceProvider
                       ?? throw new InvalidOperationException($"Context ServiceProvider is null .");

        var resolved = provider.GetService(typeof(T))
                       ?? throw new InvalidOperationException($"Service of type {typeof(T)} not found in the service provider.");

        context.Data[keyName] = resolved;
        return (T)resolved;
    }
}
