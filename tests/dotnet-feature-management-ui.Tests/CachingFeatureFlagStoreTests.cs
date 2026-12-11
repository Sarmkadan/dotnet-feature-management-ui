using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class CachingFeatureFlagStoreTests
{
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(1);

    [Fact]
    public async Task GetAllAsync_SecondCallWithinTtl_HitsCache()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore());
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        await store.GetAllAsync();
        await store.GetAllAsync();

        Assert.Equal(1, inner.GetAllCalls);
    }

    [Fact]
    public async Task GetAllAsync_AfterTtlExpires_RefreshesFromInner()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore());
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        await store.GetAllAsync();
        clock.Now += Ttl + TimeSpan.FromSeconds(1);
        await store.GetAllAsync();

        Assert.Equal(2, inner.GetAllCalls);
    }

    [Fact]
    public async Task GetAsync_UsesCachedList()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            new FeatureFlagDescriptor("Beta", false),
        ]));
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        await store.GetAsync("Alpha");
        await store.GetAsync("Beta");

        Assert.Equal(1, inner.GetAllCalls);
    }

    [Fact]
    public async Task GetAsync_Unknown_ReturnsNull()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
        ]));
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        FeatureFlagDescriptor? result = await store.GetAsync("Missing");

        Assert.Null(result);
    }

    [Fact]
    public async Task SetAsync_InvalidatesCache()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", false),
        ]));
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        await store.GetAllAsync();
        await store.SetAsync("Alpha", true, "tester");
        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Equal(2, inner.GetAllCalls);
        Assert.Contains(result, flag => flag.Name == "Alpha" && flag.Enabled);
    }

    [Fact]
    public async Task Invalidate_ForcesRefresh()
    {
        var inner = new CountingStore(new InMemoryFeatureFlagStore());
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        await store.GetAllAsync();
        store.Invalidate();
        await store.GetAllAsync();

        Assert.Equal(2, inner.GetAllCalls);
    }

    [Fact]
    public async Task GetAllAsync_InvalidatedDuringLoad_DoesNotCacheStaleSnapshot()
    {
        var release = new TaskCompletionSource();
        var entered = new TaskCompletionSource();
        var inner = new GatedStore(new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("A", false),
        ]), entered, release.Task);
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        Task<IReadOnlyList<FeatureFlagDescriptor>> firstLoad = store.GetAllAsync();
        await entered.Task;

        await store.SetAsync("A", true, "tester");
        release.SetResult();
        await firstLoad;

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Equal(2, inner.GetAllCalls);
        Assert.Contains(result, flag => flag.Name == "A" && flag.Enabled);
    }

    [Fact]
    public async Task Invalidate_ConcurrentWithReads_NeverThrows()
    {
        var inner = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
        ]);
        var clock = new ManualTimeProvider { Now = DateTimeOffset.UtcNow };
        var store = new CachingFeatureFlagStore(inner, Ttl, clock);

        Task[] tasks = Enumerable.Range(0, 1000)
            .Select(i => Task.Run(async () =>
            {
                if (i % 2 == 0)
                {
                    store.Invalidate();
                }

                IReadOnlyList<FeatureFlagDescriptor> flags = await store.GetAllAsync();
                Assert.NotNull(flags);
            }))
            .ToArray();

        await Task.WhenAll(tasks);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveTtl_ThrowsArgumentOutOfRange(int seconds)
    {
        var inner = new InMemoryFeatureFlagStore();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CachingFeatureFlagStore(inner, TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Constructor_NullInner_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new CachingFeatureFlagStore(null!, Ttl));
    }

    /// <summary>
    /// Store wrapper whose first <see cref="GetAllAsync"/> reads the inner snapshot, signals <c>entered</c>, and then
    /// waits on <c>release</c> before returning that (now possibly stale) snapshot. Later calls are not gated.
    /// </summary>
    private sealed class GatedStore(
        IFeatureFlagStore inner,
        TaskCompletionSource entered,
        Task release) : IFeatureFlagStore
    {
        public int GetAllCalls { get; private set; }

        public async Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            GetAllCalls++;
            bool gated = GetAllCalls == 1;

            IReadOnlyList<FeatureFlagDescriptor> snapshot = await inner.GetAllAsync(cancellationToken);

            if (gated)
            {
                entered.SetResult();
                await release;
            }

            return snapshot;
        }

        public Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
        {
            return inner.GetAsync(name, cancellationToken);
        }

        public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
        {
            return inner.SetAsync(name, enabled, modifiedBy, cancellationToken);
        }
    }

    /// <summary>
    /// Store wrapper that counts <see cref="GetAllAsync"/> calls and delegates everything to an inner store.
    /// </summary>
    private sealed class CountingStore(IFeatureFlagStore inner) : IFeatureFlagStore
    {
        public int GetAllCalls { get; private set; }

        public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            GetAllCalls++;
            return inner.GetAllAsync(cancellationToken);
        }

        public Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
        {
            return inner.GetAsync(name, cancellationToken);
        }

        public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
        {
            return inner.SetAsync(name, enabled, modifiedBy, cancellationToken);
        }
    }

    /// <summary>
    /// <see cref="TimeProvider"/> whose current time is set explicitly by the test.
    /// </summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
