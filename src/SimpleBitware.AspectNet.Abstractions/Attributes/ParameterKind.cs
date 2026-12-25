namespace SimpleBitware.AspectNet.Abstractions.Attributes;

/// <summary>
/// Specifies how a parameter is passed to the decorated member.
/// </summary>
public enum ParameterKind
{
    /// <summary>
    /// The parameter is passed by value.
    /// </summary>
    Value = 0,

    /// <summary>
    /// The parameter is passed by reference.
    /// </summary>
    Ref = 1,

    /// <summary>
    /// The parameter is an output parameter.
    /// </summary>
    Out = 2,

    /// <summary>
    /// The parameter is passed by read-only reference.
    /// </summary>
    In = 3
}
