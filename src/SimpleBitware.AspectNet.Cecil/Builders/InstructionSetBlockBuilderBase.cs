using Mono.Cecil;
using Mono.Cecil.Cil;
using SimpleBitware.AspectNet.Cecil.Extensions;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Builders;

/// <summary>
/// Abstract base class for building instruction blocks with support for variables, exception handlers, and nested blocks.
/// </summary>
/// <remarks>
/// Extends <see cref="InstructionSetBuilderBase{TBuilder}"/> with additional capabilities for managing
/// variables, exception handlers, and nested instruction blocks. This class is used as the foundation
/// for more specialized builders like <see cref="InstructionsSetBlockBuilder"/> and <see cref="MethodBodyBuilder"/>.
/// </remarks>
internal abstract class InstructionSetBlockBuilderBase<TBuilder>(MethodDefinition method, ILProcessor processor, ModuleCache moduleCache)
    : InstructionSetBuilderBase<TBuilder>(method, processor, moduleCache)
    where TBuilder : InstructionSetBlockBuilderBase<TBuilder>
{
    /// <summary>
    /// Adds an instance variable block with an instance of type T created by the provided function.
    /// </summary>
    /// <typeparam name="T">The type of instance to create.</typeparam>
    /// <param name="function">A function that receives an <see cref="InstanceVariableBuilder"/> initialized with a new instance of T.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    public TBuilder AddInstanceVariable<T>(Func<InstanceVariableBuilder, InstructionSet> function)
    {
        var instructionSet = function(new InstanceVariableBuilder(Method, Processor, ModuleCache).CreateInstance<T>());
        Instructions.AddRange(instructionSet.Instructions);
        return (TBuilder)this;
    }

    /// <summary>
    /// Adds an instance variable block built by the provided function.
    /// </summary>
    /// <param name="function">A function that receives an <see cref="InstanceVariableBuilder"/> and returns an instruction set.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    public TBuilder SetVariable(Func<InstanceVariableBuilder, InstructionSet> function)
    {
        var instructionSet = function(new InstanceVariableBuilder(Method, Processor, ModuleCache));
        Instructions.AddRange(instructionSet.Instructions);
        return (TBuilder)this;
    }

    /// <summary>
    /// Adds a variable definition to the method body.
    /// </summary>
    /// <param name="variableDefinition">The variable to add, or null to skip addition.</param>
    /// <param name="function"></param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If <paramref name="variableDefinition"/> is null, this method has no effect.
    /// </remarks>
    public TBuilder AddVariable(VariableDefinition? variableDefinition, Func<InstanceVariableBuilder, InstructionSet>? function = null)
    {
        if (variableDefinition is not null && !Method.Body.Variables.Contains(variableDefinition))
            Method.Body.Variables.Add(variableDefinition);

        if (function is not null)
        {
            var instructionSet = function(new InstanceVariableBuilder(Method, Processor, ModuleCache));
            Instructions.AddRange(instructionSet.Instructions);
        }

        return (TBuilder)this;
    }

    /// <summary>
    /// Assigns default value to the specified variable.
    /// </summary>
    /// <param name="variableDefinition">The variable to be set.</param>
    /// <param name="typeReference">The type reference for initialization.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If <paramref name="variableDefinition"/> is null, this method has no effect.
    /// Uses the <c>initobj</c> IL instruction to initialize value types to their default values.
    /// </remarks>
    public TBuilder AssignDefaultValueToVariable(VariableDefinition? variableDefinition, TypeReference typeReference)
    {
        if (variableDefinition == null)
            return (TBuilder)this;

        if (typeReference.GetElementType().IsGenericTask())
        {
            var genericTask = (GenericInstanceType)typeReference;
            var baseInnerT = genericTask.GenericArguments[0];

            var innerT = baseInnerT;
            if (baseInnerT.IsGenericParameter)
            {
                var gp = (GenericParameter)baseInnerT;

                switch (gp.Type)
                {
                    // Bounds check for Class-level generics (!0)
                    case GenericParameterType.Type:
                    {
                        if (gp.Position < Method.DeclaringType.GenericParameters.Count)
                        {
                            innerT = Method.DeclaringType.GenericParameters[gp.Position];
                        }

                        break;
                    }
                    // Bounds check for Method-level generics (!!0)
                    case GenericParameterType.Method:
                    {
                        if (gp.Position < Method.GenericParameters.Count)
                        {
                            innerT = Method.GenericParameters[gp.Position];
                        }

                        break;
                    }
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }

            // Create 'default(T)' on stack
            var tempDefault = new VariableDefinition(innerT);
            Method.Body.Variables.Add(tempDefault);

            Instructions.Add(Processor.Create(OpCodes.Ldloca, tempDefault));
            Instructions.Add(Processor.Create(OpCodes.Initobj, innerT));
            Instructions.Add(Processor.Create(OpCodes.Ldloc, tempDefault));

            // Call Task.FromResult<T>(innerT)
            var fromResultMethod = Method.Module.ImportTaskFromResult(innerT);
            Instructions.Add(Processor.Create(OpCodes.Call, fromResultMethod));

            // Store the Task<T> object
            Instructions.Add(Processor.Create(OpCodes.Stloc, variableDefinition));
        }
        else
        {
            // Standard non-Task fallback (works for ValueTask, Task, and simple types)
            Instructions.Add(Processor.Create(OpCodes.Ldloca, variableDefinition));
            Instructions.Add(Processor.Create(OpCodes.Initobj, typeReference));
        }

        return (TBuilder)this;
    }

    /// <summary>
    /// Adds a collection of IL instructions to the instruction set.
    /// </summary>
    /// <param name="instructionItems">The instructions to add.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    public TBuilder AddInstructions(IEnumerable<Instruction> instructionItems)
    {
        Instructions.AddRange(instructionItems);
        return (TBuilder)this;
    }

    /// <summary>
    /// Adds instructions from an existing instruction set.
    /// </summary>
    /// <param name="instructionSet">The instruction set containing instructions to add.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    private TBuilder AddInstructions(InstructionSet instructionSet)
    {
        Instructions.AddRange(instructionSet.Instructions);
        return (TBuilder)this;
    }

    public Instruction CreateEmptyInstruction()
    {
        return Processor.Create(OpCodes.Nop);
    }
}
