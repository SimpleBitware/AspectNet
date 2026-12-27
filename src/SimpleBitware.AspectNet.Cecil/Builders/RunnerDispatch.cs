using Mono.Cecil;

namespace SimpleBitware.AspectNet.Cecil.Builders;

internal sealed record RunnerDispatch(
    string MethodName,
    RunnerKind Kind,
    GenericInstanceType DelegateType,
    MethodReference DelegateCtor,
    TypeReference? ResultType,
    bool NeedsCastOrUnbox);
    
