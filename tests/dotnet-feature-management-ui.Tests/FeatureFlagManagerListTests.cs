using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagManagerListTests
{
    [Fact]
    public async Task ListAsync_ReturnsAllFlagsFromStore()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            new FeatureFlagDescriptor("Beta", false),
            new FeatureFlagDescriptor("Gamma", true),
        ]);
        var manager = CreateManager(store, new FeatureManagementUiOptions());

        IReadOnlyList<FeatureFlagDescriptor> result = await manager.ListAsync();

        Assert.Equal(3, result.Count);
        Assert.Contains(result, flag => flag.Name == "Alpha" && flag.Enabled);
        Assert.Contains(result, flag => flag.Name == "Beta" && !flag.Enabled);
        Assert.Contains(result, flag => flag.Name == "Gamma" && flag.Enabled);
    }

    [Fact]
    public async Task ListAsync_ExcludesHiddenFeatures()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            new FeatureFlagDescriptor("KillSwitch", true),
            new FeatureFlagDescriptor("Gamma", false),
        ]);
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("KillSwitch");
        var manager = CreateManager(store, options);

        IReadOnlyList<FeatureFlagDescriptor> result = await manager.ListAsync();

        Assert.DoesNotContain(result, flag => flag.Name == "KillSwitch");
        Assert.Contains(result, flag => flag.Name == "Alpha");
        Assert.Contains(result, flag => flag.Name == "Gamma");
    }

    [Fact]
    public async Task ListAsync_HiddenFilterIsCaseInsensitive()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            new FeatureFlagDescriptor("KillSwitch", true),
        ]);
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("killswitch");
        var manager = CreateManager(store, options);

        IReadOnlyList<FeatureFlagDescriptor> result = await manager.ListAsync();

        Assert.DoesNotContain(result, flag => flag.Name == "KillSwitch");
        Assert.Single(result);
        Assert.Equal("Alpha", result[0].Name);
    }

    [Fact]
    public async Task ListAsync_ReturnsSortedByName()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Zeta", true),
            new FeatureFlagDescriptor("alpha", false),
            new FeatureFlagDescriptor("Mid", true),
        ]);
        var manager = CreateManager(store, new FeatureManagementUiOptions());

        IReadOnlyList<FeatureFlagDescriptor> result = await manager.ListAsync();

        Assert.Equal(["alpha", "Mid", "Zeta"], result.Select(flag => flag.Name));
    }

    [Fact]
    public async Task ListAsync_EmptyStore_ReturnsEmptyList()
    {
        var manager = CreateManager(new InMemoryFeatureFlagStore(), new FeatureManagementUiOptions());

        IReadOnlyList<FeatureFlagDescriptor> result = await manager.ListAsync();

        Assert.Empty(result);
    }

    private static FeatureFlagManager CreateManager(IFeatureFlagStore store, FeatureManagementUiOptions options) =>
        new(store, new InProcessFeatureFlagChangeNotifier(), options);
}
