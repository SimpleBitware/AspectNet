using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Cecil.Builders;

namespace SimpleBitware.AspectNet.Cecil.Extensions;

/// <summary>
/// Provides extension methods for weaving aspect-oriented programming logic into method definitions.
/// </summary>
/// <remarks>
/// Extracts the original method body into a compiler-generated helper method, initializes the
/// <c>aspects</c> array and <see cref="AspectNetAttributeContext"/>, and delegates execution to
/// <see cref="SimpleBitware.AspectNet.Abstractions.Runtime.AspectRunner"/>.
/// </remarks>
internal static class MethodDefinitionExtensions
{
    extension(MethodDefinition method)
    {
        /// <summary>
        /// Applies a marker attribute to a weaved method to indicate it has been processed.
        /// </summary>
        public void ApplyMarkerAttribute(MethodReference markerAttributeConstructor)
        {
            method.CustomAttributes.Add(new CustomAttribute(markerAttributeConstructor));
        }

        /// <summary>
        /// Optimizes the macros in a method's body.
        /// </summary>
        public MethodDefinition OptimizeMacros()
        {
            method.Body.OptimizeMacros();
            return method;
        }
        
        private TypeReference? GetContextReturnType()
        {
            if (method.IsConstructor)
                return null;

            var property = method.DeclaringType.Properties
                .FirstOrDefault(p => p.GetMethod == method || p.SetMethod == method);
            var returnType = property?.PropertyType ?? method.ReturnType;
            return returnType.MetadataType == MetadataType.Void ? null : returnType;
        }

        private void RemoveAttribute(CustomAttribute attribute)
        {
            method.CustomAttributes.Remove(attribute);

            var property = method.DeclaringType.Properties
                .FirstOrDefault(p => p.GetMethod == method || p.SetMethod == method);

            property?.CustomAttributes.Remove(attribute);
        }
    }

    /// <summary>
    /// Weaves a method's body to delegate aspect execution to <see cref="SimpleBitware.AspectNet.Abstractions.Runtime.AspectRunner"/>.
    /// </summary>
    public static MethodDefinition WeaveMethod(this KeyValuePair<MethodDefinition, CustomAttribute[]> methodWithAspects)
    {
        var method = methodWithAspects.Key;
        var aspectAttributes = methodWithAspects.Value;

        method.Body.SimplifyMacros();

        var (methodStartInstructions, methodInnerInstructions) = SplitConstructorInstructions(method);

        var moduleCache = method.Module.Cache();
        var processor = method.Body.GetILProcessor();
        var contextReferences = moduleCache.ContextReferences;

        var contextVariableDefinition = new VariableDefinition(moduleCache.ImportReference(typeof(AspectNetAttributeContext)));
        var contextReturnType = method.GetContextReturnType();

        var orderedAspects = aspectAttributes
            .Select((attribute, index) => (CustomAttribute: attribute, Index: index))
            .OrderBy(x => x.CustomAttribute.GetPriorityValue())
            .ThenBy(x => x.Index)
            .Select(x => x.CustomAttribute)
            .ToArray();

        var bodyBuilder = new MethodBodyBuilder(method, processor, moduleCache);
        var bodyMethod = bodyBuilder.MoveBodyToHelperMethod(method.IsConstructor && !method.IsStatic ? methodInnerInstructions : null);

        bodyBuilder
            .ClearMethodBody()
            .AddInstructions(methodStartInstructions)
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
                .SetParametersDictionaryProperty(contextVariableDefinition, contextReferences.ParametersGetMethod, method.Parameters)
                .Build()
            )
            .EmitRunnerInvocation(orderedAspects, contextVariableDefinition, bodyMethod)
            .Build()
            .Apply(processor);

        foreach (var customAttribute in orderedAspects)
            method.RemoveAttribute(customAttribute);

        return method;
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
}
