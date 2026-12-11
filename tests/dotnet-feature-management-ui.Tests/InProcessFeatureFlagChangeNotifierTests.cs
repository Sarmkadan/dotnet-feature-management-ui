using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class InProcessFeatureFlagChangeNotifierTests
{
    private static FeatureFlagChanged CreateChange(string name = "Alpha") =>
        new(name, true, "tester", DateTimeOffset.UtcNow);

    [Fact]
    public async Task PublishAsync_NoSubscribers_DoesNotThrow()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();

        await notifier.PublishAsync(CreateChange());
    }

    [Fact]
    public async Task PublishAsync_InvokesSingleSubscriberWithSameChange()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var change = CreateChange();
        FeatureFlagChanged? received = null;

        notifier.Changed += handler;
        await notifier.PublishAsync(change);

        Assert.Same(change, received);

        Task handler(FeatureFlagChanged c)
        {
            received = c;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PublishAsync_InvokesAllSubscribersInSubscriptionOrder()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var order = new List<int>();

        notifier.Changed += First;
        notifier.Changed += Second;
        notifier.Changed += Third;
        await notifier.PublishAsync(CreateChange());

        Assert.Equal([1, 2, 3], order);

        Task First(FeatureFlagChanged _)
        {
            order.Add(1);
            return Task.CompletedTask;
        }

        Task Second(FeatureFlagChanged _)
        {
            order.Add(2);
            return Task.CompletedTask;
        }

        Task Third(FeatureFlagChanged _)
        {
            order.Add(3);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PublishAsync_AfterUnsubscribe_HandlerNotInvoked()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Func<FeatureFlagChanged, Task> handler = _ =>
        {
            invocations++;
            return Task.CompletedTask;
        };

        notifier.Changed += handler;
        notifier.Changed -= handler;
        await notifier.PublishAsync(CreateChange());

        Assert.Equal(0, invocations);
    }

    [Fact]
    public async Task PublishAsync_HandlerThrows_OtherHandlersStillRun()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var secondCalled = false;

        notifier.Changed += _ => throw new InvalidOperationException("boom");
        notifier.Changed += _ =>
        {
            secondCalled = true;
            return Task.CompletedTask;
        };

        await Assert.ThrowsAsync<AggregateException>(() => notifier.PublishAsync(CreateChange()));
        Assert.True(secondCalled);
    }

    [Fact]
    public async Task PublishAsync_NullChange_ThrowsArgumentNull()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();

        await Assert.ThrowsAsync<ArgumentNullException>(() => notifier.PublishAsync(null!));
    }

    [Fact]
    public async Task PublishAsync_AwaitsAsyncHandlers()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var flagSet = false;

        notifier.Changed += async _ =>
        {
            await Task.Delay(10);
            flagSet = true;
        };
        await notifier.PublishAsync(CreateChange());

        Assert.True(flagSet);
    }

    [Fact]
    public async Task PublishAsync_TokenCancelledByFirstHandler_StillInvokesRemainingHandlers()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        using var cts = new CancellationTokenSource();
        var invoked = new List<int>();

        notifier.Changed += _ =>
        {
            invoked.Add(1);
            cts.Cancel();
            return Task.CompletedTask;
        };
        notifier.Changed += _ =>
        {
            invoked.Add(2);
            return Task.CompletedTask;
        };
        notifier.Changed += _ =>
        {
            invoked.Add(3);
            return Task.CompletedTask;
        };

        await notifier.PublishAsync(CreateChange(), cts.Token);

        Assert.Equal([1, 2, 3], invoked);
    }

    [Fact]
    public async Task PublishAsync_TokenCancelledBeforeStart_ThrowsAndInvokesNothing()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var invocations = 0;

        notifier.Changed += _ =>
        {
            invocations++;
            return Task.CompletedTask;
        };

        await Assert.ThrowsAsync<OperationCanceledException>(() => notifier.PublishAsync(CreateChange(), cts.Token));
        Assert.Equal(0, invocations);
    }

    [Fact]
    public async Task PublishAsync_SingleHandlerThrows_AggregateHasOneInner()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var expected = new InvalidOperationException("boom");

        notifier.Changed += _ => throw expected;

        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => notifier.PublishAsync(CreateChange()));
        Assert.Single(aggregate.InnerExceptions);
        Assert.Same(expected, aggregate.InnerExceptions[0]);
    }
}
