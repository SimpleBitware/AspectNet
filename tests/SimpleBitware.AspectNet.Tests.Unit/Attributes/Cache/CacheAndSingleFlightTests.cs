using SimpleBitware.AspectNet.Abstractions.Attributes;
using SimpleBitware.AspectNet.Abstractions.Runtime;
using SimpleBitware.AspectNet.Attributes;
using SimpleBitware.AspectNet.Tests.Unit.Helpers;

namespace SimpleBitware.AspectNet.Tests.Unit.Attributes.Cache;

/// <summary>
/// Tests cache and single-flight aspect composition.
/// </summary>
public class CacheAndSingleFlightTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task Execute_Should_Cache_Result_When_Combined_With_SingleFlight(bool asynchronous)
    {
        //given
        var member = Guid.NewGuid().ToString();
        IAspectNetAttribute[] aspects = [new CacheAttribute(), new SingleFlightAttribute()];
        var executions = 0;
        int Body() => ++executions;

        //when
        var first = await Execute(asynchronous, member, 1, aspects, Body);
        var cached = await Execute(asynchronous, member, 1, aspects, Body);
        var other = await Execute(asynchronous, member, 2, aspects, Body);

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
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var executions = 0;
        async Task<int> Body(AspectNetAttributeContext _)
        {
            var result = Interlocked.Increment(ref executions);
            await release.Task;
            return result;
        }

        //when
        var first = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, Body);
        var second = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, Body);
        var third = AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, Body);
        var other = AspectRunner.ExecuteAsync(CreateContext(member, true, 2), aspects, Body);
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
            release.TrySetResult();
        }

        var results = await Task.WhenAll(first, second, third, other).WaitAsync(TimeSpan.FromSeconds(5));
        var cached = await AspectRunner.ExecuteAsync(CreateContext(member, true, 1), aspects, Body);
        var otherCached = await AspectRunner.ExecuteAsync(CreateContext(member, true, 2), aspects, Body);

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(results, Is.EqualTo(new[] { 1, 1, 1, 2 }));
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
        using var release = new ManualResetEventSlim();
        using var entered = new ManualResetEventSlim();
        var executions = 0;
        int Body()
        {
            var result = Interlocked.Increment(ref executions);
            entered.Set();
            release.Wait();
            return result;
        }

        var leader = Task.Run(() => AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => Body()));
        const int followerCount = 2;
        using var followersStarted = new CountdownEvent(followerCount);
        var followerResults = new int[followerCount];
        var followerExceptions = new Exception?[followerCount];
        var followers = Enumerable.Range(0, followerCount).Select(index => new Thread(() =>
            {
                followersStarted.Signal();
                try
                {
                    followerResults[index] = AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => Body());
                }
                catch (Exception exception)
                {
                    followerExceptions[index] = exception;
                }
            })).ToArray();

        //when
        var followersLaunched = false;
        bool[] joined = [];
        try
        {
            Assert.That(entered.Wait(TimeSpan.FromSeconds(5)), Is.True);
            foreach (var follower in followers)
                follower.Start();
            followersLaunched = true;
            Assert.That(followersStarted.Wait(TimeSpan.FromSeconds(5)), Is.True);
            Assert.That(SpinWait.SpinUntil(
                () => followers.All(follower => (follower.ThreadState & System.Threading.ThreadState.WaitSleepJoin) != 0),
                TimeSpan.FromSeconds(5)), Is.True);
        }
        finally
        {
            release.Set();
            if (followersLaunched)
                joined = followers.Select(follower => follower.Join(TimeSpan.FromSeconds(5))).ToArray();
        }

        var leaderResult = await leader.WaitAsync(TimeSpan.FromSeconds(5));
        var cached = AspectRunner.Execute(CreateContext(member, false, 1), aspects, _ => Body());

        //then
        using (Assert.EnterMultipleScope())
        {
            Assert.That(joined, Has.All.True);
            Assert.That(followerExceptions, Has.All.Null);
            Assert.That(leaderResult, Is.EqualTo(1));
            Assert.That(followerResults, Is.EqualTo(new[] { 1, 1 }));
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
        var executions = 0;
        int Body() => ++executions;
        var first = await Execute(false, member, 1, aspects, Body);
        var cached = await Execute(false, member, 1, aspects, Body);

        //when
        await Task.Delay(350);
        var refreshed = await Execute(false, member, 1, aspects, Body);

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
        var executions = 0;
        int Body() => ++executions;

        //when
        var first = await Execute(false, member, 1, aspects, Body);
        var cached = await Execute(false, member, 1, aspects, Body);
        var second = await Execute(false, member, 2, aspects, Body);
        var reloaded = await Execute(false, member, 1, aspects, Body);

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
