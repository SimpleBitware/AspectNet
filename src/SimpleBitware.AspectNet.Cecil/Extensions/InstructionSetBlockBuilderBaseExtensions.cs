using Mono.Cecil;
using Mono.Cecil.Cil;
using SimpleBitware.AspectNet.Cecil.Builders;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Extensions;

internal static class InstructionSetBlockBuilderBaseExtensions
{
    public static InstructionsSetBlockBuilder AddFinallyBlockForAsyncMethods(
        this InstructionsSetBlockBuilder blockBuilder,
        VariableDefinition aspectVariableDefinition,
        AspectReferences aspectReferences,
        VariableDefinition contextVariableDefinition,
        VariableDefinition catchExecutedVariableDefinition)
    {
        var skipExit = blockBuilder.CreateEmptyInstruction();
        return blockBuilder
            .GoToWhenFalse(catchExecutedVariableDefinition, skipExit)
            .ExecuteInstanceMethod(aspectVariableDefinition, aspectReferences.OnExit, contextVariableDefinition)
            .AddInstructions([skipExit]);
    }

    public static InstructionsSetBlockBuilder AddTryBlockForSyncMethods(
        this InstructionsSetBlockBuilder blockBuilder,
        VariableDefinition? returnValueVariableDefinition,
        VariableDefinition contextVariableDefinition,
        AspectContextReferences contextReferences,
        VariableDefinition aspectVariableDefinition,
        AspectReferences aspectReferences,
        bool isInnermost,
        InstructionSet currentInstructionSet)
    {
        var successLandingInstruction = blockBuilder.CreateEmptyInstruction();
        var skipMethodExecutionLandingInstruction = blockBuilder.CreateEmptyInstruction();
        var oldReturnInstruction = currentInstructionSet.Instructions.LastOrDefault(x => x.OpCode.Code == Code.Ret);
        var sanitizedInnerInstructions = TrimTrailingRet(currentInstructionSet.Instructions);

        if (oldReturnInstruction != null)
            RedirectLogicalBranches(sanitizedInnerInstructions, oldReturnInstruction, successLandingInstruction);

        return blockBuilder
            .GoToWhenTrue(contextVariableDefinition, contextReferences.SkipMethodExecutionGetMethod, skipMethodExecutionLandingInstruction)
            .AddInstructions(sanitizedInnerInstructions)
            .AddInstructions([successLandingInstruction])
            .If(returnValueVariableDefinition != null,
                tryInstructionsBlockBuilder => tryInstructionsBlockBuilder
                    .If(isInnermost, innerInstructionsBlockBuilder =>
                        innerInstructionsBlockBuilder
                            .SetVariable(tryReturnInstanceBlockBuilder =>
                                tryReturnInstanceBlockBuilder
                                    .AssignResultToVariable(returnValueVariableDefinition)
                                    .Build()
                            )
                            .Build()
                    )
                    .SetVariable(assignReturnValueToContextBlockBuilder =>
                        assignReturnValueToContextBlockBuilder
                            .SetObjectProperty(
                                contextVariableDefinition,
                                contextReferences.ReturnValueSetMethod,
                                returnValueVariableDefinition)
                            .Build()
                    )
                    .Build()
            )
            .AddInstructions([skipMethodExecutionLandingInstruction])
            .ExecuteInstanceMethod(aspectVariableDefinition, aspectReferences.OnSuccess, contextVariableDefinition);
    }

    public static InstructionsSetBlockBuilder AddFinallyBlockForSyncMethods(
        this InstructionsSetBlockBuilder blockBuilder,
        VariableDefinition aspectVariableDefinition,
        AspectReferences aspectReferences,
        VariableDefinition contextVariableDefinition,
        AspectContextReferences contextReferences,
        TypeReference returnTypeReference,
        VariableDefinition? returnValueVariableDefinition)
    {
        return blockBuilder
            .ExecuteInstanceMethod(aspectVariableDefinition, aspectReferences.OnExit, contextVariableDefinition)
            .If(returnValueVariableDefinition != null, ifBuilder =>
                ifBuilder.SetPropertyOrDefault(returnValueVariableDefinition, contextVariableDefinition, contextReferences.ReturnValueGetMethod, returnTypeReference));
    }

    private static List<Instruction> TrimTrailingRet(Instruction[] instructions)
    {
        var length = instructions.Length;
        while (length > 0 && instructions[length - 1].OpCode.Code == Code.Ret)
            length--;

        var result = new List<Instruction>(length);
        for (var i = 0; i < length; i++)
            result.Add(instructions[i]);

        return result;
    }

    private static void RedirectLogicalBranches(IEnumerable<Instruction> instructions, Instruction oldTarget, Instruction newTarget)
    {
        foreach (var instruction in instructions)
        {
            // Handle standard branches (br, br_false, beq, etc.)
            if (instruction.Operand is Instruction target && target == oldTarget)
                instruction.Operand = newTarget;

            // Handle switch statements
            if (instruction.Operand is not Instruction[] targets) continue;
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] == oldTarget)
                    targets[i] = newTarget;
            }
        }
    }
}
