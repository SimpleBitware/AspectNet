namespace SimpleBitware.AspectNet.Abstractions.DependencyInjection;

internal sealed record ScopeEntry(IServiceProvider Provider, ScopeEntry? Previous);
