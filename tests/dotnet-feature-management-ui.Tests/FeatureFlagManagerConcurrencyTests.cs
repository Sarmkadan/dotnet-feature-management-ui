using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerConcurrencyTests
{
    [Fact]
    public async Task ToggleAsync_ConcurrentCallsOnSameFlag_AreSerialized()
    {
        var inner = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("A", false)]);
        var store = new DelayingFeatureFlagStore(inner, async (_, _) => await Task.Delay(20));
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var published = new List<FeatureFlagChanged>();
        notifier.Subscribe(change => published.Add(change));

        var toggles = Enumerable.Range(0, 10)
            .Select(_ => new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions()).ToggleAsync("A", "alice"))
            .ToArray();

        await Task.WhenAll(toggles);

        FeatureFlagDescriptor? stored = await inner.GetAsync("A");
        Assert.NotNull(stored);
        Assert.False(stored.Enabled);

        Assert.Equal(10, published.Count);
        for (int i = 0; i < published.Count; i++)
        {
            Assert.Equal(i % 2 == 0, published[i].Enabled);
        }
    }

    [Fact]
    public async Task ToggleAsync_DifferentFlags_DoNotBlockEachOther()
    {
        string blockedName = "A";
        string otherName = FindNameOnDifferentGate(blockedName);

        var inner = new InMemoryFeatureFlagStore([
            new FeatureFlagDescriptor(blockedName, false),
            new FeatureFlagDescriptor(otherName, false),
        ]);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new DelayingFeatureFlagStore(inner, async (name, _) =>
        {
            if (name == blockedName)
            {
                entered.TrySetResult();
                await release.Task;
            }
        });

        var notifier = new InProcessFeatureFlagChangeNotifier();
        var manager = new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions());

        Task<FeatureFlagDescriptor> blocked = manager.ToggleAsync(blockedName, "alice");
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        FeatureFlagDescriptor other = await manager.ToggleAsync(otherName, "alice").WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(other.Enabled);

        release.TrySetResult();
        FeatureFlagDescriptor result = await blocked.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(result.Enabled);
    }

    /// <summary>
    /// Returns a flag name whose gate differs from the gate of <paramref name="name"/>, so the two toggles cannot share a lock.
    /// </summary>
    private static string FindNameOnDifferentGate(string name)
    {
        int gate = StringComparer.OrdinalIgnoreCase.GetHashCode(name) & 63;

        for (int i = 0; ; i++)
        {
            string candidate = "B" + i;
            if ((StringComparer.OrdinalIgnoreCase.GetHashCode(candidate) & 63) != gate)
            {
                return candidate;
            }
        }
    }

    /// <summary>
    /// Store decorator that runs a hook before each <see cref="GetAsync"/> call to widen race windows.
    /// </summary>
    private sealed class DelayingFeatureFlagStore : IFeatureFlagStore
    {
        private readonly IFeatureFlagStore _inner;
        private readonly Func<string, CancellationToken, Task> _beforeGet;

        public DelayingFeatureFlagStore(IFeatureFlagStore inner, Func<string, CancellationToken, Task> beforeGet)
        {
            _inner = inner;
            _beforeGet = beforeGet;
        }

        public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
            => _inner.GetAllAsync(cancellationToken);

        public async Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
        {
            await _beforeGet(name, cancellationToken);
            return await _inner.GetAsync(name, cancellationToken);
        }

        public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
            => _inner.SetAsync(name, enabled, modifiedBy, cancellationToken);
    }
}
