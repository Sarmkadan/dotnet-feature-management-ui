using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class CompositeFeatureFlagChangeNotifierTests
{
    private static FeatureFlagChanged CreateChange(string name = "Alpha") =>
        new(name, true, "tester", DateTimeOffset.UtcNow);

    [Fact]
    public async Task PublishAsync_ForwardsToEveryInnerNotifier()
    {
        var first = new RecordingNotifier();
        var second = new RecordingNotifier();
        var composite = new CompositeFeatureFlagChangeNotifier([first, second]);
        var change = CreateChange();

        await composite.PublishAsync(change);

        Assert.Equal([change], first.Received);
        Assert.Equal([change], second.Received);
    }

    [Fact]
    public async Task PublishAsync_PreservesInnerOrder()
    {
        var order = new List<int>();
        var composite = new CompositeFeatureFlagChangeNotifier(
        [
            new RecordingNotifier(_ => order.Add(0)),
            new RecordingNotifier(_ => order.Add(1)),
            new RecordingNotifier(_ => order.Add(2)),
        ]);

        await composite.PublishAsync(CreateChange());

        Assert.Equal([0, 1, 2], order);
    }

    [Fact]
    public async Task PublishAsync_RaisesOwnChangedEvent()
    {
        var composite = new CompositeFeatureFlagChangeNotifier([new RecordingNotifier()]);
        var change = CreateChange();
        var invocations = new List<FeatureFlagChanged>();

        composite.Changed += handler;
        await composite.PublishAsync(change);

        Assert.Single(invocations);
        Assert.Same(change, invocations[0]);

        Task handler(FeatureFlagChanged c)
        {
            invocations.Add(c);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PublishAsync_WithNoInnerNotifiers_StillRaisesOwnEvent()
    {
        var composite = new CompositeFeatureFlagChangeNotifier([]);
        var change = CreateChange();
        var invocations = new List<FeatureFlagChanged>();

        composite.Changed += handler;
        await composite.PublishAsync(change);

        Assert.Single(invocations);
        Assert.Same(change, invocations[0]);

        Task handler(FeatureFlagChanged c)
        {
            invocations.Add(c);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public void Constructor_NullCollection_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new CompositeFeatureFlagChangeNotifier(null!));
    }

    [Fact]
    public void Constructor_NullElement_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() =>
            new CompositeFeatureFlagChangeNotifier([new RecordingNotifier(), null!]));
    }

    [Fact]
    public async Task PublishAsync_NullChange_ThrowsArgumentNull()
    {
        var composite = new CompositeFeatureFlagChangeNotifier([new RecordingNotifier()]);

        await Assert.ThrowsAsync<ArgumentNullException>(() => composite.PublishAsync(null!));
    }

    /// <summary>
    /// Test double that records every published change and optionally runs a callback on publish.
    /// Its <see cref="Changed"/> event is never raised.
    /// </summary>
    private sealed class RecordingNotifier : IFeatureFlagChangeNotifier
    {
        private readonly Action<FeatureFlagChanged>? _onPublish;

        public RecordingNotifier(Action<FeatureFlagChanged>? onPublish = null)
        {
            _onPublish = onPublish;
        }

        public List<FeatureFlagChanged> Received { get; } = [];

        public event Func<FeatureFlagChanged, Task>? Changed
        {
            add { }
            remove { }
        }

        public Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
        {
            Received.Add(change);
            _onPublish?.Invoke(change);
            return Task.CompletedTask;
        }
    }
}
