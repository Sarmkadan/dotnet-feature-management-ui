using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerTimestampTests
{
    [Fact]
    public async Task SetAsync_ReturnedTimestampEqualsPersistedTimestamp()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("A", false)]);
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var published = new List<FeatureFlagChanged>();
        notifier.Subscribe(change => published.Add(change));
        var manager = new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions());

        FeatureFlagDescriptor returned = await manager.SetAsync("A", true, "alice");

        FeatureFlagDescriptor? persisted = await store.GetAsync("A");
        Assert.NotNull(persisted);
        Assert.NotNull(persisted.LastModifiedUtc);
        Assert.Equal(persisted.LastModifiedUtc, returned.LastModifiedUtc);

        FeatureFlagChanged change = Assert.Single(published);
        Assert.Equal(persisted.LastModifiedUtc, change.TimestampUtc);
    }

    [Fact]
    public async Task SetAsync_StoreWithoutAuditFields_UsesTimeProvider()
    {
        var expected = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var store = new NoAuditFieldsStore();
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var published = new List<FeatureFlagChanged>();
        notifier.Subscribe(change => published.Add(change));
        var manager = new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions(), new FixedTimeProvider(expected));

        FeatureFlagDescriptor returned = await manager.SetAsync("A", true, "alice");

        Assert.Equal(expected, returned.LastModifiedUtc);
        FeatureFlagChanged change = Assert.Single(published);
        Assert.Equal(expected, change.TimestampUtc);
    }

    private sealed class NoAuditFieldsStore : IFeatureFlagStore
    {
        public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<FeatureFlagDescriptor>>([new FeatureFlagDescriptor("A", false)]);

        public Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
            => Task.FromResult<FeatureFlagDescriptor?>(new FeatureFlagDescriptor("A", false));

        public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTimeOffset now)
        {
            _now = now;
        }

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
