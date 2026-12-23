using Mono.Cecil;
using Mono.Cecil.Cil;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Builders;

/// <summary>
/// Builds IL instructions for creating and initializing instances of a specified type.
/// </summary>
/// <remarks>
/// This builder specializes in generating IL for object instantiation and property/field initialization.
/// It provides a fluent API for constructing complex initialization sequences including string,
/// object, and dictionary property assignments.
/// </remarks>
internal class InstanceVariableBuilder(MethodDefinition method, ILProcessor processor, ModuleCache moduleCache)
    : InstructionSetBuilderBase<InstanceVariableBuilder>(method, processor, moduleCache)
{

    /// <summary>
    /// Creates a new instance of type T using its parameterless constructor.
    /// </summary>
    /// <typeparam name="T">The type to instantiate.</typeparam>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// This method generates a <c>newobj</c> IL instruction for the specified type's default constructor.
    /// </remarks>
    public InstanceVariableBuilder CreateInstance<T>()
    {
        var instruction = Processor.Create(OpCodes.Newobj, ModuleCache.ImportReference(typeof(T).GetConstructor(Type.EmptyTypes) 
                                                                                       ?? throw new SymbolsNotFoundException($"The default constructor of type {typeof(T)} not found.")));
        Instructions.Add(instruction);
        return this;
    }
    
    /// <summary>
    /// Creates a new instance of specified TypeReference using its parameterless constructor.
    /// </summary>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// This method generates a <c>newobj</c> IL instruction for the specified type's default constructor.
    /// </remarks>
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
    
    /// <summary>
    /// Assigns the result on the stack to the specified variable.
    /// </summary>
    /// <param name="variableDefinition">The variable to assign the result to, or null to skip assignment.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If <paramref name="variableDefinition"/> is null, this method has no effect.
    /// Generates a <c>stloc</c> IL instruction.
    /// </remarks>
    public InstanceVariableBuilder AssignResultToVariable(VariableDefinition? variableDefinition)
    {
        if (variableDefinition is not null)
            Instructions.Add(Processor.Create(OpCodes.Stloc, variableDefinition));

        return this;
    }
    
    /// <summary>
    /// Sets a string property on the instance.
    /// </summary>
    /// <param name="variableDefinition">The instance variable, or null to skip operation.</param>
    /// <param name="methodReference">The property setter method, or null to skip operation.</param>
    /// <param name="propertyValue">The string value to set, or null to set the property to null.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If either <paramref name="variableDefinition"/> or <paramref name="methodReference"/> is null, this method has no effect.
    /// Generates IL that loads the instance, loads the string value (or null), and calls the setter method.
    /// </remarks>
    public InstanceVariableBuilder SetStringProperty(
        VariableDefinition? variableDefinition,
        MethodReference? methodReference,
        string? propertyValue)
    {
        if (variableDefinition is not null && methodReference is not null)
        {
            Instructions.AddRange([
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                propertyValue is null
                    ? Processor.Create(OpCodes.Ldnull)
                    : Processor.Create(OpCodes.Ldstr, propertyValue),
                Processor.Create(OpCodes.Callvirt, methodReference)
            ]);
        }

        return this;
    }

    /// <summary>
    /// Sets an object property on the instance using a method reference and parameter.
    /// </summary>
    /// <param name="variableDefinition">The instance variable, or null to skip operation.</param>
    /// <param name="methodReference">The property setter method, or null to skip operation.</param>
    /// <param name="propertyValue">The parameter to use as the property value, or null to pass null.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If either <paramref name="variableDefinition"/> or <paramref name="methodReference"/> is null, this method has no effect.
    /// Generates IL that loads the instance, loads the parameter argument (or null), and calls the setter method.
    /// </remarks>
    public InstanceVariableBuilder SetObjectProperty(
        VariableDefinition? variableDefinition,
        MethodReference? methodReference,
        ParameterDefinition? propertyValue)
    {
        if (variableDefinition is not null && methodReference is not null)
        {
            Instructions.AddRange([
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                propertyValue == null
                    ? Processor.Create(OpCodes.Ldnull)
                    : Processor.Create(OpCodes.Ldarg, propertyValue),
                Processor.Create(OpCodes.Callvirt, methodReference)
            ]);
        }

        return this;
    }

    /// <summary>
    /// Sets an object property on the instance using a setter method reference and a variable.
    /// </summary>
    /// <param name="variableDefinition">The instance variable, or null to skip operation.</param>
    /// <param name="setMethodReference">The property setter method, or null to skip operation.</param>
    /// <param name="valueVariable">The variable containing the value to set, or null to pass null.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If either <paramref name="variableDefinition"/> or <paramref name="setMethodReference"/> is null, this method has no effect.
    /// Value types are automatically boxed before being passed to the property setter.
    /// </remarks>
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

    /// <summary>
    /// Sets a Type property on the instance to the declaring type.
    /// </summary>
    /// <param name="variableDefinition">The instance variable, or null to skip operation.</param>
    /// <param name="setMethodReference">The property setter method, or null to skip operation.</param>
    /// <param name="declaringType">The type to assign to the property.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If either <paramref name="variableDefinition"/> or <paramref name="setMethodReference"/> is null, this method has no effect.
    /// Uses <c>ldtoken</c> and <see cref="Type.GetTypeFromHandle"/> to obtain the runtime type.
    /// </remarks>
    public InstanceVariableBuilder SetStaticTypeProperty(
        VariableDefinition? variableDefinition,
        MethodReference? setMethodReference,
        TypeReference declaringType)
    {
        if (variableDefinition is not null && setMethodReference is not null)
        {
            var getTypeFromHandleMethod = ModuleCache.ImportReference(typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)])!);
            Instructions.AddRange([
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                Processor.Create(OpCodes.Ldtoken, declaringType),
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
            Instructions.AddRange([
                Processor.Create(OpCodes.Ldloc, variableDefinition),
                Processor.Create(OpCodes.Ldarg_0),
                Processor.Create(OpCodes.Callvirt, getTypeMethodReference),
                Processor.Create(OpCodes.Callvirt, setMethodReference)
            ]);
        }

        return this;
    }

    /// <summary>
    /// Populates a dictionary property with entries from method parameters.
    /// </summary>
    /// <typeparam name="TKey">The key type of the dictionary.</typeparam>
    /// <typeparam name="TValue">The value type of the dictionary.</typeparam>
    /// <param name="variableDefinition">The instance variable, or null to skip operation.</param>
    /// <param name="getMethodReference">The dictionary property getter method, or null to skip operation.</param>
    /// <param name="parameters">The parameters to add to the dictionary.</param>
    /// <returns>The current builder instance for method chaining.</returns>
    /// <remarks>
    /// If either <paramref name="variableDefinition"/> or <paramref name="getMethodReference"/> is null, this method has no effect.
    /// Each parameter is added to the dictionary with its name as the key and its value as the dictionary value.
    /// Value types are automatically boxed.
    /// </remarks>
    public InstanceVariableBuilder SetDictionaryProperty<TKey, TValue>(
        VariableDefinition? variableDefinition,
        MethodReference? getMethodReference,
        IList<ParameterDefinition> parameters)
    {
        if (variableDefinition is not null && getMethodReference is not null)
        {
            var addToDictionary = ModuleCache.ImportReference(typeof(Dictionary<TKey, TValue>).GetMethod(nameof(Dictionary<TKey, TValue>.Add), [typeof(TKey), typeof(TValue)])!);
            foreach (var param in parameters)
            {
                Instructions.AddRange(
                [
                    Processor.Create(OpCodes.Ldloc, variableDefinition),
                    Processor.Create(OpCodes.Callvirt, getMethodReference),
                    Processor.Create(OpCodes.Ldstr, param.Name),
                    Processor.Create(OpCodes.Ldarg, param),
                ]);

                if (param.ParameterType.IsValueType || param.ParameterType is GenericParameter)
                    Instructions.Add(Processor.Create(OpCodes.Box, param.ParameterType));

                Instructions.Add(Processor.Create(OpCodes.Callvirt, addToDictionary));
            }
        }

        return this;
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
