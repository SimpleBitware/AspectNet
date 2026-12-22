using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Cecil.Builders;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Extensions;

/// <summary>
/// Provides extension methods for weaving aspect-oriented programming logic into method definitions.
/// </summary>
/// <remarks>
/// This class contains the core weaving logic for AspectNet, including method body transformation,
/// try-catch-finally block generation, and aspect attribute processing.
/// </remarks>
internal static class MethodDefinitionExtensions
{
    /// <summary>
    /// Applies a marker attribute to a weaved method to indicate it has been processed.
    /// </summary>
    /// <param name="method">The method definition to apply the marker to.</param>
    /// <param name="markerAttributeConstructor">The constructor of the marker attribute to apply.</param>
    /// <remarks>
    /// This method adds a custom attribute to the method to mark it as having been processed
    /// by the aspect weaver, preventing duplicate processing.
    /// </remarks>
    public static void ApplyMarkerAttribute(this MethodDefinition method, MethodReference markerAttributeConstructor)
    {
        method.CustomAttributes.Add(new CustomAttribute(markerAttributeConstructor));
    }

    /// <summary>
    /// Optimizes the macros in a method's body.
    /// </summary>
    /// <param name="method">The method definition to optimize.</param>
    /// <returns>The optimized method definition.</returns>
    /// <remarks>
    /// This method applies Mono.Cecil's macro optimizations to the method body,
    /// which can improve performance and reduce IL size.
    /// </remarks>
    public static MethodDefinition OptimizeMacros(this MethodDefinition method)
    {
        method.Body.OptimizeMacros();
        return method;
    }

