using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class InMemoryFeatureFlagStoreTests
{
    [Fact]
    public async Task GetAllAsync_EmptyStore_ReturnsEmpty()
    {
        var store = new InMemoryFeatureFlagStore();

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task Seed_IsReturnedByGetAll()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            new FeatureFlagDescriptor("Beta", false),
        ]);

        IReadOnlyList<FeatureFlagDescriptor> result = await store.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, flag => flag.Name == "Alpha" && flag.Enabled);
        Assert.Contains(result, flag => flag.Name == "Beta" && !flag.Enabled);
    }

    [Fact]
    public async Task GetAsync_IsCaseInsensitive()
    {
        var store = new InMemoryFeatureFlagStore();
        store.Add(new FeatureFlagDescriptor("Beta", true));

        FeatureFlagDescriptor? result = await store.GetAsync("beta");

        Assert.NotNull(result);
        Assert.Equal("Beta", result.Name);
        Assert.True(result.Enabled);
    }

    [Fact]
    public async Task GetAsync_Unknown_ReturnsNull()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
        ]);

        FeatureFlagDescriptor? result = await store.GetAsync("Missing");

        Assert.Null(result);
    }

    [Fact]
    public async Task SetAsync_ExistingFlag_UpdatesEnabledAndAudit()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Beta", false, "Beta checkout flow"),
        ]);

        await store.SetAsync("Beta", true, "alice");

        FeatureFlagDescriptor? result = await store.GetAsync("Beta");
        Assert.NotNull(result);
        Assert.Equal("Beta checkout flow", result.Description);
        Assert.True(result.Enabled);
        Assert.Equal("alice", result.ModifiedBy);
        Assert.NotNull(result.LastModifiedUtc);
    }

    [Fact]
    public async Task SetAsync_UnknownFlag_CreatesIt()
    {
        var store = new InMemoryFeatureFlagStore();

        await store.SetAsync("Gamma", true, "bob");

        FeatureFlagDescriptor? result = await store.GetAsync("Gamma");
        Assert.NotNull(result);
        Assert.True(result.Enabled);
        Assert.Equal("bob", result.ModifiedBy);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsSnapshot()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", false),
        ]);

        IReadOnlyList<FeatureFlagDescriptor> snapshot = await store.GetAllAsync();
        await store.SetAsync("Alpha", true, "carol");

        Assert.Single(snapshot);
        Assert.False(snapshot[0].Enabled);
        Assert.Null(snapshot[0].ModifiedBy);
    }

    [Fact]
    public void Constructor_NullSeed_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryFeatureFlagStore((IEnumerable<FeatureFlagDescriptor>)null!));
    }
}
