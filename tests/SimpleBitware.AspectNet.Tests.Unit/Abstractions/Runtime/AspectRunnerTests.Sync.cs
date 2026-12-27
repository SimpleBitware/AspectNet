using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;

namespace SimpleBitware.AspectNet.Tests.Unit.Abstractions.Runtime;

public partial class AspectRunnerTests
{
    [Test]
    public Task Execute_Should_Run_Aspects_In_Nesting_Order_When_Body_Returns_A_Result_Synchronously()
        => VerifyResultAspectOrder(ExecutionKind.Synchronous);

    [Test]
    public Task Execute_Should_Run_Aspects_In_Nesting_Order_When_Body_Returns_No_Result_Synchronously()
        => VerifyVoidAspectOrder(ExecutionKind.Synchronous);

    [Test]
    public Task Execute_Should_Return_Aspect_Value_When_Execution_Is_Skipped_Synchronously()
        => VerifySkippedResult(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Skip_The_Body_When_An_Aspect_Skips_A_Void_Invocation_Synchronously()
        => VerifySkippedVoid(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Return_Default_When_Context_Already_Skips_Execution_Synchronously()
        => VerifyInitiallySkippedResult(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Propagate_Exception_And_Run_Exit_When_Body_Throws_Synchronously()
        => VerifyResultExceptionPropagation(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Return_Replacement_When_Aspect_Suppresses_Exception_Synchronously()
        => VerifyResultExceptionSuppression(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Suppress_Exception_When_Aspect_Handles_Void_Invocation_Failure_Synchronously()
        => VerifyVoidExceptionSuppression(ExecutionKind.Synchronous);
    
    [Test]
    public Task Execute_Should_Reject_Null_Arguments_When_Invoking_Any_Overload_Synchronously()
        => VerifyNullArguments(ExecutionKind.Synchronous);
}
