using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

/// <summary>
/// Tests cache and single-flight aspect composition.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class CacheAndSingleFlightTests : IDisposable
{
    private readonly TaskCompletionSource asyncRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ManualResetEventSlim syncRelease = new();
    private readonly ManualResetEventSlim syncEntered = new();
    private readonly Func<int> body;
    private readonly Func<int> blockingBody;
    private readonly Func<AspectNetAttributeContext, Task<int>> asyncBlockingBody;
    private int executions;

    public CacheAndSingleFlightTests()
    {
        body = () => Interlocked.Increment(ref executions);
        blockingBody = () =>
        {
            var result = Interlocked.Increment(ref executions);
            syncEntered.Set();
            syncRelease.Wait();
            return result;
        };
        asyncBlockingBody = async _ =>
        {
            var result = Interlocked.Increment(ref executions);
            await asyncRelease.Task;
            return result;
        };
    }

    void IDisposable.Dispose()
    {
        syncRelease.Dispose();
        syncEntered.Dispose();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Execute_Should_Cache_Result_When_Combined_With_SingleFlight(bool asynchronous)
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute(), new SingleFlightAttribute()];
        //when
        var first = await Execute(asynchronous, member, 1, aspects, body);
        var cached = await Execute(asynchronous, member, 1, aspects, body);
        var other = await Execute(asynchronous, member, 2, aspects, body);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(cached, Is.EqualTo(1));
            Assert.That(other, Is.EqualTo(2));
            Assert.That(executions, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task ExecuteAsync_Should_Share_Concurrent_Results_And_Cache_Each_Key()
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute(), new SingleFlightAttribute()];
        //when
        var first = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, asyncBlockingBody);
        var second = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, asyncBlockingBody);
        var third = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, asyncBlockingBody);
        var other = AspectRunner.ExecuteAsync(CreateContext(member, true, 2), aspects, asyncBlockingBody);
        try
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(third.IsCompleted, Is.False);
                Assert.That(other.IsCompleted, Is.False);
                Assert.That(executions, Is.EqualTo(2));
            }
        }
        finally
        {
            asyncRelease.TrySetResult();
        }

        var results = await Task.WhenAll(first, second, third, other).WaitAsync(TimeSpan.FromSeconds(5));
        var cached = await AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, asyncBlockingBody);
        var otherCached = await AspectRunner.ExecuteAsync(CreateContext(member, true, 2), aspects, asyncBlockingBody);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(results, Is.EqualTo([1, 1, 1, 2]));
            Assert.That(cached, Is.EqualTo(1));
            Assert.That(otherCached, Is.EqualTo(2));
            Assert.That(executions, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Execute_Should_Share_Concurrent_Result_When_Combined_With_SingleFlight()
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute(), new SingleFlightAttribute()];
        var leader = Task.Run(() => AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => blockingBody()));
        const int followerCount = 2;
        var followersStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startedCount = 0;
        var followerResults = new int[followerCount];
        var followerExceptions = new Exception?[followerCount];
        var followers = Enumerable.Range(0, followerCount).Select(index => new Thread(() =>
            {
                if (Interlocked.Increment(ref startedCount) == followerCount)
                    followersStarted.TrySetResult();
                followerResults[index] = AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => blockingBody());
            })).ToArray();

        //when
        var followersLaunched = false;
        bool[] joined = [];
        try
        {
            Assert.That(syncEntered.Wait(TimeSpan.FromSeconds(5)), Is.True);
            foreach (var follower in followers)
                follower.Start();
            followersLaunched = true;
            Assert.That(followersStarted.Task.Wait(TimeSpan.FromSeconds(5)), Is.True);
            Assert.That(SpinWait.SpinUntil(
                () => followers.All(follower => (follower.ThreadState & ThreadState.WaitSleepJoin) != 0),
                TimeSpan.FromSeconds(5)), Is.True);
        }
        finally
        {
            syncRelease.Set();
            if (followersLaunched)
                joined = followers.Select(follower => follower.Join(TimeSpan.FromSeconds(5))).ToArray();
        }

        var leaderResult = await leader.WaitAsync(TimeSpan.FromSeconds(5));
        var cached = AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => blockingBody());

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(joined, Has.All.True);
            Assert.That(followerExceptions, Has.All.Null);
            Assert.That(leaderResult, Is.EqualTo(1));
            Assert.That(followerResults, Is.EqualTo([1, 1]));
            Assert.That(cached, Is.EqualTo(1));
            Assert.That(executions, Is.EqualTo(1));
        }
    }

    [Test]
    public async Task Execute_Should_Expire_Cache_When_Combined_With_SingleFlight()
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute { Duration = "00:00:00.250" }, new SingleFlightAttribute()];
        var first = await Execute(false, member, 1, aspects, body);
        var cached = await Execute(false, member, 1, aspects, body);

        //when
        await Task.Delay(350);
        var refreshed = await Execute(false, member, 1, aspects, body);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(cached, Is.EqualTo(1));
            Assert.That(refreshed, Is.EqualTo(2));
            Assert.That(executions, Is.EqualTo(2));
        }
    }

    [Test]
    public async Task Execute_Should_Enforce_Size_Limit_When_Combined_With_SingleFlight()
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute { SizeLimit = 1 }, new SingleFlightAttribute()];
        //when
        var first = await Execute(false, member, 1, aspects, body);
        var cached = await Execute(false, member, 1, aspects, body);
        var second = await Execute(false, member, 2, aspects, body);
        var reloaded = await Execute(false, member, 1, aspects, body);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(1));
            Assert.That(cached, Is.EqualTo(1));
            Assert.That(second, Is.EqualTo(2));
            Assert.That(reloaded, Is.EqualTo(3));
            Assert.That(executions, Is.EqualTo(3));
        }
    }

    private static Task<int> Execute(bool asynchronous, string member, int value, IAspectNetAttribute[] aspects, Func<int> body)
    {
        var context = CreateContext(member, asynchronous, value);
        return asynchronous
            ? AspectRunner.ExecuteAsync(context, aspects, _ => Task.FromResult(body()))
            : Task.FromResult(AspectRunner.Execute(context, aspects, _ => body()));
    }

    private static AspectNetAttributeContext CreateContext(string member, bool asynchronous, int value)
        => CacheTestContextFactory.Create(
            asynchronous ? typeof(Task<int>) : typeof(int),
            member,
            parameters: [("value", new AspectNetParameterInfo(typeof(int), value))]);
}
