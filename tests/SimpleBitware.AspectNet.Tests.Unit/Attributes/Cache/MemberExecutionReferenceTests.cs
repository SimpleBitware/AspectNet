using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

public class MemberExecutionReferenceTests
{
    [Test]
    public void Should_Consider_References_With_The_Same_Execution_Identity_Equal()
    {
        //given
        var instance = new object();
        var first = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) });
        var second = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) });

        //when
        var areEqual = first.Equals(second);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(areEqual, Is.True);
            Assert.That(first.Equals((object)second), Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        }
    }

    [Test]
    public void Should_Distinguish_References_With_Different_Execution_Identity()
    {
        //given
        var instance = new object();
        var otherInstance = new object();
        var baseline = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) });

        //when
        var differentClass = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) }, classType: typeof(string));
        var differentMember = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) }, memberName: "Other");
        var differentReturnType = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) }, returnType: typeof(string));
        var differentInstance = MemberExecutionReferenceFactory.Create(otherInstance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) });
        var differentParameterName = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["other"] = new(typeof(int), 42) });
        var differentParameterValue = MemberExecutionReferenceFactory.Create(instance, new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 43) });

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(baseline, Is.Not.EqualTo(differentClass));
            Assert.That(baseline, Is.Not.EqualTo(differentMember));
            Assert.That(baseline, Is.Not.EqualTo(differentReturnType));
            Assert.That(baseline, Is.Not.EqualTo(differentInstance));
            Assert.That(baseline, Is.Not.EqualTo(differentParameterName));
            Assert.That(baseline, Is.Not.EqualTo(differentParameterValue));
        }
    }

    [Test]
    public void Should_Ignore_Cancellation_Token_Parameters()
    {
        //given
        var instance = new object();
        var first = MemberExecutionReferenceFactory.Create(
            instance,
            new Dictionary<string, AspectNetParameterInfo>
            {
                ["value"] = new(typeof(int), null),
                ["cancellationToken"] = new(typeof(CancellationToken), new CancellationToken(canceled: false))
            });
        var second = MemberExecutionReferenceFactory.Create(
            instance,
            new Dictionary<string, AspectNetParameterInfo>
            {
                ["value"] = new(typeof(int), null),
                ["cancellationToken"] = new(typeof(CancellationToken), new CancellationToken(canceled: true))
            });

        //when
        var areEqual = first.Equals(second);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(areEqual, Is.True);
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        }
    }

    [Test]
    public void ToString_Should_Include_Class_Member_And_Parameter_Names()
    {
        //given
        var reference = MemberExecutionReferenceFactory.Create(new object(), new Dictionary<string, AspectNetParameterInfo> 
            { ["value"] = new(typeof(int), 42) });

        //when
        var result = reference.ToString();

        //then
        Assert.That(result, Is.EqualTo($"{typeof(MemberExecutionReferenceTests)}.Execute(value)"));
    }
}
