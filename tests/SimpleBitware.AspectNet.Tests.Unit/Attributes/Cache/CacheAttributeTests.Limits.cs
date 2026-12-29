using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Attributes.Cache;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

public partial class CacheAttributeTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void OnEntry_Should_Return_Cached_Property_Value_When_Called_Again(bool asynchronous)
    {
        //given
        var attribute = new CacheAttribute();
        var member = Guid.NewGuid().ToString();
        var first = CreateCacheContext(member, asynchronous);
        var second = CreateCacheContext(member, asynchronous);

        //when
        Store(attribute, first, "value");
        attribute.OnEntry(second);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.SkipMethodExecution, Is.True);
            Assert.That(second.ReturnValue, Is.EqualTo("value"));
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task OnEntry_Should_Miss_When_Entry_Expires(bool asynchronous)
    {
        //given
        var attribute = new CacheAttribute { Duration = "00:00:00.250" };
        var member = Guid.NewGuid().ToString();
        Store(attribute, CreateCacheContext(member, asynchronous), "value");
        var cached = CreateCacheContext(member, asynchronous);
        attribute.OnEntry(cached);

        //when
        await Task.Delay(350);
        var expired = CreateCacheContext(member, asynchronous);
        attribute.OnEntry(expired);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cached.SkipMethodExecution, Is.True);
            Assert.That(cached.ReturnValue, Is.EqualTo("value"));
            Assert.That(expired.SkipMethodExecution, Is.False);
        }
    }

    [TestCase(false, false)]
    [TestCase(false, true)]
    [TestCase(true, false)]
    [TestCase(true, true)]
    public void OnEntry_Should_Evict_Oldest_Entry_When_Limit_Is_Exceeded(bool asynchronous, bool memoryLimit)
    {
        //given
        var attribute = memoryLimit
            ? new CacheAttribute { MemoryLimit = 48 }
            : new CacheAttribute { SizeLimit = 1 };
        var member = Guid.NewGuid().ToString();
        Store(attribute, CreateCacheContext(member, asynchronous, 1), "AAAAAAAAAA");
        var cachedFirst = CreateCacheContext(member, asynchronous, 1);
        attribute.OnEntry(cachedFirst);
        Store(attribute, CreateCacheContext(member, asynchronous, 2), "BBBBBBBBBB");

        //when
        var cachedSecond = CreateCacheContext(member, asynchronous, 2);
        var evictedFirst = CreateCacheContext(member, asynchronous, 1);
        attribute.OnEntry(cachedSecond);
        attribute.OnEntry(evictedFirst);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(cachedFirst.SkipMethodExecution, Is.True);
            Assert.That(cachedFirst.ReturnValue, Is.EqualTo("AAAAAAAAAA"));
            Assert.That(cachedSecond.SkipMethodExecution, Is.True);
            Assert.That(cachedSecond.ReturnValue, Is.EqualTo("BBBBBBBBBB"));
            Assert.That(evictedFirst.SkipMethodExecution, Is.False);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OnSuccess_Should_Throw_When_Entry_Exceeds_Memory_Limit(bool asynchronous)
    {
        //given
        var attribute = new CacheAttribute { MemoryLimit = 32 };
        var context = CreateCacheContext(Guid.NewGuid().ToString(), asynchronous, 1);
        attribute.OnEntry(context);
        context.ReturnValue = new string('A', 100);

        //when
        var exception = Assert.Throws<InvalidOperationException>(() => attribute.OnSuccess(context));

        //then
        Assert.That(exception!.Message, Does.Contain(nameof(CacheAttribute.MemoryLimit)));
    }

    [TestCase(CachePolicy.PerClass, true)]
    [TestCase(CachePolicy.PerInstance, false)]
    public void OnEntry_Should_Respect_Cache_Policy_Across_Instances(CachePolicy policy, bool shared)
    {
        //given
        var attribute = new CacheAttribute { CachePolicy = policy };
        var member = Guid.NewGuid().ToString();
        var first = CreateCacheContext(member, false, 1, new object());
        var second = CreateCacheContext(member, false, 1, new object());
        Store(attribute, first, "value");

        //when
        attribute.OnEntry(second);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(second.SkipMethodExecution, Is.EqualTo(shared));
            Assert.That(second.ReturnValue, Is.EqualTo(shared ? "value" : null));
        }
    }

    [Test]
    public void OnEntry_Should_Evict_Shared_Entry_When_Another_Instance_Exceeds_Limit()
    {
        //given
        var attribute = new CacheAttribute { CachePolicy = CachePolicy.PerClass, SizeLimit = 1 };
        var member = Guid.NewGuid().ToString();
        var firstInstance = new object();
        var secondInstance = new object();
        Store(attribute, CreateCacheContext(member, false, 1, firstInstance), "first");
        var shared = CreateCacheContext(member, false, 1, secondInstance);
        attribute.OnEntry(shared);

        //when
        Store(attribute, CreateCacheContext(member, false, 2, secondInstance), "second");
        var evicted = CreateCacheContext(member, false, 1, firstInstance);
        attribute.OnEntry(evicted);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(shared.SkipMethodExecution, Is.True);
            Assert.That(shared.ReturnValue, Is.EqualTo("first"));
            Assert.That(evicted.SkipMethodExecution, Is.False);
        }
    }

    [TestCase(CachePolicy.PerClass)]
    [TestCase(CachePolicy.PerInstance)]
    public void OnEntry_Should_Keep_Limits_Separate_For_Each_Member_And_Class(CachePolicy policy)
    {
        //given
        var attribute = new CacheAttribute { CachePolicy = policy, SizeLimit = 1 };
        var memberA = Guid.NewGuid().ToString();
        var memberB = Guid.NewGuid().ToString();
        var instance = new object();
        Store(attribute, CreateCacheContext(memberA, false, 1, instance), "A");
        Store(attribute, CreateCacheContext(memberB, false, 1, instance), "B");
        AspectNetAttributeContext OtherClassContext() => new()
        {
            ClassType = typeof(string),
            Instance = instance,
            MemberName = memberA,
            ReturnType = typeof(string),
            Parameters = new Dictionary<string, AspectNetParameterInfo>
            {
                ["value"] = new(typeof(int), 1)
            }
        };
        Store(attribute, OtherClassContext(), "other");

        //when
        Store(attribute, CreateCacheContext(memberA, false, 2, instance), "A2");
        var evicted = CreateCacheContext(memberA, false, 1, instance);
        var memberBHit = CreateCacheContext(memberB, false, 1, instance);
        var otherClassHit = OtherClassContext();
        attribute.OnEntry(evicted);
        attribute.OnEntry(memberBHit);
        attribute.OnEntry(otherClassHit);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(evicted.SkipMethodExecution, Is.False);
            Assert.That(memberBHit.SkipMethodExecution, Is.True);
            Assert.That(memberBHit.ReturnValue, Is.EqualTo("B"));
            Assert.That(otherClassHit.SkipMethodExecution, Is.True);
            Assert.That(otherClassHit.ReturnValue, Is.EqualTo("other"));
        }
    }

    [Test]
    public void OnEntry_Should_Keep_Limits_Separate_For_Different_Signatures()
    {
        //given
        var attribute = new CacheAttribute { SizeLimit = 1 };
        var member = Guid.NewGuid().ToString();
        AspectNetAttributeContext Context(Type returnType, Type parameterType, object value) => new()
        {
            ClassType = typeof(CacheAttributeTests),
            MemberName = member,
            ReturnType = returnType,
            Parameters = new Dictionary<string, AspectNetParameterInfo>
            {
                ["value"] = new(parameterType, value)
            }
        };
        Store(attribute, Context(typeof(string), typeof(int), 1), "first");
        Store(attribute, Context(typeof(string), typeof(long), 1L), "second");
        Store(attribute, Context(typeof(object), typeof(int), 1), "third");

        //when
        var first = Context(typeof(string), typeof(int), 1);
        var second = Context(typeof(string), typeof(long), 1L);
        var third = Context(typeof(object), typeof(int), 1);
        attribute.OnEntry(first);
        attribute.OnEntry(second);
        attribute.OnEntry(third);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.SkipMethodExecution, Is.True);
            Assert.That(first.ReturnValue, Is.EqualTo("first"));
            Assert.That(second.SkipMethodExecution, Is.True);
            Assert.That(second.ReturnValue, Is.EqualTo("second"));
            Assert.That(third.SkipMethodExecution, Is.True);
            Assert.That(third.ReturnValue, Is.EqualTo("third"));
        }
    }

    private static AspectNetAttributeContext CreateCacheContext(string member, bool asynchronous, int? value = null, object? instance = null)
    {
        var returnType = asynchronous ? typeof(Task<string>) : typeof(string);
        return value is null
            ? CacheTestContextFactory.Create(returnType, member, instance)
            : CacheTestContextFactory.Create(returnType, member, instance, ("value", new AspectNetParameterInfo(typeof(int), value.Value)));
    }

    private static void Store(CacheAttribute attribute, AspectNetAttributeContext context, string value)
    {
        attribute.OnEntry(context);
        context.ReturnValue = value;
        attribute.OnSuccess(context);
        attribute.OnExit(context);
    }
}
