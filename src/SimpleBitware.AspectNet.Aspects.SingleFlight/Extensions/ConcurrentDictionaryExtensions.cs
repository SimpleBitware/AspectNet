using System.Collections.Concurrent;

namespace SimpleBitware.AspectNet.Aspects.SingleFlight.Extensions;

internal static class ConcurrentDictionaryExtensions
{
    public static bool TryRemoveWhenMatch<TKey, TValue>(
        this ConcurrentDictionary<TKey, TValue> dictionary,
        TKey key,
        TValue value)
    {
        if (dictionary is null)
            throw new ArgumentNullException(nameof(dictionary));

        return ((ICollection<KeyValuePair<TKey, TValue>>)dictionary)
            .Remove(new KeyValuePair<TKey, TValue>(key, value));
    }
}
