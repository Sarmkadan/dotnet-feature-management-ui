using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class InMemoryFeatureFlagStoreEdgeTests
{
    [Fact]
    public async Task SetAsync_ParallelDifferentNames_AllPersisted()
    {
        var store = new InMemoryFeatureFlagStore();

        await Parallel.ForEachAsync(Enumerable.Range(0, 1000), async (i, ct) =>
        {
            await store.SetAsync($"flag-{i:D4}", i % 2 == 0, $"user-{i}", ct);
        });

        IReadOnlyList<FeatureFlagDescriptor> all = await store.GetAllAsync();

        Assert.Equal(1000, all.Count);
        Assert.Equal(1000, all.Select(flag => flag.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public async Task SetAsync_ParallelSameName_FinalStateIsOneOfWritten()
    {
        var store = new InMemoryFeatureFlagStore();

        await Parallel.ForEachAsync(Enumerable.Range(0, 500), async (i, ct) =>
        {
            await store.SetAsync("Shared", i % 2 == 0, $"user-{i}", ct);
        });

        FeatureFlagDescriptor? result = await store.GetAsync("Shared");

        Assert.NotNull(result);
        Assert.NotNull(result.ModifiedBy);
        Assert.StartsWith("user-", result.ModifiedBy);
        int writer = int.Parse(result.ModifiedBy["user-".Length..]);
        Assert.InRange(writer, 0, 499);
        // Enabled and ModifiedBy must come from the same write, never a mix of two.
        Assert.Equal(writer % 2 == 0, result.Enabled);
        Assert.NotNull(result.LastModifiedUtc);
    }

    [Fact]
    public async Task Seed_DuplicateNamesDifferentCase_LastWins_KeepsLastCasing()
    {
        // The dictionary keeps the first key's casing, but Add replaces the whole value,
        // so the stored Name comes from the last descriptor.
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("a", false, "first"),
            new FeatureFlagDescriptor("A", true, "last"),
        ]);

        IReadOnlyList<FeatureFlagDescriptor> all = await store.GetAllAsync();

        FeatureFlagDescriptor flag = Assert.Single(all);
        Assert.Equal("A", flag.Name);
        Assert.True(flag.Enabled);
        Assert.Equal("last", flag.Description);

        FeatureFlagDescriptor? lookup = await store.GetAsync("a");
        Assert.NotNull(lookup);
        Assert.Equal("A", lookup.Name);
    }

    [Fact]
    public async Task SetAsync_ExistingFlagDifferentCase_KeepsOriginalNameCasing()
    {
        // SetAsync updates the existing record with `with`, so the stored Name is not overwritten by the caller's casing.
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Checkout", false),
        ]);

        await store.SetAsync("checkout", true, "alice");

        IReadOnlyList<FeatureFlagDescriptor> all = await store.GetAllAsync();
        FeatureFlagDescriptor flag = Assert.Single(all);
        Assert.Equal("Checkout", flag.Name);
        Assert.True(flag.Enabled);
        Assert.Equal("alice", flag.ModifiedBy);
    }

    [Fact]
    public async Task SetAsync_UnknownFlag_HasNullDescription()
    {
        var store = new InMemoryFeatureFlagStore();

        await store.SetAsync("Fresh", true, "bob");

        FeatureFlagDescriptor? result = await store.GetAsync("Fresh");
        Assert.NotNull(result);
        Assert.Null(result.Description);
    }

    [Fact]
    public async Task GetAsync_Whitespace_ReturnsNull()
    {
        // Unlike a null name, whitespace is not rejected by the store; it simply matches no flag.
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
        ]);

        FeatureFlagDescriptor? result = await store.GetAsync("  ");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_Null_ThrowsArgumentNull()
    {
        var store = new InMemoryFeatureFlagStore();

        await Assert.ThrowsAsync<ArgumentNullException>(() => store.GetAsync(null!));
    }

    [Fact]
    public async Task SetAsync_CancelledToken_Throws_AndDoesNotWrite()
    {
        var store = new InMemoryFeatureFlagStore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => store.SetAsync("Never", true, "eve", cts.Token));

        IReadOnlyList<FeatureFlagDescriptor> all = await store.GetAllAsync();
        Assert.Empty(all);
    }

    [Fact]
    public async Task GetAllAsync_SnapshotNotAffectedByLaterWrites()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", false),
        ]);

        IReadOnlyList<FeatureFlagDescriptor> snapshot = await store.GetAllAsync();

        await store.SetAsync("Alpha", true, "carol");
        await store.SetAsync("Beta", true, "carol");

        FeatureFlagDescriptor only = Assert.Single(snapshot);
        Assert.Equal("Alpha", only.Name);
        Assert.False(only.Enabled);
        Assert.Null(only.ModifiedBy);
    }

    [Fact]
    public void Seed_ContainsNull_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("Alpha", true),
            null!,
        ]));
    }
}
