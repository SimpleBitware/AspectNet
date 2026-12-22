using Mono.Cecil.Cil;

namespace SimpleBitware.AspectNet.Cecil.Builders;

/// <summary>
/// Represents a set of IL instructions that can be inserted into a method body during weaving.
/// </summary>
/// <remarks>
/// This immutable class serves as the output of various builder classes, encapsulating
/// the IL instructions that have been generated through the fluent builder pattern.
/// </remarks>
internal class InstructionSet
{
    /// <summary>
    /// Gets the array of IL instructions.
    /// </summary>
    /// <value>Defaults to an empty array of <see cref="Instruction"/> objects.</value>
    public Instruction[] Instructions { get; init; } = [];
}
