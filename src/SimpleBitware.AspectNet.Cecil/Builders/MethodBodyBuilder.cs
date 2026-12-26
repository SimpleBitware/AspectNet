using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;
using SimpleBitware.AspectNet.Cecil.Runtime;

namespace SimpleBitware.AspectNet.Cecil.Builders;

/// <summary>
/// Builds complete method bodies with IL instructions, helper methods, and
/// <see cref="AspectRunner"/> delegate invocations.
/// </summary>
internal class MethodBodyBuilder(MethodDefinition method, ILProcessor processor, ModuleCache moduleCache)
    : InstructionSetBlockBuilderBase<MethodBodyBuilder>(method, processor, moduleCache)
{
    public const string BodyMethodPrefix = "__AspectNet__";
    public const string BodyMethodSuffix = "_Body";
    public const string ThunkMethodSuffix = "_Thunk";

    public static string GetBodyMethodName(MethodDefinition method) =>
        $"{BodyMethodPrefix}{SanitizeMethodName(method.Name)}{BodyMethodSuffix}";

    public static string GetThunkMethodName(MethodDefinition method) =>
        $"{BodyMethodPrefix}{SanitizeMethodName(method.Name)}{ThunkMethodSuffix}";

    private static string SanitizeMethodName(string name) =>
        name.Replace('.', '_');

    public MethodBodyBuilder ClearMethodBody()
    {
        Method.Body.Instructions.Clear();
        Method.Body.ExceptionHandlers.Clear();
        return this;
    }

    public MethodDefinition MoveBodyToHelperMethod(IList<Instruction>? sourceInstructions = null)
    {
        var bodyMethod = new MethodDefinition(
            GetBodyMethodName(Method),
            MethodAttributes.Private | MethodAttributes.HideBySig,
            ImportTypeForOwner(Method.ReturnType, null))
        {
            IsStatic = Method.IsStatic,
            HasThis = Method.HasThis,
            ExplicitThis = Method.ExplicitThis,
            CallingConvention = Method.CallingConvention,
            ImplAttributes = Method.ImplAttributes,
            NoInlining = Method.NoInlining,
            NoOptimization = Method.NoOptimization
        };

        var compilerGeneratedCtor = typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)
            .GetConstructor(Type.EmptyTypes);
        if (compilerGeneratedCtor is not null)
        {
            bodyMethod.CustomAttributes.Add(
                new CustomAttribute(ModuleCache.ImportReference(compilerGeneratedCtor)));
        }

        foreach (var gp in Method.GenericParameters)
        {
            var clonedGp = new GenericParameter(gp.Name, bodyMethod)
            {
                Attributes = gp.Attributes
            };
            bodyMethod.GenericParameters.Add(clonedGp);
        }

        for (var i = 0; i < Method.GenericParameters.Count; i++)
        {
            var srcGp = Method.GenericParameters[i];
            var dstGp = bodyMethod.GenericParameters[i];
            foreach (var constraint in srcGp.Constraints)
                dstGp.Constraints.Add(new GenericParameterConstraint(ImportTypeForOwner(constraint.ConstraintType, bodyMethod)));
        }

        bodyMethod.ReturnType = ImportTypeForOwner(Method.ReturnType, bodyMethod);

        foreach (var param in Method.Parameters)
        {
            var clonedParam = new ParameterDefinition(
                param.Name,
                param.Attributes,
                ImportTypeForOwner(param.ParameterType, bodyMethod));
            foreach (var attr in param.CustomAttributes)
                clonedParam.CustomAttributes.Add(attr);
            bodyMethod.Parameters.Add(clonedParam);
        }

        var oldBody = Method.Body;
        var newBody = bodyMethod.Body;
        newBody.InitLocals = oldBody.InitLocals;
        newBody.MaxStackSize = Math.Max(oldBody.MaxStackSize, 8);

        foreach (var variable in oldBody.Variables)
            newBody.Variables.Add(new VariableDefinition(ImportTypeForOwner(variable.VariableType, bodyMethod)));

        Method.DeclaringType.Methods.Add(bodyMethod);

        var instructionsToClone = sourceInstructions ?? oldBody.Instructions;
        var instructionMap = new Dictionary<Instruction, Instruction>(instructionsToClone.Count);
        var bodyProcessor = newBody.GetILProcessor();

        foreach (var oldInstruction in instructionsToClone)
        {
            var cloned = CloneInstruction(oldInstruction, bodyProcessor, newBody.Variables, bodyMethod.Parameters, bodyMethod);
            instructionMap[oldInstruction] = cloned;
            newBody.Instructions.Add(cloned);
        }

        foreach (var oldInstruction in instructionsToClone)
        {
            var cloned = instructionMap[oldInstruction];
            if (oldInstruction.Operand is Instruction target && instructionMap.TryGetValue(target, out var mappedTarget))
                cloned.Operand = mappedTarget;
            else if (oldInstruction.Operand is Instruction[] targets)
                cloned.Operand = targets.Select(t => instructionMap[t]).ToArray();
        }

        foreach (var handler in oldBody.ExceptionHandlers)
        {
            if (handler.TryStart is not null && !instructionMap.ContainsKey(handler.TryStart))
                continue;

            var clonedHandler = new ExceptionHandler(handler.HandlerType)
            {
                CatchType = handler.CatchType is not null ? ImportTypeForOwner(handler.CatchType, bodyMethod) : null,
                TryStart = handler.TryStart is not null ? instructionMap[handler.TryStart] : null,
                TryEnd = handler.TryEnd is not null && instructionMap.TryGetValue(handler.TryEnd, out var tryEnd) ? tryEnd : null,
                HandlerStart = handler.HandlerStart is not null && instructionMap.TryGetValue(handler.HandlerStart, out var handlerStart) ? handlerStart : null,
                HandlerEnd = handler.HandlerEnd is not null && instructionMap.TryGetValue(handler.HandlerEnd, out var handlerEnd) ? handlerEnd : null,
                FilterStart = handler.FilterStart is not null && instructionMap.TryGetValue(handler.FilterStart, out var filterStart) ? filterStart : null
            };
            newBody.ExceptionHandlers.Add(clonedHandler);
        }

        oldBody.Instructions.Clear();
        oldBody.ExceptionHandlers.Clear();
        oldBody.Variables.Clear();

        return bodyMethod;
    }

    public MethodBodyBuilder EmitRunnerInvocation(
        IReadOnlyList<CustomAttribute> aspects,
        VariableDefinition contextVariable,
        MethodDefinition bodyMethod)
    {
        var aspectInterfaceType = ModuleCache.ImportReference(typeof(IAspectNetAttribute));
        var aspectsArrayVar = new VariableDefinition(new ArrayType(aspectInterfaceType));
        Method.Body.Variables.Add(aspectsArrayVar);

        // var aspects = new IAspectNetAttribute[aspects.Count];
        Instructions.Add(Processor.Create(OpCodes.Ldc_I4, aspects.Count));
        Instructions.Add(Processor.Create(OpCodes.Newarr, aspectInterfaceType));
        Instructions.Add(Processor.Create(OpCodes.Stloc, aspectsArrayVar));

        for (var i = 0; i < aspects.Count; i++)
        {
            var attr = aspects[i];
            var ctorRef = ModuleCache.ImportReference(attr.Constructor);

            Instructions.Add(Processor.Create(OpCodes.Ldloc, aspectsArrayVar));
            Instructions.Add(Processor.Create(OpCodes.Ldc_I4, i));

            for (var argIndex = 0; argIndex < attr.ConstructorArguments.Count; argIndex++)
            {
                var targetType = argIndex < attr.Constructor.Parameters.Count
                    ? attr.Constructor.Parameters[argIndex].ParameterType
                    : null;
                EmitAttributeArgument(attr.ConstructorArguments[argIndex], targetType);
            }

            Instructions.Add(Processor.Create(OpCodes.Newobj, ctorRef));

            var attrTypeDef = attr.HasProperties || attr.HasFields
                ? ModuleCache.Resolve(attr.AttributeType)
                : null;

            if (attr.HasProperties && attrTypeDef is not null)
            {
                foreach (var namedProperty in attr.Properties)
                {
                    var propertyDef = FindProperty(attrTypeDef, namedProperty.Name)
                        ?? throw new SymbolsNotFoundException($"Property '{namedProperty.Name}' not found on {attr.AttributeType.FullName}.");
                    var setMethod = propertyDef.SetMethod
                        ?? throw new SymbolsNotFoundException($"Setter for property '{namedProperty.Name}' not found on {attr.AttributeType.FullName}.");
                    var setMethodRef = ModuleCache.ImportReference(setMethod);

                    Instructions.Add(Processor.Create(OpCodes.Dup));
                    EmitAttributeArgument(namedProperty.Argument, propertyDef.PropertyType);
                    Instructions.Add(Processor.Create(OpCodes.Callvirt, setMethodRef));
                }
            }

            if (attr.HasFields && attrTypeDef is not null)
            {
                foreach (var namedField in attr.Fields)
                {
                    var fieldDef = FindField(attrTypeDef, namedField.Name)
                        ?? throw new SymbolsNotFoundException($"Field '{namedField.Name}' not found on {attr.AttributeType.FullName}.");
                    var fieldRef = ModuleCache.Module.ImportReference(fieldDef);

                    Instructions.Add(Processor.Create(OpCodes.Dup));
                    EmitAttributeArgument(namedField.Argument, fieldDef.FieldType);
                    Instructions.Add(Processor.Create(OpCodes.Stfld, fieldRef));
                }
            }

            Instructions.Add(Processor.Create(OpCodes.Stelem_Ref));
        }

        var contextType = ModuleCache.ImportReference(typeof(AspectNetAttributeContext));
        var returnType = Method.ReturnType;
        var dispatch = ResolveRunnerDispatch(returnType, contextType);

        // Always emit an adapter thunk taking AspectNetAttributeContext
        // so Action<AspectNetAttributeContext> / Func<AspectNetAttributeContext, T> signatures always match.
        const bool requiresThunk = true;
        var targetMethod = CreateContextThunkMethod(bodyMethod, dispatch, contextType);

        var delegateType = dispatch.DelegateType;
        var delegateCtor = dispatch.DelegateCtor;
        if (requiresThunk && targetMethod.HasGenericParameters)
        {
            var rebound = new GenericInstanceType(delegateType.GetElementType());
            foreach (var arg in delegateType.GenericArguments)
            {
                rebound.GenericArguments.Add(RebindTypeArgument(arg, targetMethod));
            }
            delegateType = (GenericInstanceType)ModuleCache.Module.ImportReference(rebound);
            delegateCtor = CreateDelegateConstructor(delegateType);
        }

        Instructions.Add(Processor.Create(OpCodes.Ldloc, contextVariable));
        Instructions.Add(Processor.Create(OpCodes.Ldloc, aspectsArrayVar));

        if (targetMethod.IsStatic)
            Instructions.Add(Processor.Create(OpCodes.Ldnull));
        else
            Instructions.Add(Processor.Create(OpCodes.Ldarg_0));

        var targetMethodRef = BuildScopedMethodReference(targetMethod);
        Instructions.Add(Processor.Create(OpCodes.Ldftn, targetMethodRef));
        Instructions.Add(Processor.Create(OpCodes.Newobj, delegateCtor));

        var runnerMethod = ResolveRunnerMethodReference(dispatch);
        Instructions.Add(Processor.Create(OpCodes.Call, runnerMethod));

        if (dispatch.NeedsCastOrUnbox && dispatch.ResultType is not null)
        {
            var importedResultType = ImportTypeForOwner(dispatch.ResultType, Method);
            Instructions.Add(importedResultType.IsValueType || importedResultType.IsGenericParameter
                ? Processor.Create(OpCodes.Unbox_Any, importedResultType)
                : Processor.Create(OpCodes.Castclass, importedResultType));
        }

        Instructions.Add(Processor.Create(OpCodes.Ret));
        return this;
    }

    private MethodDefinition CreateContextThunkMethod(
        MethodDefinition bodyMethod,
        RunnerDispatch dispatch,
        TypeReference contextType)
    {
        var thunk = new MethodDefinition(
            GetThunkMethodName(Method),
            MethodAttributes.Private | MethodAttributes.HideBySig,
            ModuleCache.ImportReference(typeof(void)))
        {
            IsStatic = Method.IsStatic,
            HasThis = Method.HasThis
        };

        var compilerGeneratedCtor = typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute)
            .GetConstructor(Type.EmptyTypes);
        if (compilerGeneratedCtor is not null)
        {
            thunk.CustomAttributes.Add(
                new CustomAttribute(ModuleCache.ImportReference(compilerGeneratedCtor)));
        }

        foreach (var gp in Method.GenericParameters)
        {
            var clonedGp = new GenericParameter(gp.Name, thunk)
            {
                Attributes = gp.Attributes
            };
            thunk.GenericParameters.Add(clonedGp);
        }

        for (var i = 0; i < Method.GenericParameters.Count; i++)
        {
            var srcGp = Method.GenericParameters[i];
            var dstGp = thunk.GenericParameters[i];
            foreach (var constraint in srcGp.Constraints)
                dstGp.Constraints.Add(new GenericParameterConstraint(ImportTypeForOwner(constraint.ConstraintType, thunk)));
        }

        var thunkReturnType = dispatch.Kind switch
        {
            RunnerKind.Void => ModuleCache.ImportReference(typeof(void)),
            RunnerKind.Task => ModuleCache.ImportReference(typeof(Task)),
            RunnerKind.TaskOfT => ModuleCache.ImportReference(typeof(Task<>))
                .MakeGenericInstanceType(ImportTypeForOwner(dispatch.ResultType!, thunk)),
            RunnerKind.ValueTask => ModuleCache.ImportReference(typeof(ValueTask)),
            RunnerKind.ValueTaskOfT => ModuleCache.ImportReference(typeof(ValueTask<>))
                .MakeGenericInstanceType(ImportTypeForOwner(dispatch.ResultType!, thunk)),
            RunnerKind.SyncOfT => ImportTypeForOwner(dispatch.ResultType!, thunk),
            _ => throw new NotSupportedException($"Unsupported runner kind {dispatch.Kind}")
        };

        thunk.ReturnType = ModuleCache.Module.ImportReference(thunkReturnType);
        thunk.Parameters.Add(new ParameterDefinition("context", ParameterAttributes.None, contextType));

        var il = thunk.Body.GetILProcessor();
        thunk.Body.InitLocals = true;

        var parametersPropGet = ModuleCache.Module.ImportReference(
            typeof(AspectNetAttributeContext).GetProperty(nameof(AspectNetAttributeContext.Parameters))!.GetGetMethod()!);
        var indexerGet = ModuleCache.Module.ImportReference(
            typeof(IDictionary<string, AspectNetParameterInfo>).GetProperty("Item")!.GetGetMethod()!);
        var valueGet = ModuleCache.Module.ImportReference(
            typeof(AspectNetParameterInfo).GetProperty(nameof(AspectNetParameterInfo.ParameterValue))!.GetGetMethod()!);

        var argLocals = new VariableDefinition[Method.Parameters.Count];
        var contextArgOp = thunk.IsStatic ? OpCodes.Ldarg_0 : OpCodes.Ldarg_1;

        // Materialize parameters from context.Parameters
        for (var i = 0; i < Method.Parameters.Count; i++)
        {
            var param = Method.Parameters[i];
            var paramName = param.Name ?? $"arg{i}";
            var rawType = param.ParameterType is ByReferenceType brt ? brt.ElementType : param.ParameterType;
            var elemType = ImportTypeForOwner(rawType, thunk);

            var local = new VariableDefinition(elemType);
            thunk.Body.Variables.Add(local);
            argLocals[i] = local;

            if (param.IsOut)
            {
                il.Emit(OpCodes.Ldloca, local);
                il.Emit(OpCodes.Initobj, elemType);
                continue;
            }

            il.Emit(contextArgOp);
            il.Emit(OpCodes.Callvirt, parametersPropGet);
            il.Emit(OpCodes.Ldstr, paramName);
            il.Emit(OpCodes.Callvirt, indexerGet);
            il.Emit(OpCodes.Callvirt, valueGet);

            var unboxOp = elemType.IsValueType || elemType.IsGenericParameter ? OpCodes.Unbox_Any : OpCodes.Castclass;
            var unboxInst = il.Create(unboxOp, elemType);
            var afterParam = il.Create(OpCodes.Nop);

            il.Emit(OpCodes.Dup);
            il.Emit(OpCodes.Brtrue, unboxInst);
            il.Emit(OpCodes.Pop);

            if (elemType.IsValueType || elemType.IsGenericParameter)
            {
                il.Emit(OpCodes.Ldloca, local);
                il.Emit(OpCodes.Initobj, elemType);
            }
            else
            {
                il.Emit(OpCodes.Ldnull);
                il.Emit(OpCodes.Stloc, local);
            }

            il.Emit(OpCodes.Br, afterParam);

            il.Append(unboxInst);
            il.Emit(OpCodes.Stloc, local);
            il.Append(afterParam);
        }

        if (!bodyMethod.IsStatic)
            il.Emit(OpCodes.Ldarg_0);

        for (var i = 0; i < Method.Parameters.Count; i++)
        {
            var param = Method.Parameters[i];
            il.Emit(param.ParameterType is ByReferenceType ? OpCodes.Ldloca : OpCodes.Ldloc, argLocals[i]);
        }

        var bodyMethodRef = BuildScopedMethodReference(bodyMethod);
        var callOp = bodyMethod.IsStatic || bodyMethod.IsConstructor ? OpCodes.Call : OpCodes.Callvirt;
        il.Emit(callOp, bodyMethodRef);

        // Write back by-ref / out parameter values into context.Parameters[name].ParameterValue
        var valueSet = ModuleCache.Module.ImportReference(
            typeof(AspectNetParameterInfo).GetProperty(nameof(AspectNetParameterInfo.ParameterValue))!.GetSetMethod()!);
        var paramInfoType = ModuleCache.Module.ImportReference(typeof(AspectNetParameterInfo));

        for (var i = 0; i < Method.Parameters.Count; i++)
        {
            var param = Method.Parameters[i];
            if (param.ParameterType is not ByReferenceType brt)
                continue;

            var paramName = param.Name ?? $"arg{i}";
            var elemType = ImportTypeForOwner(brt.ElementType, thunk);

            var paramInfoLocal = new VariableDefinition(paramInfoType);
            thunk.Body.Variables.Add(paramInfoLocal);

            il.Emit(contextArgOp);
            il.Emit(OpCodes.Callvirt, parametersPropGet);
            il.Emit(OpCodes.Ldstr, paramName);
            il.Emit(OpCodes.Callvirt, indexerGet);
            il.Emit(OpCodes.Stloc, paramInfoLocal);

            il.Emit(OpCodes.Ldloc, paramInfoLocal);
            il.Emit(OpCodes.Ldloc, argLocals[i]);
            if (elemType.IsValueType || elemType.IsGenericParameter)
                il.Emit(OpCodes.Box, elemType);
            il.Emit(OpCodes.Callvirt, valueSet);
        }

        il.Emit(OpCodes.Ret);

        Method.DeclaringType.Methods.Add(thunk);
        return thunk;
    }

    private TypeReference RebindTypeArgument(TypeReference type, MethodDefinition thunk)
    {
        if (type is GenericParameter gp && gp.Type == GenericParameterType.Method &&
            gp.Position < thunk.GenericParameters.Count)
            return thunk.GenericParameters[gp.Position];

        if (type is GenericInstanceType git)
        {
            var element = ModuleCache.ImportReference(git.ElementType);
            var instance = new GenericInstanceType(element);
            foreach (var arg in git.GenericArguments)
                instance.GenericArguments.Add(RebindTypeArgument(arg, thunk));
            return ModuleCache.Module.ImportReference(instance);
        }

        return type;
    }

    private MethodReference BuildScopedMethodReference(MethodDefinition targetMethod)
    {
        TypeReference declaringType = Method.DeclaringType;

        if (Method.DeclaringType.HasGenericParameters)
        {
            var declaringGit = new GenericInstanceType(Method.DeclaringType);
            foreach (var gp in Method.DeclaringType.GenericParameters)
                declaringGit.GenericArguments.Add(gp);
            declaringType = ModuleCache.Module.ImportReference(declaringGit);
        }

        var methodRef = new MethodReference(
            targetMethod.Name,
            ImportTypeForOwner(targetMethod.ReturnType, targetMethod),
            declaringType)
        {
            HasThis = targetMethod.HasThis,
            ExplicitThis = targetMethod.ExplicitThis,
            CallingConvention = targetMethod.CallingConvention
        };

        foreach (var gp in targetMethod.GenericParameters)
            methodRef.GenericParameters.Add(new GenericParameter(gp.Name, methodRef) { Attributes = gp.Attributes });

        foreach (var p in targetMethod.Parameters)
            methodRef.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, ImportTypeForOwner(p.ParameterType, targetMethod)));

        var imported = ModuleCache.Module.ImportReference(methodRef);

        if (targetMethod.HasGenericParameters)
        {
            var gim = new GenericInstanceMethod(imported);
            foreach (var gp in targetMethod.GenericParameters)
                gim.GenericArguments.Add(gp);
            return ModuleCache.Module.ImportReference(gim);
        }

        return imported;
    }

    private RunnerDispatch ResolveRunnerDispatch(TypeReference returnType, TypeReference contextType)
    {
        var importedReturn = ImportTypeForOwner(returnType, Method);

        if (importedReturn.MetadataType == MetadataType.Void)
        {
            var actionType = MakeDelegateInstance(typeof(Action<>), contextType);
            var actionCtor = CreateDelegateConstructor(actionType);
            return new RunnerDispatch(nameof(AspectRunner.Execute), RunnerKind.Void, actionType, actionCtor, null, false);
        }

        if (importedReturn.FullName == typeof(Task).FullName)
        {
            var taskType = ModuleCache.ImportReference(typeof(Task));
            var funcType = MakeDelegateInstance(typeof(Func<,>), contextType, taskType);
            var funcCtor = CreateDelegateConstructor(funcType);
            return new RunnerDispatch(nameof(AspectRunner.ExecuteAsync), RunnerKind.Task, funcType, funcCtor, taskType, false);
        }

        if (importedReturn is GenericInstanceType genericTask &&
            genericTask.ElementType.FullName == typeof(Task<>).FullName)
        {
            var innerT = ImportTypeForOwner(genericTask.GenericArguments[0], Method);
            var taskOfT = MakeDelegateInstance(typeof(Task<>), innerT);
            var funcType = MakeDelegateInstance(typeof(Func<,>), contextType, taskOfT);
            var funcCtor = CreateDelegateConstructor(funcType);
            return new RunnerDispatch(nameof(AspectRunner.ExecuteAsync), RunnerKind.TaskOfT, funcType, funcCtor, innerT, false);
        }

        if (importedReturn.FullName == typeof(ValueTask).FullName)
        {
            var vtType = ModuleCache.ImportReference(typeof(ValueTask));
            var funcType = MakeDelegateInstance(typeof(Func<,>), contextType, vtType);
            var funcCtor = CreateDelegateConstructor(funcType);
            return new RunnerDispatch(nameof(AspectRunner.ExecuteValueTaskAsync), RunnerKind.ValueTask, funcType, funcCtor, vtType, false);
        }

        if (importedReturn is GenericInstanceType genericValueTask &&
            genericValueTask.ElementType.FullName == typeof(ValueTask<>).FullName)
        {
            var innerT = ImportTypeForOwner(genericValueTask.GenericArguments[0], Method);
            var vtOfT = MakeDelegateInstance(typeof(ValueTask<>), innerT);
            var funcType = MakeDelegateInstance(typeof(Func<,>), contextType, vtOfT);
            var funcCtor = CreateDelegateConstructor(funcType);
            return new RunnerDispatch(nameof(AspectRunner.ExecuteValueTaskAsync), RunnerKind.ValueTaskOfT, funcType, funcCtor, innerT, false);
        }

        var syncFuncType = MakeDelegateInstance(typeof(Func<,>), contextType, importedReturn);
        var syncFuncCtor = CreateDelegateConstructor(syncFuncType);
        return new RunnerDispatch(nameof(AspectRunner.Execute), RunnerKind.SyncOfT, syncFuncType, syncFuncCtor, importedReturn, false);
    }

    private GenericInstanceType MakeDelegateInstance(Type openGenericType, params TypeReference[] args)
    {
        var elementRef = ModuleCache.ImportReference(openGenericType);
        var instance = new GenericInstanceType(elementRef);
        foreach (var arg in args)
            instance.GenericArguments.Add(ModuleCache.Module.ImportReference(arg));
        return (GenericInstanceType)ModuleCache.Module.ImportReference(instance);
    }

    private MethodReference CreateDelegateConstructor(GenericInstanceType delegateType)
    {
        var elementDef = ModuleCache.Resolve(delegateType.GetElementType());
        var ctorDef = elementDef.Methods.First(m => m.IsConstructor && !m.IsStatic && m.Parameters.Count == 2);

        var ctorRef = new MethodReference(ctorDef.Name, ModuleCache.ImportReference(typeof(void)), delegateType)
        {
            HasThis = true,
            ExplicitThis = false,
            CallingConvention = ctorDef.CallingConvention
        };

        foreach (var p in ctorDef.Parameters)
            ctorRef.Parameters.Add(new ParameterDefinition(ModuleCache.ImportReference(p.ParameterType)));

        return ModuleCache.Module.ImportReference(ctorRef);
    }

    private MethodReference ResolveRunnerMethodReference(RunnerDispatch dispatch)
    {
        var runnerTypeRef = ModuleCache.ImportReference(typeof(AspectRunner));
        var runnerTypeDef = ModuleCache.Resolve(runnerTypeRef);
        var expectedGenericArity = dispatch.Kind is RunnerKind.SyncOfT or RunnerKind.TaskOfT or RunnerKind.ValueTaskOfT ? 1 : 0;

        var expectedDelegateElement = dispatch.DelegateType.GetElementType();
        var expectedDelegateArity = (expectedDelegateElement as IGenericParameterProvider)?.GenericParameters.Count ?? 0;

        var candidate = runnerTypeDef.Methods.FirstOrDefault(m =>
        {
            if (!m.IsStatic || m.Name != dispatch.MethodName || m.GenericParameters.Count != expectedGenericArity || m.Parameters.Count != 3)
                return false;

            var paramElement = m.Parameters[2].ParameterType.GetElementType();
            var paramArity = (paramElement as IGenericParameterProvider)?.GenericParameters.Count ?? 0;

            return paramElement.Namespace == expectedDelegateElement.Namespace &&
                   paramElement.Name == expectedDelegateElement.Name &&
                   paramArity == expectedDelegateArity;
        });

        if (candidate is null)
            throw new SymbolsNotFoundException($"Could not resolve {dispatch.MethodName} on AspectRunner for {dispatch.DelegateType.FullName}.");

        var importedMethod = ModuleCache.Module.ImportReference(candidate);
        if (expectedGenericArity == 0)
            return importedMethod;

        var gims = new GenericInstanceMethod(importedMethod);
        gims.GenericArguments.Add(ImportTypeForOwner(dispatch.ResultType!, Method));
        return ModuleCache.Module.ImportReference(gims);
    }

    private TypeReference ImportTypeForOwner(TypeReference typeRef, MethodDefinition? ownerMethod)
    {
        if (typeRef is GenericParameter gp)
        {
            if (gp.Type == GenericParameterType.Type && gp.Position < Method.DeclaringType.GenericParameters.Count)
                return Method.DeclaringType.GenericParameters[gp.Position];

            if (ownerMethod is not null && gp.Type == GenericParameterType.Method && gp.Position < ownerMethod.GenericParameters.Count)
                return ownerMethod.GenericParameters[gp.Position];

            if (gp.Type == GenericParameterType.Method && gp.Position < Method.GenericParameters.Count)
                return Method.GenericParameters[gp.Position];

            return ModuleCache.Module.ImportReference(typeRef);
        }

        if (typeRef is ByReferenceType brt)
            return new ByReferenceType(ImportTypeForOwner(brt.ElementType, ownerMethod));

        if (typeRef is PointerType pt)
            return new PointerType(ImportTypeForOwner(pt.ElementType, ownerMethod));

        if (typeRef is ArrayType at)
        {
            var arrayType = new ArrayType(ImportTypeForOwner(at.ElementType, ownerMethod), at.Rank);
            for (var i = 0; i < at.Dimensions.Count; i++)
                arrayType.Dimensions[i] = at.Dimensions[i];
            return arrayType;
        }

        if (typeRef is GenericInstanceType git)
        {
            var element = ModuleCache.ImportReference(git.ElementType);
            var instance = new GenericInstanceType(element);
            foreach (var arg in git.GenericArguments)
                instance.GenericArguments.Add(ImportTypeForOwner(arg, ownerMethod));
            return ModuleCache.Module.ImportReference(instance);
        }

        return ModuleCache.Module.ImportReference(typeRef);
    }

    private PropertyDefinition? FindProperty(TypeDefinition typeDef, string name)
    {
        var current = typeDef;
        while (current is not null)
        {
            var property = current.Properties.FirstOrDefault(p => p.Name == name);
            if (property is not null)
                return property;

            current = current.BaseType is not null ? ModuleCache.Resolve(current.BaseType) : null;
        }

        return null;
    }

    private FieldDefinition? FindField(TypeDefinition typeDef, string name)
    {
        var current = typeDef;
        while (current is not null)
        {
            var field = current.Fields.FirstOrDefault(f => f.Name == name);
            if (field is not null)
                return field;

            current = current.BaseType is not null ? ModuleCache.Resolve(current.BaseType) : null;
        }

        return null;
    }

    private void EmitAttributeArgument(CustomAttributeArgument arg, TypeReference? targetType = null)
    {
        if (arg.Value is CustomAttributeArgument nested)
        {
            EmitAttributeArgument(nested, targetType);
            return;
        }

        switch (arg.Value)
        {
            case bool b:
                Instructions.Add(Processor.Create(b ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0));
                break;
            case char c:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)c));
                break;
            case sbyte sb:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)sb));
                break;
            case byte bt:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)bt));
                break;
            case short s:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)s));
                break;
            case ushort us:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, (int)us));
                break;
            case int i:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, i));
                break;
            case uint ui:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, unchecked((int)ui)));
                break;
            case long l:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I8, l));
                break;
            case ulong ul:
                Instructions.Add(Processor.Create(OpCodes.Ldc_I8, unchecked((long)ul)));
                break;
            case float f:
                Instructions.Add(Processor.Create(OpCodes.Ldc_R4, f));
                break;
            case double d:
                Instructions.Add(Processor.Create(OpCodes.Ldc_R8, d));
                break;
            case string str:
                Instructions.Add(Processor.Create(OpCodes.Ldstr, str));
                break;
            case null:
                Instructions.Add(Processor.Create(OpCodes.Ldnull));
                return;
            case TypeReference tr:
                var getTypeFromHandle = ModuleCache.ImportReference(
                    typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle), [typeof(RuntimeTypeHandle)])!);
                Instructions.Add(Processor.Create(OpCodes.Ldtoken, ModuleCache.Module.ImportReference(tr)));
                Instructions.Add(Processor.Create(OpCodes.Call, getTypeFromHandle));
                return;
            case CustomAttributeArgument[] array when arg.Type is ArrayType arrayType:
                var elemType = ModuleCache.Module.ImportReference(arrayType.ElementType);
                Instructions.Add(Processor.Create(OpCodes.Ldc_I4, array.Length));
                Instructions.Add(Processor.Create(OpCodes.Newarr, elemType));
                for (var i = 0; i < array.Length; i++)
                {
                    Instructions.Add(Processor.Create(OpCodes.Dup));
                    Instructions.Add(Processor.Create(OpCodes.Ldc_I4, i));
                    EmitAttributeArgument(array[i], arrayType.ElementType);
                    var stelemOp = GetStoreElementOpCode(elemType);
                    Instructions.Add(stelemOp == OpCodes.Stelem_Any
                        ? Processor.Create(stelemOp, elemType)
                        : Processor.Create(stelemOp));
                }
                return;
            default:
                throw new NotSupportedException($"Unsupported attribute argument type: {arg.Type.FullName}");
        }

        if (targetType?.MetadataType == MetadataType.Object && arg.Type.MetadataType != MetadataType.String)
            Instructions.Add(Processor.Create(OpCodes.Box, ModuleCache.Module.ImportReference(arg.Type)));
    }

    private static OpCode GetStoreElementOpCode(TypeReference elemType) => elemType.MetadataType switch
    {
        MetadataType.Boolean or MetadataType.SByte or MetadataType.Byte => OpCodes.Stelem_I1,
        MetadataType.Int16 or MetadataType.UInt16 or MetadataType.Char => OpCodes.Stelem_I2,
        MetadataType.Int32 or MetadataType.UInt32 => OpCodes.Stelem_I4,
        MetadataType.Int64 or MetadataType.UInt64 => OpCodes.Stelem_I8,
        MetadataType.Single => OpCodes.Stelem_R4,
        MetadataType.Double => OpCodes.Stelem_R8,
        _ when elemType.IsValueType => OpCodes.Stelem_Any,
        _ => OpCodes.Stelem_Ref
    };

    private Instruction CloneInstruction(
        Instruction oldInstruction,
        ILProcessor bodyProcessor,
        IList<VariableDefinition> variables,
        IList<ParameterDefinition> parameters,
        MethodDefinition ownerMethod)
    {
        var operand = oldInstruction.Operand switch
        {
            VariableDefinition v when v.Index >= 0 && v.Index < variables.Count => variables[v.Index],
            ParameterDefinition p when Method.HasThis && ReferenceEquals(p, Method.Body.ThisParameter) => ownerMethod.Body.ThisParameter,
            ParameterDefinition p when p.Index >= 0 && p.Index < parameters.Count => parameters[p.Index],
            TypeReference tr => RebindTypeGenericParameters(tr, Method, ownerMethod),
            FieldReference fr => RebindFieldGenericParameters(fr, Method, ownerMethod),
            MethodReference mr => RebindMethodReferenceGenericParameters(mr, Method, ownerMethod),
            _ => oldInstruction.Operand
        };

        return oldInstruction.OpCode.OperandType switch
        {
            OperandType.InlineNone => bodyProcessor.Create(oldInstruction.OpCode),
            OperandType.ShortInlineBrTarget or OperandType.InlineBrTarget => bodyProcessor.Create(oldInstruction.OpCode, (Instruction)oldInstruction.Operand),
            OperandType.InlineSwitch => bodyProcessor.Create(oldInstruction.OpCode, (Instruction[])oldInstruction.Operand),
            OperandType.ShortInlineArg or OperandType.InlineArg => bodyProcessor.Create(oldInstruction.OpCode, (ParameterDefinition)operand),
            OperandType.ShortInlineVar or OperandType.InlineVar => bodyProcessor.Create(oldInstruction.OpCode, (VariableDefinition)operand),
            OperandType.InlineString => bodyProcessor.Create(oldInstruction.OpCode, (string)operand),
            OperandType.InlineField => bodyProcessor.Create(oldInstruction.OpCode, (FieldReference)operand),
            OperandType.InlineMethod => bodyProcessor.Create(oldInstruction.OpCode, (MethodReference)operand),
            OperandType.InlineType => bodyProcessor.Create(oldInstruction.OpCode, (TypeReference)operand),
            OperandType.InlineTok => operand switch
            {
                TypeReference tr => bodyProcessor.Create(oldInstruction.OpCode, tr),
                FieldReference fr => bodyProcessor.Create(oldInstruction.OpCode, fr),
                MethodReference mr => bodyProcessor.Create(oldInstruction.OpCode, mr),
                _ => bodyProcessor.Create(OpCodes.Nop)
            },
            OperandType.ShortInlineI => bodyProcessor.Create(oldInstruction.OpCode, (sbyte)operand),
            OperandType.InlineI => bodyProcessor.Create(oldInstruction.OpCode, (int)operand),
            OperandType.InlineI8 => bodyProcessor.Create(oldInstruction.OpCode, (long)operand),
            OperandType.ShortInlineR => bodyProcessor.Create(oldInstruction.OpCode, (float)operand),
            OperandType.InlineR => bodyProcessor.Create(oldInstruction.OpCode, (double)operand),
            _ => bodyProcessor.Create(OpCodes.Nop)
        };
    }

    private static bool ContainsMethodGenericParameter(TypeReference? typeRef, MethodDefinition sourceMethod)
    {
        return typeRef switch
        {
            null => false,
            GenericParameter gp => gp.Type == GenericParameterType.Method && ReferenceEquals(gp.Owner, sourceMethod),
            GenericInstanceType git => ContainsMethodGenericParameter(git.ElementType, sourceMethod) ||
                                       git.GenericArguments.Any(a => ContainsMethodGenericParameter(a, sourceMethod)),
            RequiredModifierType modReq => ContainsMethodGenericParameter(modReq.ElementType, sourceMethod) ||
                                           ContainsMethodGenericParameter(modReq.ModifierType, sourceMethod),
            OptionalModifierType modOpt => ContainsMethodGenericParameter(modOpt.ElementType, sourceMethod) ||
                                           ContainsMethodGenericParameter(modOpt.ModifierType, sourceMethod),
            TypeSpecification spec => ContainsMethodGenericParameter(spec.ElementType, sourceMethod),
            _ => false
        };
    }

    private static TypeReference RebindTypeGenericParameters(
        TypeReference typeRef,
        MethodDefinition sourceMethod,
        MethodDefinition ownerMethod,
        MethodReference? sourceMember = null,
        MethodReference? clonedMember = null)
    {
        if (typeRef is GenericParameter gp)
        {
            if (gp.Type == GenericParameterType.Method && ReferenceEquals(gp.Owner, sourceMethod))
                return ownerMethod.GenericParameters[gp.Position];

            if (sourceMember is not null && clonedMember is not null &&
                gp.Type == GenericParameterType.Method && ReferenceEquals(gp.Owner, sourceMember))
                return clonedMember.GenericParameters[gp.Position];

            return typeRef;
        }

        if (typeRef is ByReferenceType brt)
        {
            var element = RebindTypeGenericParameters(brt.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            return ReferenceEquals(element, brt.ElementType) ? typeRef : new ByReferenceType(element);
        }

        if (typeRef is PointerType pt)
        {
            var element = RebindTypeGenericParameters(pt.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            return ReferenceEquals(element, pt.ElementType) ? typeRef : new PointerType(element);
        }

        if (typeRef is PinnedType pin)
        {
            var element = RebindTypeGenericParameters(pin.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            return ReferenceEquals(element, pin.ElementType) ? typeRef : new PinnedType(element);
        }

        if (typeRef is RequiredModifierType modReq)
        {
            var modifier = RebindTypeGenericParameters(modReq.ModifierType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            var element = RebindTypeGenericParameters(modReq.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            return ReferenceEquals(modifier, modReq.ModifierType) && ReferenceEquals(element, modReq.ElementType)
                ? typeRef
                : new RequiredModifierType(modifier, element);
        }

        if (typeRef is OptionalModifierType modOpt)
        {
            var modifier = RebindTypeGenericParameters(modOpt.ModifierType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            var element = RebindTypeGenericParameters(modOpt.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            return ReferenceEquals(modifier, modOpt.ModifierType) && ReferenceEquals(element, modOpt.ElementType)
                ? typeRef
                : new OptionalModifierType(modifier, element);
        }

        if (typeRef is ArrayType at)
        {
            var element = RebindTypeGenericParameters(at.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            if (ReferenceEquals(element, at.ElementType))
                return typeRef;

            var arrayType = new ArrayType(element, at.Rank);
            for (var i = 0; i < at.Dimensions.Count; i++)
                arrayType.Dimensions[i] = at.Dimensions[i];
            return arrayType;
        }

        if (typeRef is GenericInstanceType git)
        {
            var element = RebindTypeGenericParameters(git.ElementType, sourceMethod, ownerMethod, sourceMember, clonedMember);
            var changed = !ReferenceEquals(element, git.ElementType);
            var newArgs = new TypeReference[git.GenericArguments.Count];
            for (var i = 0; i < git.GenericArguments.Count; i++)
            {
                var arg = git.GenericArguments[i];
                var rebound = RebindTypeGenericParameters(arg, sourceMethod, ownerMethod, sourceMember, clonedMember);
                newArgs[i] = rebound;
                if (!ReferenceEquals(rebound, arg))
                    changed = true;
            }

            if (!changed)
                return typeRef;

            var instance = new GenericInstanceType(element);
            foreach (var arg in newArgs)
                instance.GenericArguments.Add(arg);
            return instance;
        }

        return typeRef;
    }

    private static FieldReference RebindFieldGenericParameters(
        FieldReference fieldRef,
        MethodDefinition sourceMethod,
        MethodDefinition ownerMethod)
    {
        if (!sourceMethod.HasGenericParameters)
            return fieldRef;

        var declaringType = RebindTypeGenericParameters(fieldRef.DeclaringType, sourceMethod, ownerMethod);
        var fieldType = RebindTypeGenericParameters(fieldRef.FieldType, sourceMethod, ownerMethod);
        if (ReferenceEquals(declaringType, fieldRef.DeclaringType) && ReferenceEquals(fieldType, fieldRef.FieldType))
            return fieldRef;

        return new FieldReference(fieldRef.Name, fieldType, declaringType);
    }

    private static MethodReference RebindMethodReferenceGenericParameters(
        MethodReference methodRef,
        MethodDefinition sourceMethod,
        MethodDefinition ownerMethod)
    {
        if (!sourceMethod.HasGenericParameters)
            return methodRef;

        if (methodRef is GenericInstanceMethod gim)
        {
            var elementMethod = RebindNonInstanceMethodReference(gim.ElementMethod, sourceMethod, ownerMethod);
            var argsChanged = false;
            var newArgs = new TypeReference[gim.GenericArguments.Count];
            for (var i = 0; i < gim.GenericArguments.Count; i++)
            {
                var arg = gim.GenericArguments[i];
                var rebound = RebindTypeGenericParameters(arg, sourceMethod, ownerMethod);
                newArgs[i] = rebound;
                if (!ReferenceEquals(rebound, arg))
                    argsChanged = true;
            }

            if (ReferenceEquals(elementMethod, gim.ElementMethod) && !argsChanged)
                return methodRef;

            var newGim = new GenericInstanceMethod(elementMethod);
            foreach (var arg in newArgs)
                newGim.GenericArguments.Add(arg);
            return newGim;
        }

        return RebindNonInstanceMethodReference(methodRef, sourceMethod, ownerMethod);
    }

    private static MethodReference RebindNonInstanceMethodReference(
        MethodReference methodRef,
        MethodDefinition sourceMethod,
        MethodDefinition ownerMethod)
    {
        var declaringType = RebindTypeGenericParameters(methodRef.DeclaringType, sourceMethod, ownerMethod);
        var hasChanged = !ReferenceEquals(declaringType, methodRef.DeclaringType) ||
                         ContainsMethodGenericParameter(methodRef.ReturnType, sourceMethod) ||
                         methodRef.Parameters.Any(p => ContainsMethodGenericParameter(p.ParameterType, sourceMethod));
        if (!hasChanged)
            return methodRef;

        var cloned = new MethodReference(methodRef.Name, methodRef.ReturnType, declaringType)
        {
            HasThis = methodRef.HasThis,
            ExplicitThis = methodRef.ExplicitThis,
            CallingConvention = methodRef.CallingConvention
        };

        foreach (var gp in methodRef.GenericParameters)
            cloned.GenericParameters.Add(new GenericParameter(gp.Name, cloned) { Attributes = gp.Attributes });

        cloned.ReturnType = RebindTypeGenericParameters(methodRef.ReturnType, sourceMethod, ownerMethod, methodRef, cloned);

        foreach (var p in methodRef.Parameters)
            cloned.Parameters.Add(new ParameterDefinition(
                p.Name,
                p.Attributes,
                RebindTypeGenericParameters(p.ParameterType, sourceMethod, ownerMethod, methodRef, cloned)));

        return cloned;
    }

    public MethodBodyBuilder AddReturn(VariableDefinition? variableDefinition)
    {
        if (variableDefinition != null)
            Instructions.Add(Processor.Create(OpCodes.Ldloc, variableDefinition));

        Instructions.Add(Processor.Create(OpCodes.Ret));
        return this;
    }

    private enum RunnerKind
    {
        Void,
        SyncOfT,
        Task,
        TaskOfT,
        ValueTask,
        ValueTaskOfT
    }

    private sealed record RunnerDispatch(
        string MethodName,
        RunnerKind Kind,
        GenericInstanceType DelegateType,
        MethodReference DelegateCtor,
        TypeReference? ResultType,
        bool NeedsCastOrUnbox);
}
