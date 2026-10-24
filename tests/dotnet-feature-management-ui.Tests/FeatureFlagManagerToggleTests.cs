using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerToggleTests
{
    [Fact]
    public async Task ToggleAsync_EnabledFlag_BecomesDisabled()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", true)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out _);

        FeatureFlagDescriptor result = await manager.ToggleAsync("Beta", "alice");

        Assert.False(result.Enabled);

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.False(stored.Enabled);
    }

    [Fact]
    public async Task ToggleAsync_DisabledFlag_BecomesEnabled()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out _);

        FeatureFlagDescriptor result = await manager.ToggleAsync("Beta", "alice");

        Assert.True(result.Enabled);

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.True(stored.Enabled);
    }

    [Fact]
    public async Task ToggleAsync_Twice_RestoresOriginalState()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", true)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out _);

        await manager.ToggleAsync("Beta", "alice");
        FeatureFlagDescriptor result = await manager.ToggleAsync("Beta", "alice");

        Assert.True(result.Enabled);

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.True(stored.Enabled);
    }

    [Fact]
    public async Task ToggleAsync_PublishesChangeWithNewState()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", true)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);

        await manager.ToggleAsync("Beta", "alice");

        FeatureFlagChanged change = Assert.Single(published);
        Assert.Equal("Beta", change.Name);
        Assert.False(change.Enabled);
        Assert.Equal("alice", change.ModifiedBy);
    }

    [Fact]
    public async Task ToggleAsync_UnknownFlag_ThrowsKeyNotFound()
    {
        var store = new InMemoryFeatureFlagStore();
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<KeyNotFoundException>(() => manager.ToggleAsync("Missing", "alice"));

        Assert.Empty(published);
    }

    [Fact]
    public async Task ToggleAsync_ReadOnlyOptions_ThrowsAndDoesNotPublish()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", true)]);
        var options = new FeatureManagementUiOptions { AllowToggle = false };
        var manager = CreateManager(store, options, out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => manager.ToggleAsync("Beta", "alice"));

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.True(stored.Enabled);
        Assert.Empty(published);
    }

    [Fact]
    public async Task ToggleAsync_CancelledToken_ThrowsOperationCanceled()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", true)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.ToggleAsync("Beta", "alice", cts.Token));

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.True(stored.Enabled);
        Assert.Empty(published);
    }

    private static FeatureFlagManager CreateManager(
        IFeatureFlagStore store,
        FeatureManagementUiOptions options,
        out List<FeatureFlagChanged> published)
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var recorded = new List<FeatureFlagChanged>();
        notifier.Subscribe(change => recorded.Add(change));
        published = recorded;

        return new FeatureFlagManager(store, notifier, options);
    }
}
