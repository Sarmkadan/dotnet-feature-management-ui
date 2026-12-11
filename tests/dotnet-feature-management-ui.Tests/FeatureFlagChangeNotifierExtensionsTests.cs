using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagChangeNotifierExtensionsTests
{
    private static FeatureFlagChanged CreateChange(string name = "Checkout.V2") =>
        new(name, true, "tester", DateTimeOffset.UtcNow);

    [Fact]
    public async Task Subscribe_Func_ReceivesChange()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var change = CreateChange();
        FeatureFlagChanged? received = null;
        Func<FeatureFlagChanged, Task> handler = c =>
        {
            received = c;
            return Task.CompletedTask;
        };

        using var subscription = notifier.Subscribe(handler);
        await notifier.PublishAsync(change);

        Assert.Same(change, received);
    }

    [Fact]
    public async Task Subscribe_Action_ReceivesChange()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var change = CreateChange();
        FeatureFlagChanged? received = null;
        Action<FeatureFlagChanged> handler = c => received = c;

        using var subscription = notifier.Subscribe(handler);
        await notifier.PublishAsync(change);

        Assert.Same(change, received);
    }

    [Fact]
    public async Task Dispose_StopsDelivery()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Action<FeatureFlagChanged> handler = _ => invocations++;

        IDisposable subscription = notifier.Subscribe(handler);
        await notifier.PublishAsync(CreateChange());
        subscription.Dispose();
        await notifier.PublishAsync(CreateChange());

        Assert.Equal(1, invocations);
    }

    [Fact]
    public async Task Dispose_Twice_IsIdempotent()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Action<FeatureFlagChanged> handler = _ => invocations++;

        IDisposable first = notifier.Subscribe(handler);
        using var second = notifier.Subscribe(handler);
        first.Dispose();
        first.Dispose();
        await notifier.PublishAsync(CreateChange());

        Assert.Equal(1, invocations);
    }

    [Fact]
    public async Task Dispose_Twice_WithSameFuncHandler_RemovesOnlyOneSubscription()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Func<FeatureFlagChanged, Task> handler = _ =>
        {
            invocations++;
            return Task.CompletedTask;
        };

        IDisposable first = notifier.Subscribe(handler);
        using var second = notifier.Subscribe(handler);
        first.Dispose();
        first.Dispose();
        await notifier.PublishAsync(CreateChange());

        Assert.Equal(1, invocations);
    }

    [Fact]
    public async Task Subscribe_ByName_FiltersOtherFlags()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Func<FeatureFlagChanged, Task> handler = _ =>
        {
            invocations++;
            return Task.CompletedTask;
        };

        using var subscription = notifier.Subscribe("Checkout.V2", handler);
        await notifier.PublishAsync(CreateChange("Other"));

        Assert.Equal(0, invocations);

        await notifier.PublishAsync(CreateChange("Checkout.V2"));

        Assert.Equal(1, invocations);
    }

    [Fact]
    public async Task Subscribe_ByName_IsCaseInsensitive()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        FeatureFlagChanged? received = null;
        Func<FeatureFlagChanged, Task> handler = c =>
        {
            received = c;
            return Task.CompletedTask;
        };

        using var subscription = notifier.Subscribe("Checkout.V2", handler);
        var change = CreateChange("checkout.v2");
        await notifier.PublishAsync(change);

        Assert.Same(change, received);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Subscribe_ByName_InvalidName_Throws(string? featureName)
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        Func<FeatureFlagChanged, Task> handler = _ => Task.CompletedTask;

        var exception = Assert.Throws<ArgumentException>(() => notifier.Subscribe(featureName!, handler));

        Assert.Equal("featureName", exception.ParamName);
    }

    [Fact]
    public void Subscribe_NullNotifier_Throws()
    {
        IFeatureFlagChangeNotifier notifier = null!;
        Func<FeatureFlagChanged, Task> asyncHandler = _ => Task.CompletedTask;
        Action<FeatureFlagChanged> syncHandler = _ => { };

        var asyncException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe(asyncHandler));
        var syncException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe(syncHandler));
        var namedException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe("Checkout.V2", asyncHandler));

        Assert.Equal("notifier", asyncException.ParamName);
        Assert.Equal("notifier", syncException.ParamName);
        Assert.Equal("notifier", namedException.ParamName);
    }

    [Fact]
    public void Subscribe_NullHandler_Throws()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        Func<FeatureFlagChanged, Task> asyncHandler = null!;
        Action<FeatureFlagChanged> syncHandler = null!;

        var asyncException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe(asyncHandler));
        var syncException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe(syncHandler));
        var namedException = Assert.Throws<ArgumentNullException>(() => notifier.Subscribe("Checkout.V2", asyncHandler));

        Assert.Equal("handler", asyncException.ParamName);
        Assert.Equal("handler", syncException.ParamName);
        Assert.Equal("handler", namedException.ParamName);
    }

    [Fact]
    public async Task Subscribe_WithNullNotifierInstance_NoOp()
    {
        var notifier = NullFeatureFlagChangeNotifier.Instance;
        var invocations = 0;
        Action<FeatureFlagChanged> handler = _ => invocations++;

        using var subscription = notifier.Subscribe(handler);
        await notifier.PublishAsync(CreateChange());
        subscription.Dispose();

        Assert.Equal(0, invocations);
    }

    [Fact]
    public async Task Dispose_ConcurrentFromManyThreads_UnsubscribesOnce()
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var invocations = 0;
        Func<FeatureFlagChanged, Task> handler = _ =>
        {
            invocations++;
            return Task.CompletedTask;
        };

        using var kept = notifier.Subscribe(handler);
        IDisposable disposed = notifier.Subscribe(handler);
        Parallel.For(0, 100, _ => disposed.Dispose());
        await notifier.PublishAsync(CreateChange());

        Assert.Equal(1, invocations);
    }
}
