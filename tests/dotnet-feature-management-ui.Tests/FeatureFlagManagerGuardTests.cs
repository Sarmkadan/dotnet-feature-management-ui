using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerGuardTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task SetAsync_NullOrWhitespaceName_ThrowsArgumentException(string? name)
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => manager.SetAsync(name!, true, "alice"));

        Assert.Empty(published);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ToggleAsync_NullOrWhitespaceName_ThrowsArgumentException(string? name)
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, out List<FeatureFlagChanged> published);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => manager.ToggleAsync(name!, "alice"));

        Assert.Empty(published);
    }

    [Fact]
    public async Task SetAndToggleAsync_ModifiedByLongerThan256Characters_ThrowsArgumentOutOfRange()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var manager = CreateManager(store, out List<FeatureFlagChanged> published);
        string tooLong = new('a', 300);

        var setException = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => manager.SetAsync("Beta", true, tooLong));
        Assert.Equal("modifiedBy", setException.ParamName);

        var toggleException = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => manager.ToggleAsync("Beta", tooLong));
        Assert.Equal("modifiedBy", toggleException.ParamName);

        FeatureFlagDescriptor? stored = await store.GetAsync("Beta");
        Assert.NotNull(stored);
        Assert.False(stored.Enabled);
        Assert.Empty(published);
    }

    private static FeatureFlagManager CreateManager(IFeatureFlagStore store, out List<FeatureFlagChanged> published)
    {
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var recorded = new List<FeatureFlagChanged>();
        notifier.Subscribe(change => recorded.Add(change));
        published = recorded;

        return new FeatureFlagManager(store, notifier, new FeatureManagementUiOptions());
    }
}