    /// <summary>
    /// Weaves a method's body into try-catch-finally blocks for each AspectNet attribute.
    /// </summary>
    /// <param name="methodWithAspects">A key-value pair containing the method and its associated aspect attributes.</param>
    /// <returns>The weaved method definition.</returns>
    /// <remarks>
    /// This is the core weaving method that transforms a method to include aspect-oriented behavior.
    /// It creates nested try-catch-finally blocks for each aspect attribute, ordered by priority,
    /// and handles both synchronous and asynchronous methods.
    /// </remarks>
    public static MethodDefinition WeaveMethod(this KeyValuePair<MethodDefinition, CustomAttribute[]> methodWithAspects)
    {
        var method = methodWithAspects.Key;
        method.Body.SimplifyMacros();

        var aspectAttributes = methodWithAspects.Value;
        var (methodStartInstructions, innerInstructions) = SplitConstructorInstructions(method);
        var isAsyncMethod = method.ReturnType.IsTaskOrValueTaskType();

        var moduleCache = method.Module.Cache();
        var processor = method.Body.GetILProcessor();
        var contextReferences = new AspectContextReferences(moduleCache);
        var aspectReferences = new AspectReferences(moduleCache);

        var contextVariableDefinition = new VariableDefinition(moduleCache.ImportReference(typeof(AspectNetAttributeContext)));
        var returnValueVariableDefinition = method.FindOrCreateReturnVariable();
        var returnTypeReference = moduleCache.ImportReference(method.ReturnType);
        var contextReturnType = method.GetContextReturnType();
        var catchExecutedVariableDefinition = new VariableDefinition(moduleCache.ImportReference(typeof(bool)));
        var instructionSet = new InstructionSet()
        {
            Instructions = innerInstructions
        };

        var orderedAspects = aspectAttributes
            .Select((attribute, index) => (CustomAttribute: attribute, Index: index))
            .OrderBy(x => x.CustomAttribute.GetPriorityValue())
            .ThenBy(x => x.Index)
            .Select(x => x.CustomAttribute)
            .Reverse();

        new MethodBodyBuilder(method, processor, moduleCache)
            .ClearMethodBody()
            .AddInstructions(methodStartInstructions)
            .AddVariable(returnValueVariableDefinition)
            .AssignDefaultValueToVariable(returnValueVariableDefinition, method.ReturnType)
            .AddVariable(contextVariableDefinition)
            .AddInstanceVariable<AspectNetAttributeContext>(instanceVariableBuilder => instanceVariableBuilder
                .AssignResultToVariable(contextVariableDefinition)
                .SetStringProperty(contextVariableDefinition, contextReferences.NameSetMethod, method.Name)
                .SetObjectProperty(contextVariableDefinition, contextReferences.InstanceSetMethod, method.HasThis ? method.Body.ThisParameter : null)
                .If(method.IsStatic,
                    staticBuilder => staticBuilder
                        .SetStaticTypeProperty(contextVariableDefinition, contextReferences.ClassTypeSetMethod, method.DeclaringType.GetRuntimeTypeReference())
                        .Build(),
                    instanceBuilder => instanceBuilder
                        .SetRuntimeTypeProperty(
                            contextVariableDefinition,
                            contextReferences.ClassTypeSetMethod,
                            moduleCache.ImportReference(typeof(object).GetMethod(nameof(GetType))!))
                        .Build()
                )
                .If(contextReturnType is not null, returnTypeBuilder => returnTypeBuilder
                    .SetStaticTypeProperty(
                        contextVariableDefinition,
                        contextReferences.ReturnTypeSetMethod,
                        moduleCache.ImportReference(contextReturnType!))
                    .Build())
                .SetDictionaryProperty<string, object>(contextVariableDefinition, contextReferences.ParametersGetMethod, method.Parameters)
                .Build()
            )
            .ForEachAsOnion(
                orderedAspects,
                instructionSet,
                (builder, customAttribute, currentInstructionSet) =>
                {
                    var isInnermost = currentInstructionSet == instructionSet;
                    var aspectVariableDefinition = new VariableDefinition(moduleCache.ImportReference(customAttribute.AttributeType));
                    var exceptionVariableDefinition = new VariableDefinition(moduleCache.ImportReference(typeof(Exception)));
                    var buildInstructionSet = builder
                        .If(isAsyncMethod, ifBlockBuilder => ifBlockBuilder
                            .AddVariable(catchExecutedVariableDefinition, addCatchExecutedBuilder =>
                                addCatchExecutedBuilder.GetDefaultValue(catchExecutedVariableDefinition.VariableType)
                                    .AssignResultToVariable(catchExecutedVariableDefinition)
                                    .Build())
                        )
                        .AddVariable(aspectVariableDefinition)
                        .AddVariable(exceptionVariableDefinition)
                        .SetVariable(instanceVariableBuilder =>
                        {
                            instanceVariableBuilder
                                .CreateInstance(customAttribute.AttributeType)
                                .AssignResultToVariable(aspectVariableDefinition);

                            foreach (var assignment in customAttribute.GetAttributePropertyAssignments())
                            {
                                instanceVariableBuilder.SetProperty(
                                    aspectVariableDefinition,
                                    assignment.Setter,
                                    assignment.Value);
                            }

                            return instanceVariableBuilder.Build();
                        })
                        .AddTryCatch(
                            tryBlockBuilder => tryBlockBuilder
                                .ExecuteInstanceMethod(aspectVariableDefinition, aspectReferences.OnEntry, contextVariableDefinition)
                                .If(isAsyncMethod,
                                    ifBlockBuilder => ifBlockBuilder
                                        .AddTryBlockForAsyncMethods(
                                            moduleCache,
                                            returnValueVariableDefinition,
                                            contextVariableDefinition,
                                            contextReferences,
                                            aspectVariableDefinition,
                                            returnTypeReference,
                                            isInnermost,
                                            currentInstructionSet)
                                        .Build(),
                                    elseBlockBuilder => elseBlockBuilder
                                        .AddTryBlockForSyncMethods(
                                            returnValueVariableDefinition,
                                            contextVariableDefinition,
                                            contextReferences,
                                            aspectVariableDefinition,
                                            aspectReferences,
                                            isInnermost,
                                            currentInstructionSet)
                                        .Build()
                                )
                                .Build(),
                            catchBlockBuilder => catchBlockBuilder
                                .SetVariable(assignExceptionToContextBlockBuilder =>
                                    assignExceptionToContextBlockBuilder
                                        .If(isAsyncMethod, ifBlockBuilder => ifBlockBuilder
                                            .GetTrue()
                                            .AssignResultToVariable(catchExecutedVariableDefinition)
                                        )
                                        .AssignResultToVariable(exceptionVariableDefinition)
                                        .SetObjectProperty(
                                            contextVariableDefinition,
                                            contextReferences.ExceptionSetMethod,
                                            exceptionVariableDefinition)
                                        .Build()
                                )
                                .ExecuteInstanceMethod(aspectVariableDefinition, aspectReferences.OnException, contextVariableDefinition)
                                .ExecuteInstanceMethod(exceptionVariableDefinition, contextReferences.ExceptionGetMethod, contextVariableDefinition)
                                .RethrowWhenEqual()
                                .ExecuteInstanceMethod(contextVariableDefinition, contextReferences.ExceptionGetMethod)
                                .ThrowWhenDifferent(contextVariableDefinition, contextReferences.ExceptionGetMethod)
                                .Build(),
                            finallyBlockBuilder => finallyBlockBuilder
                                .If(isAsyncMethod,
                                    ifBlockBuilder => ifBlockBuilder
                                        .AddFinallyBlockForAsyncMethods(
                                            aspectVariableDefinition,
                                            aspectReferences,
                                            contextVariableDefinition,
                                            catchExecutedVariableDefinition),
                                    elseBlockBuilder => elseBlockBuilder
                                        .AddFinallyBlockForSyncMethods(
                                            aspectVariableDefinition,
                                            aspectReferences,
                                            contextVariableDefinition,
                                            contextReferences,
                                            returnTypeReference,
                                            returnValueVariableDefinition)
                                )
                                .Build()
                        )
                        .Build();
                    method.RemoveAttribute(customAttribute);
                    return buildInstructionSet;
                })
            .AddReturn(returnValueVariableDefinition)
            .Build()
            .Apply(processor);

        return method;
    }

