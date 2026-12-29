using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Tests.End2End.Extensions;
using SimpleBitware.AspectNet.Tests.End2End.Helpers;
using SimpleBitware.AspectNet.Tests.Library.TestClasses;
using SimpleBitware.AspectNet.Tests.LibraryBase;
using SimpleBitware.AspectNet.Tests.LibraryBase.Attributes;
using SimpleBitware.AspectNet.Tests.LibraryBase.Extensions;

namespace SimpleBitware.AspectNet.Tests.End2End;

public class GapClassTests
{
    private readonly GapClass testClass = new(10);
    
    [Test]
    public void Should_Not_Weave_Undecorated_Inherited_Constructor()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = Constants.InstanceConstructorMethodName;
        var activityKey = new ActivityKey(classType, methodName);

        //when
        var hasActivities = ActivitiesStorage.Activities.TryGetValue(activityKey, out _);

        //then
        Assert.That(hasActivities, Is.False);
    }

    [Test]
    public void Should_Not_Weave_Inherited_ExcludedMethod()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.ExcludedMethod);
        var activityKey = new ActivityKey(classType, methodName);

        //when
        testClass.ExcludedMethod();

        //then
        Assert.That(
            ActivitiesStorage.Activities.TryGetValue(activityKey, out _),
            Is.False);
    }
    
    [Test]
    public void Should_Not_Weave_Undecorated_Inherited_Method()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.MethodWithReturn);
        var activityKey = new ActivityKey(classType, methodName);

        //when
        _ = testClass.MethodWithReturn();

        //then
        Assert.That(
            ActivitiesStorage.Activities.TryGetValue(activityKey, out _),
            Is.False);
    }

    [Test]
    public void Should_Weave_Inherited_VoidMethod()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.VoidMethod);
        var context = new AspectNetAttributeContext
        {
            Instance = testClass,
            ClassType = classType,
            MemberName = methodName,
            Parameters = classType.GetMethodParameters(methodName)
        };
        var activityKey = context.GetActivityKey();
        ExpectedAspectAttribute[] expectedAspectAttributes =
        [
            new(typeof(RecordActivityAttribute), 10, context)
        ];
        var expectedActivities = expectedAspectAttributes.GetActivities().ToArray();

        //when
        testClass.VoidMethod();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ActivitiesStorage.Activities.TryGetValue(activityKey, out var activities), Is.True);
            Assert.That(activities, Is.Not.Null);
            Assert.That(activities!.All(activity => activity.Context.ReturnType is null), Is.True);
            Assert.That(activities!.ToExpectedActivities(), Is.EqualTo(expectedActivities).Using<ExpectedActivity>(ActivityComparer.Instance));
        }
    }

    [Test]
    public void Should_Skip_Method_Execution_When_Requested_By_OnEntry()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.SkippedMethod);
        var activityKey = new ActivityKey(classType, methodName);

        //when
        var result = testClass.SkippedMethod();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.Zero);
            Assert.That(ActivitiesStorage.Activities.TryGetValue(activityKey, out var activities), Is.True);
            Assert.That(activities!.Select(activity => activity.AspectMethodName),
                Is.EqualTo([nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(activities!.All(activity => activity.Context.ReturnType == typeof(int)), Is.True);
        }
    }

    [Test]
    public async Task Should_Skip_Async_Method_Execution_When_Requested_By_OnEntry()
    {
        //given
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.SkippedAsyncMethod);
        var activityKey = new ActivityKey(classType, methodName);

        //when
        var result = await testClass.SkippedAsyncMethod();

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(result, Is.Zero);
            Assert.That(ActivitiesStorage.Activities.TryGetValue(activityKey, out var activities), Is.True);
            Assert.That(activities!.Select(activity => activity.AspectMethodName),
                Is.EqualTo([nameof(IAspectNetAttribute.OnEntry), nameof(IAspectNetAttribute.OnSuccess), nameof(IAspectNetAttribute.OnExit)]));
            Assert.That(activities!.All(activity => activity.Context.ReturnType == typeof(Task<int>)), Is.True);
        }
    }

    [Test]
    public async Task Should_Weave_Inherited_AsyncValueTaskMethod()
    {
        //given
        const decimal inputParameter = 0;
        var classType = testClass.GetType();
        const string methodName = nameof(testClass.AsyncValueTaskMethod);
        var context = new AspectNetAttributeContext
        {
            Instance = testClass,
            ClassType = classType,
            MemberName = methodName,
            Parameters = classType.GetMethodParameters(methodName),
            Exception = new ArgumentException()
        };
        var activityKey = context.GetActivityKey();
        ExpectedAspectAttribute[] expectedAspectAttributes =
        [
            new(typeof(RecordActivityAttribute), 10, context)
        ];
        var expectedActivities = expectedAspectAttributes.GetActivities().ToArray();

        //when
        await Assert.ThrowsAsync<ArgumentException>(() => testClass.AsyncValueTaskMethod(inputParameter, CancellationToken.None).AsTask());
        var hasActivities = ActivitiesStorage.Activities.TryGetValue(activityKey, out var activities);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(hasActivities, Is.True);
            Assert.That(activities, Is.Not.Null);
            Assert.That(activities, Has.Count.EqualTo(expectedActivities.Length));
            Assert.That(activities!.ToExpectedActivities(), Is.EqualTo(expectedActivities).Using<ExpectedActivity>(ActivityComparer.Instance));
        }
    }
}
