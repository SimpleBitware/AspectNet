namespace SimpleBitware.AspectNet.Abstractions.DependencyInjection;

internal sealed record ScopeEntry(int Id, IServiceProvider Provider, ScopeEntry? Previous);
