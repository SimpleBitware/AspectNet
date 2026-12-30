using SimpleBitware.AspectNet.Aspects.Cache.Extensions;

namespace SimpleBitware.AspectNet.Aspects.Cache.Runtime;

internal sealed class BoundedCache(int sizeLimit, long maxMemoryBytes)
{
    private readonly object syncRoot = new();
    private readonly Dictionary<object, LinkedListNode<BoundedCacheEntry>> entries = new();
    private readonly LinkedList<BoundedCacheEntry> insertionOrder = new(); // First = oldest, Last = newest
    private long currentMemoryBytes;

    public bool TryGetValue(object key, out object? value)
    {
        lock (syncRoot)
        {
            if (!entries.TryGetValue(key, out var node))
            {
                value = null;
                return false;
            }

            if (node.Value.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            {
                RemoveNode(node);
                value = null;
                return false;
            }

            value = node.Value.Value;
            return true;
        }
    }

    public void Set(object key, object? value, TimeSpan duration)
    {
        var sizeBytes = value.EstimateSizeInBytes();
        if (sizeBytes > maxMemoryBytes)
        {
            throw new InvalidOperationException(
                $"Cannot cache entry for key '{key}' because its estimated size ({sizeBytes} bytes) " +
                $"exceeds the configured {nameof(CacheAttribute.MemoryLimit)} limit ({maxMemoryBytes} bytes).");
        }

        var expiresAtUtc = DateTimeOffset.UtcNow.Add(duration);

        lock (syncRoot)
        {
            RemoveExpiredEntries();

            if (entries.TryGetValue(key, out var existingNode))
            {
                currentMemoryBytes -= existingNode.Value.SizeBytes;
                insertionOrder.Remove(existingNode);
                entries.Remove(key);
            }

            while (insertionOrder.First is not null &&
                   (entries.Count + 1 > sizeLimit || currentMemoryBytes + sizeBytes > maxMemoryBytes))
            {
                RemoveNode(insertionOrder.First);
            }

            var entry = new BoundedCacheEntry(key, value, sizeBytes, expiresAtUtc);
            var node = insertionOrder.AddLast(entry);
            entries[key] = node;
            currentMemoryBytes += sizeBytes;
        }
    }

    private void RemoveExpiredEntries()
    {
        var now = DateTimeOffset.UtcNow;
        var current = insertionOrder.First;
        while (current is not null)
        {
            var next = current.Next;
            if (current.Value.ExpiresAtUtc <= now)
                RemoveNode(current);

            current = next;
        }
    }

    private void RemoveNode(LinkedListNode<BoundedCacheEntry> node)
    {
        insertionOrder.Remove(node);
        entries.Remove(node.Value.Key);
        currentMemoryBytes -= node.Value.SizeBytes;
    }
}
