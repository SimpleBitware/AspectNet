using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;
using Moq;
using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.DistributedCache;

public sealed class DistributedCacheAttributeTests
{
    [Test]
    public void OnEntry_Should_Return_Previously_Stored_Result()
    {
        //given
        var (cache, entries) = CreateCacheMock();
        var serviceProvider = CreateServiceProvider(cache);
        var attribute = new DistributedCacheAttribute { KeyPrefix = "products:", Duration = "00:05:00" };
        var memberName = Guid.NewGuid().ToString("N");
        var firstContext = CreateContext(serviceProvider.Object, memberName, 42);
        var secondContext = CreateContext(serviceProvider.Object, memberName, 42);

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 17;
        attribute.OnSuccess(firstContext);
        attribute.OnExit(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstContext.SkipMethodExecution, Is.False);
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(secondContext.ReturnValue, Is.EqualTo(17));
            Assert.That(entries.Keys.Single(), Does.StartWith("products:"));
        }
    }

    [Test]
    public void OnEntry_Should_Use_Parameter_Values_In_Distributed_Cache_Key()
    {
        //given
        var (cache, _) = CreateCacheMock();
        var serviceProvider = CreateServiceProvider(cache);
        var attribute = new DistributedCacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var firstContext = CreateContext(serviceProvider.Object, memberName, 42);
        var differentArgumentContext = CreateContext(serviceProvider.Object, memberName, 43);

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 17;
        attribute.OnSuccess(firstContext);
        attribute.OnEntry(differentArgumentContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(differentArgumentContext.SkipMethodExecution, Is.False);
            Assert.That(differentArgumentContext.ReturnValue, Is.Null);
        }
    }

    [Test]
    public void OnEntry_Should_Cache_Task_Result_By_Its_Result_Type()
    {
        //given
        var (cache, _) = CreateCacheMock();
        var serviceProvider = CreateServiceProvider(cache);
        var attribute = new DistributedCacheAttribute();
        var memberName = Guid.NewGuid().ToString("N");
        var firstContext = CreateContext(serviceProvider.Object, memberName, 42, typeof(Task<int>));
        var secondContext = CreateContext(serviceProvider.Object, memberName, 42, typeof(Task<int>));

        //when
        attribute.OnEntry(firstContext);
        firstContext.ReturnValue = 23;
        attribute.OnSuccess(firstContext);
        attribute.OnEntry(secondContext);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(secondContext.SkipMethodExecution, Is.True);
            Assert.That(secondContext.ReturnValue, Is.EqualTo(23));
        }
    }

    [Test]
    public void OnEntry_Should_Throw_When_Distributed_Cache_Is_Not_Registered()
    {
        //given
        var context = CacheTestContextFactory.Create(typeof(int), Guid.NewGuid().ToString("N"));
        context.ServiceProvider = new Mock<IServiceProvider>().Object;

        //when / then
        Assert.That(
            () => new DistributedCacheAttribute().OnEntry(context),
            Throws.TypeOf<InvalidOperationException>().With.Message.Contains(nameof(IDistributedCache)));
    }

    private static AspectNetAttributeContext CreateContext(
        IServiceProvider serviceProvider,
        string memberName,
        int argument,
        Type? returnType = null)
    {
        var context = CacheTestContextFactory.Create(
            returnType ?? typeof(int),
            memberName,
            parameters: [("value", new AspectNetParameterInfo(typeof(int), argument))]);
        context.ServiceProvider = serviceProvider;
        return context;
    }

    private static (Mock<IDistributedCache> Cache, ConcurrentDictionary<string, byte[]> Entries) CreateCacheMock()
    {
        var entries = new ConcurrentDictionary<string, byte[]>(StringComparer.Ordinal);
        var cache = new Mock<IDistributedCache>();
        cache.Setup(distributedCache => distributedCache.Get(It.IsAny<string>()))
            .Returns((string key) => entries.TryGetValue(key, out var value) ? [.. value] : null!);
        cache.Setup(distributedCache => distributedCache.Set(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<DistributedCacheEntryOptions>()))
            .Callback<string, byte[], DistributedCacheEntryOptions>(
                (key, value, _) => entries[key] = [.. value]);

        return (cache, entries);
    }

    private static Mock<IServiceProvider> CreateServiceProvider(Mock<IDistributedCache> cache)
    {
        var serviceProvider = new Mock<IServiceProvider>();
        serviceProvider.Setup(provider => provider.GetService(typeof(IDistributedCache)))
            .Returns(cache.Object);

        return serviceProvider;
    }
}