    private static TypeReference? GetContextReturnType(this MethodDefinition method)
    {
        if (method.IsConstructor)
            return null;

        var property = method.DeclaringType.Properties
            .FirstOrDefault(p => p.GetMethod == method || p.SetMethod == method);
        var returnType = property?.PropertyType ?? method.ReturnType;
        return returnType.MetadataType == MetadataType.Void ? null : returnType;
    }

    /// <summary>
    /// Removes a custom attribute from a method and its associated property if applicable.
    /// </summary>
    /// <param name="method">The method definition to remove the attribute from.</param>
    /// <param name="attribute">The custom attribute to remove.</param>
    /// <remarks>
    /// This method removes the attribute from the method's custom attributes collection.
    /// If the method is a property accessor, it also removes the attribute from the property itself.
    /// </remarks>
    private static void RemoveAttribute(this MethodDefinition method, CustomAttribute attribute)
    {
        method.CustomAttributes.Remove(attribute);

        var property = method.DeclaringType.Properties
            .FirstOrDefault(p => p.GetMethod == method || p.SetMethod == method);

        property?.CustomAttributes.Remove(attribute);
    }

    private static (Instruction[] Start, Instruction[] Inner) SplitConstructorInstructions(MethodDefinition method)
    {
        var instructions = method.Body.Instructions;
        if (method.IsConstructor)
        {
            for (var i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].OpCode == OpCodes.Call &&
                    instructions[i].Operand is MethodReference { Name: Constants.InstanceConstructorMethodName })
                {
                    var splitIndex = i + 1;
                    var start = new Instruction[splitIndex];
                    var inner = new Instruction[instructions.Count - splitIndex];
                    for (var s = 0; s < splitIndex; s++)
                        start[s] = instructions[s];
                    for (var n = 0; n < inner.Length; n++)
                        inner[n] = instructions[splitIndex + n];
                    return (start, inner);
                }
            }
        }

        return ([], instructions.ToArray());
    }

    /// <summary>
    /// Finds or creates a return value variable for the method.
    /// </summary>
    /// <param name="method">The method definition to find or create a return variable for.</param>
    /// <returns>The return value variable, or null for void methods or constructors.</returns>
    /// <remarks>
    /// This method looks for an existing variable with the same type as the method's return type.
    /// If none exists and the method is not void, it creates a new variable.
    /// </remarks>
    private static VariableDefinition? FindOrCreateReturnVariable(this MethodDefinition method)
    {
        var isVoid = method.ReturnType.MetadataType == MetadataType.Void || method.IsConstructor;
        return isVoid
            ? null
            : method.Body.Variables.FirstOrDefault(v => v.VariableType.FullName == method.ReturnType.FullName) ?? new VariableDefinition(method.ReturnType);
    }
}
