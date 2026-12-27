namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Represents the runtime type, value, and passing semantics of a method parameter.
/// </summary>
/// <param name="type">The declared type of the parameter.</param>
/// <param name="parameterValue">The value passed for the parameter.</param>
/// <param name="kind">The parameter passing kind.</param>
public sealed class AspectNetParameterInfo(
    Type type,
    object? parameterValue = null,
    ParameterKind kind = ParameterKind.Value)
{
    /// <summary>
    /// Gets the declared type of the parameter.
    /// </summary>
    public Type Type { get; init; } = type;

    /// <summary>
    /// Gets or sets the value passed for the parameter.
    /// </summary>
    public object? ParameterValue { get; init; } = parameterValue;

    /// <summary>
    /// Gets the parameter passing kind (<c>Value</c>, <c>Ref</c>, <c>Out</c>, or <c>In</c>).
    /// </summary>
    public ParameterKind Kind { get; init; } = kind;
}
