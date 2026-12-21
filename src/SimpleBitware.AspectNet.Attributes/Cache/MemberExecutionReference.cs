using System.Runtime.CompilerServices;

namespace SimpleBitware.AspectNet.Attributes.Cache;

public readonly struct MemberExecutionReference : IEquatable<MemberExecutionReference>
{
    private readonly Type classType;
    private readonly string memberName;
    private readonly Type? returnType;
    private readonly object? instance;
    private readonly string[] parameterNames;
    private readonly object?[] parameterValues;
    private readonly int hashCode;

    private MemberExecutionReference(
        Type classType,
        string memberName,
        Type? returnType,
        object? instance,
        string[] parameterNames,
        object?[] parameterValues,
        int hashCode)
    {
        this.classType = classType;
        this.memberName = memberName;
        this.returnType = returnType;
        this.instance = instance;
        this.parameterNames = parameterNames;
        this.parameterValues = parameterValues;
        this.hashCode = hashCode;
    }

    public static MemberExecutionReference Create(
        Type classType,
        string memberName,
        Type? returnType,
        object? instance,
        Dictionary<string, object?> parameters)
    {
        var hash = 17;
        unchecked
        {
            hash = (hash * 31) + classType.GetHashCode();
            hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(memberName);
            hash = (hash * 31) + (returnType?.GetHashCode() ?? 0);
            hash = (hash * 31) + (instance is null ? 0 : RuntimeHelpers.GetHashCode(instance));
        }

        if (parameters.Count == 0)
        {
            return new MemberExecutionReference(
                classType,
                memberName,
                returnType,
                instance,
                [],
                [],
                hash);
        }

        var names = new List<string>(parameters.Count);
        var values = new List<object?>(parameters.Count);

        foreach (var kvp in parameters.Where(kvp => kvp.Value is not CancellationToken))
        {
            names.Add(kvp.Key);
            values.Add(kvp.Value);

            unchecked
            {
                hash = (hash * 31) + StringComparer.Ordinal.GetHashCode(kvp.Key);
                hash = (hash * 31) + (kvp.Value is null ? 0 : EqualityComparer<object>.Default.GetHashCode(kvp.Value));
            }
        }

        return new MemberExecutionReference(
            classType,
            memberName,
            returnType,
            instance,
            [.. names],
            [.. values],
            hash);
    }

    public bool Equals(MemberExecutionReference other)
    {
        if (hashCode != other.hashCode)
            return false;

        if (classType != other.classType ||
            returnType != other.returnType ||
            !StringComparer.Ordinal.Equals(memberName, other.memberName) ||
            !ReferenceEquals(instance, other.instance))
        {
            return false;
        }

        if (parameterValues.Length != other.parameterValues.Length)
            return false;

        for (var i = 0; i < parameterValues.Length; i++)
        {
            if (!StringComparer.Ordinal.Equals(parameterNames[i], other.parameterNames[i]))
                return false;

            if (!EqualityComparer<object?>.Default.Equals(parameterValues[i], other.parameterValues[i]))
                return false;
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is MemberExecutionReference other && Equals(other);

    public override int GetHashCode() => hashCode;
    
    public override string ToString() => $"{classType}.{memberName}({string.Join(", ", parameterNames)})";
}
