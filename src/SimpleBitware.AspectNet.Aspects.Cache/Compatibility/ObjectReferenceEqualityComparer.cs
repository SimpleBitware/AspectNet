using System.Runtime.CompilerServices;

namespace SimpleBitware.AspectNet.Aspects.Cache.Compatibility;

internal sealed class ObjectReferenceEqualityComparer : IEqualityComparer<object>
{
    public static readonly ObjectReferenceEqualityComparer Instance = new();

    public new bool Equals(object? x, object? y) => ReferenceEquals(x, y);

    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
}
