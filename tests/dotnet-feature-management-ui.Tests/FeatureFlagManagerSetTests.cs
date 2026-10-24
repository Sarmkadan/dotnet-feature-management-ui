using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerSetTests
{
    [Fact]
    public async Task SetAsync_PersistsNewStateToStore()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out _);

        await manager.SetAsync("Beta", true, "alice");

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.True(stored.Enabled);
    }

    [Fact]
    public async Task SetAsync_PublishesFeatureFlagChanged()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);

        await manager.SetAsync("Beta", true, "alice");

        FeatureFlagChanged change = Assert.Single(published);
        Assert.Equal("Beta", change.Name);
        Assert.True(change.Enabled);
        Assert.Equal("alice", change.ModifiedBy);
    }

    [Fact]
    public async Task SetAsync_ReturnsDescriptorWithUpdatedState()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out _);

        FeatureFlagDescriptor result = await manager.SetAsync("Beta", true, "alice");

        Assert.True(result.Enabled);
        Assert.Equal("alice", result.ModifiedBy);
        Assert.NotNull(result.LastModifiedUtc);
        Assert.True(DateTimeOffset.UtcNow - result.LastModifiedUtc.Value < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task SetAsync_WhenAllowToggleFalse_Throws()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var options = new FeatureManagementUiOptions { AllowToggle = false };
        var manager = CreateManager(store, options, out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => manager.SetAsync("Beta", true, "alice"));

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.False(stored.Enabled);
        Assert.Empty(published);
    }

    [Fact]
    public async Task SetAsync_HiddenFeature_Throws()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("KillSwitch", false)]);
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("KillSwitch");
        var manager = CreateManager(store, options, out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => manager.SetAsync("KillSwitch", true, "alice"));

        FeatureFlagDescriptor? stored = await store.GetAsync("KillSwitch");
        Assert.NotNull(stored);
        Assert.False(stored.Enabled);
        Assert.Empty(published);
    }

    [Fact]
    public async Task SetAsync_UnknownFlag_ThrowsKeyNotFound()
    {
        var store = new InMemoryFeatureFlagStore();
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<KeyNotFoundException>(() => manager.SetAsync("Missing", true, "alice"));

        Assert.Empty(published);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SetAsync_NullOrWhitespaceName_ThrowsArgumentException(string name)
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, new FeatureManagementUiOptions(), out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => manager.SetAsync(name, true, "alice"));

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
