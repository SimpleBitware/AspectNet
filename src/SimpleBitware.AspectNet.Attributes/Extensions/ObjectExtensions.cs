using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using SimpleBitware.AspectNet.Attributes.Compatibility;

namespace SimpleBitware.AspectNet.Attributes.Extensions;

internal static class ObjectExtensions
{
    private static readonly int PointerSize = IntPtr.Size;
    private static readonly int ObjectHeaderSize = PointerSize * 2;

    private static readonly ConcurrentDictionary<Type, FieldInfo[]> InstanceFieldsCache = new();
    private static readonly ConcurrentDictionary<Type, long> ValueTypeSizeCache = new();

    public static long EstimateSizeInBytes(this object? value)
    {
        if (value is null)
            return 0;

        return value switch
        {
            byte[] bytes => AlignToPointerSize(ObjectHeaderSize + PointerSize + bytes.LongLength),
            string s => AlignToPointerSize(ObjectHeaderSize + sizeof(int) + (s.Length * (long)sizeof(char)) + sizeof(char)),
            bool or byte or sbyte => 1L,
            short or ushort or char => 2L,
            int or uint or float => 4L,
            long or ulong or double or DateTime or TimeSpan => 8L,
            decimal or Guid => 16L,
            _ => value.EstimateObjectSize()
        };
    }

    public static long EstimateObjectSize(this object value)
    {
        var visited = new HashSet<object>(ObjectReferenceEqualityComparer.Instance);
        return EstimateObject(value, visited);
    }

    private static long EstimateObject(object obj, HashSet<object> visited)
    {
        var type = obj.GetType();

        if (obj is string s)
            return AlignToPointerSize(ObjectHeaderSize + sizeof(int) + (s.Length * (long)sizeof(char)) + sizeof(char));

        if (type.IsValueType)
            return AlignToPointerSize(ObjectHeaderSize + GetValueTypeSize(type, obj, visited));

        if (!visited.Add(obj))
            return 0;

        if (obj is Array array)
            return EstimateArray(array, type.GetElementType()!, visited);

        long size = ObjectHeaderSize;

        foreach (var field in GetInstanceFields(type))
        {
            var fieldType = field.FieldType;

            if (fieldType.IsValueType)
            {
                size += GetValueTypeSize(fieldType, field.GetValue(obj), visited);
            }
            else
            {
                size += PointerSize;

                var fieldValue = field.GetValue(obj);
                if (fieldValue is not null)
                    size += EstimateObject(fieldValue, visited);
            }
        }

        return AlignToPointerSize(size);
    }

    private static long EstimateArray(Array array, Type elementType, HashSet<object> visited)
    {
        long size = ObjectHeaderSize + PointerSize;
        if (array.Rank > 1)
            size += array.Rank * sizeof(int) * 2L;

        int length = array.Length;
        if (length == 0)
            return AlignToPointerSize(size);

        if (elementType.IsPrimitive || elementType.IsEnum)
        {
            size += length * GetPrimitiveOrEnumSize(elementType);
            return AlignToPointerSize(size);
        }

        if (elementType.IsValueType)
        {
            for (int i = 0; i < length; i++)
            {
                var item = array.GetValue(i);
                size += GetValueTypeSize(elementType, item, visited);
            }
        }
        else
        {
            size += length * (long)PointerSize;
            for (int i = 0; i < length; i++)
            {
                var item = array.GetValue(i);
                if (item is not null)
                    size += EstimateObject(item, visited);
            }
        }

        return AlignToPointerSize(size);
    }

    private static long GetValueTypeSize(Type type, object? value, HashSet<object> visited)
    {
        if (type.IsPrimitive || type.IsEnum)
            return GetPrimitiveOrEnumSize(type);

        var fields = GetInstanceFields(type);
        bool hasReferences = false;
        foreach (var f in fields)
        {
            if (!f.FieldType.IsValueType)
            {
                hasReferences = true;
                break;
            }
        }

        if (!hasReferences && ValueTypeSizeCache.TryGetValue(type, out var cachedSize))
            return cachedSize;

        long size = 0;
        foreach (var field in fields)
        {
            var fieldType = field.FieldType;
            if (fieldType.IsValueType)
            {
                var fieldVal = value is not null ? field.GetValue(value) : null;
                size += GetValueTypeSize(fieldType, fieldVal, visited);
            }
            else
            {
                size += PointerSize;
                if (value is not null)
                {
                    var fieldVal = field.GetValue(value);
                    if (fieldVal is not null)
                        size += EstimateObject(fieldVal, visited);
                }
            }
        }

        if (size == 0)
            size = 1;

        if (!hasReferences)
            ValueTypeSizeCache.TryAdd(type, size);

        return size;
    }

    private static long GetPrimitiveOrEnumSize(Type type)
    {
        if (type.IsEnum)
            type = Enum.GetUnderlyingType(type);

        if (type == typeof(bool) || type == typeof(byte) || type == typeof(sbyte)) return 1;
        if (type == typeof(short) || type == typeof(ushort) || type == typeof(char)) return 2;
        if (type == typeof(int) || type == typeof(uint) || type == typeof(float)) return 4;
        if (type == typeof(long) || type == typeof(ulong) || type == typeof(double)) return 8;
        if (type == typeof(decimal)) return 16;
        if (type == typeof(IntPtr) || type == typeof(UIntPtr)) return PointerSize;

        return PointerSize;
    }

    private static FieldInfo[] GetInstanceFields(Type type)
    {
        return InstanceFieldsCache.GetOrAdd(type, static t =>
        {
            var fields = new List<FieldInfo>();
            for (var current = t; current is not null && current != typeof(object); current = current.BaseType)
            {
                fields.AddRange(current.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            }
            return fields.ToArray();
        });
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long AlignToPointerSize(long size)
    {
        long mask = PointerSize - 1;
        return (size + mask) & ~mask;
    }
}
