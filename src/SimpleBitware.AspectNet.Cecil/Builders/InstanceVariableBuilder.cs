using Mono.Cecil;
using Mono.Cecil.Cil;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Builders;

internal class InstanceVariableBuilder(MethodDefinition method, ILProcessor processor, ModuleCache moduleCache)
    : InstructionSetBlockBuilderBase<InstanceVariableBuilder>(method, processor, moduleCache)
{
    public InstanceVariableBuilder CreateInstance<T>()
    {
        var instruction = Processor.Create(
            OpCodes.Newobj,
            ModuleCache.ImportReference(
                typeof(T).GetConstructor(Type.EmptyTypes)
                ?? throw new SymbolsNotFoundException($"The default constructor of type {typeof(T)} not found.")));
        Instructions.Add(instruction);
        return this;
    }

    public InstanceVariableBuilder AssignResultToVariable(VariableDefinition? variableDefinition)
    {
        if (variableDefinition is not null)
            Instructions.Add(Processor.Create(OpCodes.Stloc, variableDefinition));

        return this;
    }

    public InstanceVariableBuilder SetStringProperty(
        VariableDefinition? variableDefinition,
        MethodReference? methodReference,
        string? propertyValue)
    {
        if (variableDefinition is not null && methodReference is not null)
        {
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                propertyValue is null
                    ? Processor.Create(OpCodes.Ldnull)
                    : Processor.Create(OpCodes.Ldstr, propertyValue),
                Processor.Create(OpCodes.Callvirt, methodReference)
            ]);
        }

        return this;
    }

    public InstanceVariableBuilder SetObjectProperty(
        VariableDefinition? variableDefinition,
        MethodReference? methodReference,
        ParameterDefinition? propertyValue)
    {
        if (variableDefinition is not null && methodReference is not null)
        {
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                propertyValue == null
                    ? Processor.Create(OpCodes.Ldnull)
                    : Processor.Create(OpCodes.Ldarg, propertyValue),
                Processor.Create(OpCodes.Callvirt, methodReference)
            ]);
        }

        return this;
    }

    public InstanceVariableBuilder SetStaticTypeProperty(
        VariableDefinition? variableDefinition,
        MethodReference? setMethodReference,
        TypeReference declaringType)
    {
        if (variableDefinition is not null && setMethodReference is not null)
        {
            var getTypeFromHandleMethod = ModuleCache.ImportReference(
                typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)])!);
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                Processor.Create(OpCodes.Ldtoken, ImportTypeToken(declaringType)),
                Processor.Create(OpCodes.Call, getTypeFromHandleMethod),
                Processor.Create(OpCodes.Callvirt, setMethodReference)
            ]);
        }

        return this;
    }

    public InstanceVariableBuilder SetRuntimeTypeProperty(
        VariableDefinition? variableDefinition,
        MethodReference? setMethodReference,
        MethodReference? getTypeMethodReference)
    {
        if (variableDefinition is not null && getTypeMethodReference is not null && setMethodReference is not null)
        {
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                Processor.Create(OpCodes.Ldarg_0),
                Processor.Create(OpCodes.Callvirt, getTypeMethodReference),
                Processor.Create(OpCodes.Callvirt, setMethodReference)
            ]);
        }

        return this;
    }

    /// <summary>
    /// Populates the <see cref="AspectNetAttributeContext.Parameters"/> dictionary with
    /// <see cref="AspectNetParameterInfo"/> instances via the 3-argument constructor.
    /// </summary>
    public InstanceVariableBuilder SetParametersDictionaryProperty(
        VariableDefinition? variableDefinition,
        MethodReference? getMethodReference,
        IList<ParameterDefinition> parameters)
    {
        if (variableDefinition is null || getMethodReference is null || parameters.Count == 0)
            return this;

        var paramInfoType = typeof(AspectNetParameterInfo);
        var paramInfoCtor = ModuleCache.ImportReference(
            paramInfoType.GetConstructor([typeof(Type), typeof(object), typeof(ParameterKind)])
            ?? throw new SymbolsNotFoundException($"3-argument constructor not found on {paramInfoType}."));

        var getTypeFromHandleMethod = ModuleCache.ImportReference(
            typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)])!);

        var addToDictionary = ModuleCache.ImportReference(
            typeof(Dictionary<string, AspectNetParameterInfo>)
                .GetMethod(nameof(Dictionary<string, AspectNetParameterInfo>.Add), [typeof(string), paramInfoType])!);

        for (var i = 0; i < parameters.Count; i++)
        {
            var param = parameters[i];
            var paramName = string.IsNullOrEmpty(param.Name) ? $"arg{i}" : param.Name;
            var kind = ResolveParameterKind(param);
            var elementType = param.ParameterType is ByReferenceType byRef
                ? byRef.ElementType
                : param.ParameterType;

            // 1. Load dictionary + key
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                Processor.Create(OpCodes.Callvirt, getMethodReference),
                Processor.Create(OpCodes.Ldstr, paramName),
            ]);

            // 2. Arg 0: Type
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Ldtoken, ImportTypeToken(elementType)),
                Processor.Create(OpCodes.Call, getTypeFromHandleMethod),
            ]);

            // 3. Arg 1: object? parameterValue
            EmitParameterValueForBoxing(param, kind, elementType);

            // 4. Arg 2: ParameterKind
            Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)kind));

            // 5. new AspectNetParameterInfo(type, value, kind) + dictionary.Add(name, info)
            Instructions.AddRange(
            [
                Processor.Create(OpCodes.Newobj, paramInfoCtor),
                Processor.Create(OpCodes.Callvirt, addToDictionary),
            ]);
        }

        return this;
    }

    private static ParameterKind ResolveParameterKind(ParameterDefinition param)
    {
        if (param.ParameterType is not ByReferenceType)
            return ParameterKind.Value;

        if (param.IsOut)
            return ParameterKind.Out;

        if (param.IsIn || HasReadOnlyModifier(param))
            return ParameterKind.In;

        return ParameterKind.Ref;
    }

    private static bool HasReadOnlyModifier(ParameterDefinition param)
    {
        if (param.CustomAttributes.Any(a =>
                a.AttributeType.FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute"))
            return true;

        if (param.ParameterType is RequiredModifierType modReq &&
            modReq.ModifierType.FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute")
            return true;

        return false;
    }

    private TypeReference ImportTypeToken(TypeReference typeReference)
    {
        return Method.Module.ImportReference(typeReference, Method);
    }

    private void EmitParameterValueForBoxing(
        ParameterDefinition param,
        ParameterKind kind,
        TypeReference elementType)
    {
        if (kind == ParameterKind.Out ||
            elementType is PointerType ||
            elementType is FunctionPointerType ||
            IsByRefLike(elementType))
        {
            Instructions.Add(Processor.Create(OpCodes.Ldnull));
            return;
        }

        Instructions.Add(Processor.Create(OpCodes.Ldarg, param));

        if (kind is ParameterKind.Ref or ParameterKind.In)
        {
            Instructions.Add(Processor.Create(OpCodes.Ldobj, ImportTypeToken(elementType)));
        }

        if (elementType.IsValueType || elementType is GenericParameter)
        {
            Instructions.Add(Processor.Create(OpCodes.Box, ImportTypeToken(elementType)));
        }
    }

    private bool IsByRefLike(TypeReference typeReference)
    {
        if (typeReference is ByReferenceType byRef)
            return IsByRefLike(byRef.ElementType);

        if (typeReference is PointerType or FunctionPointerType)
            return true;

        if (typeReference.IsGenericParameter)
            return false;

        var elementType = typeReference.GetElementType();
        if (elementType.IsGenericParameter)
            return false;

        var resolved = ModuleCache.Resolve(elementType);
        return resolved.CustomAttributes.Any(a =>
            a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
    }

}
