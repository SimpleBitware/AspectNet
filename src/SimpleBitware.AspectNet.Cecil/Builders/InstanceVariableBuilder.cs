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

    public InstanceVariableBuilder CreateInstance(TypeReference typeReference)
    {
        var typeDefinition = ModuleCache.Resolve(typeReference);
        var ctorDefinition = typeDefinition.Methods
            .FirstOrDefault(m =>
                m.IsConstructor &&
                m is { IsStatic: false, HasParameters: false });

        if (ctorDefinition == null)
            throw new Exception($"Type {typeReference.FullName} has no default constructor!");

        var ctorReference = ModuleCache.ImportReference(ctorDefinition);
        var instruction = Processor.Create(OpCodes.Newobj, ctorReference);
        Instructions.Add(instruction);
        return this;
    }

    public InstanceVariableBuilder CreateAspectArray(IReadOnlyList<CustomAttribute> attributes, VariableDefinition targetArrayVariable)
    {
        var elementType = ModuleCache.ImportReference(typeof(IAspectNetAttribute));

        Instructions.Add(Processor.Create(OpCodes.Ldc_I4, attributes.Count));
        Instructions.Add(Processor.Create(OpCodes.Newarr, elementType));
        Instructions.Add(Processor.Create(OpCodes.Stloc, targetArrayVariable));

        for (var i = 0; i < attributes.Count; i++)
        {
            var attr = attributes[i];
            var ctorRef = Method.Module.ImportReference(attr.Constructor, Method);

            Instructions.Add(Processor.Create(OpCodes.Ldloc, targetArrayVariable));
            Instructions.Add(Processor.Create(OpCodes.Ldc_I4, i));

            foreach (var ctorArg in attr.ConstructorArguments)
                EmitAttributeArgument(ctorArg);

            Instructions.Add(Processor.Create(OpCodes.Newobj, ctorRef));
            Instructions.Add(Processor.Create(OpCodes.Stelem_Ref));
        }

        return this;
    }

    private void EmitAttributeArgument(CustomAttributeArgument arg)
    {
        var instruction = arg.Value switch
        {
            int i => Processor.Create(OpCodes.Ldc_I4, i),
            long l => Processor.Create(OpCodes.Ldc_I8, l),
            float f => Processor.Create(OpCodes.Ldc_R4, f),
            double d => Processor.Create(OpCodes.Ldc_R8, d),
            string s => Processor.Create(OpCodes.Ldstr, s),
            bool b => Processor.Create(b ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0),
            null => Processor.Create(OpCodes.Ldnull),
            _ => throw new NotSupportedException($"Unsupported attribute argument type: {arg.Type.FullName}")
        };

        Instructions.Add(instruction);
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

    public InstanceVariableBuilder SetObjectProperty(
        VariableDefinition? variableDefinition,
        MethodReference? setMethodReference,
        VariableDefinition? valueVariable)
    {
        if (variableDefinition is not null && setMethodReference is not null)
        {
            Instructions.Add(Processor.Create(OpCodes.Ldloc, variableDefinition));

            if (valueVariable == null)
            {
                Instructions.Add(Processor.Create(OpCodes.Ldnull));
            }
            else
            {
                Instructions.Add(Processor.Create(OpCodes.Ldloc, valueVariable));
                if (valueVariable.VariableType.IsValueType || valueVariable.VariableType is GenericParameter)
                    Instructions.Add(Processor.Create(OpCodes.Box, valueVariable.VariableType));
            }

            Instructions.Add(Processor.Create(OpCodes.Callvirt, setMethodReference));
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

    [Obsolete("Use SetParametersDictionaryProperty to capture AspectNetParameterInfo entries including parameter types and kinds.")]
    public InstanceVariableBuilder SetDictionaryProperty<TKey, TValue>(
        VariableDefinition? variableDefinition,
        MethodReference? getMethodReference,
        IList<ParameterDefinition> parameters)
    {
        if (variableDefinition is not null && getMethodReference is not null)
        {
            var addToDictionary = ModuleCache.ImportReference(
                typeof(Dictionary<TKey, TValue>).GetMethod(
                    nameof(Dictionary<TKey, TValue>.Add),
                    [typeof(TKey), typeof(TValue)])!);

            for (var i = 0; i < parameters.Count; i++)
            {
                var param = parameters[i];
                var paramName = string.IsNullOrEmpty(param.Name) ? $"arg{i}" : param.Name;

                Instructions.AddRange(
                [
                    Processor.Create(OpCodes.Ldloc, variableDefinition),
                    Processor.Create(OpCodes.Callvirt, getMethodReference),
                    Processor.Create(OpCodes.Ldstr, paramName),
                    Processor.Create(OpCodes.Ldarg, param),
                ]);

                if (param.ParameterType.IsValueType || param.ParameterType is GenericParameter)
                    Instructions.Add(Processor.Create(OpCodes.Box, param.ParameterType));

                Instructions.Add(Processor.Create(OpCodes.Callvirt, addToDictionary));
            }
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
        if (resolved is null)
            return false;

        return resolved.CustomAttributes.Any(a =>
            a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
    }

    public InstanceVariableBuilder SetProperty(
        VariableDefinition instanceVariableDefinition,
        MethodReference propertySetter,
        object value)
    {
        Instructions.Add(Processor.Create(OpCodes.Ldloc, instanceVariableDefinition));
        AddConstantValue(value);
        Instructions.Add(Processor.Create(OpCodes.Callvirt, propertySetter));

        return this;
    }

    public InstanceVariableBuilder GetDefaultValue(TypeReference type)
    {
        if (!type.IsValueType)
        {
            Instructions.Add(Processor.Create(OpCodes.Ldnull));
            return this;
        }

        switch (type.MetadataType)
        {
            case MetadataType.Boolean:
            case MetadataType.Int32:
            case MetadataType.SByte:
            case MetadataType.Int16:
            case MetadataType.Byte:
            case MetadataType.UInt16:
            case MetadataType.Char:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4_0));
                break;
            case MetadataType.Int64:
            case MetadataType.UInt64:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I8, 0L));
                break;
            case MetadataType.Single:
                Instructions.Add(Processor.Create(OpCodes.Ldc_R4, 0f));
                break;
            case MetadataType.Double:
                Instructions.Add(Processor.Create(OpCodes.Ldc_R8, 0d));
                break;
            case MetadataType.Pointer:
            case MetadataType.FunctionPointer:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4_0));
                Instructions.Add(Processor.Create(OpCodes.Conv_I));
                break;
            default:
                var tempVar = new VariableDefinition(type);
                Processor.Body.Variables.Add(tempVar);
                Instructions.Add(Processor.Create(OpCodes.Ldloca, tempVar));
                Instructions.Add(Processor.Create(OpCodes.Initobj, type));
                Instructions.Add(Processor.Create(OpCodes.Ldloc, tempVar));
                break;
        }

        return this;
    }

    private void AddConstantValue(object? value)
    {
        var instruction = value switch
        {
            int i => Processor.Create(OpCodes.Ldc_I4, i),
            long l => Processor.Create(OpCodes.Ldc_I8, l),
            float f => Processor.Create(OpCodes.Ldc_R4, f),
            double d => Processor.Create(OpCodes.Ldc_R8, d),
            string s => Processor.Create(OpCodes.Ldstr, s),
            bool b => Processor.Create(b ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0),
            null => Processor.Create(OpCodes.Ldnull),
            _ => throw new NotSupportedException($"Type {value.GetType()} is not supported as a constant.")
        };

        Instructions.Add(instruction);
    }

    public InstanceVariableBuilder GetTrue()
    {
        Instructions.Add(Processor.Create(OpCodes.Ldc_I4_1));

        return this;
    }
}
