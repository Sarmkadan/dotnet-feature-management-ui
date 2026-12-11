using System.Collections;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagStatisticsTests
{
    [Fact]
    public void Compute_Empty_AllZeroAndRatioZero()
    {
        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(Array.Empty<FeatureFlagDescriptor>());

        Assert.Equal(0, result.Total);
        Assert.Equal(0, result.Enabled);
        Assert.Equal(0, result.Disabled);
        Assert.Null(result.LastModifiedUtc);
        Assert.Null(result.LastModifiedBy);
        Assert.Equal(0d, result.EnabledRatio);
    }

    [Fact]
    public void Compute_Null_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => FeatureFlagStatistics.Compute(null!));
    }

    [Fact]
    public void Compute_Mixed_CountsEnabledAndDisabled()
    {
        FeatureFlagDescriptor[] flags =
        [
            new FeatureFlagDescriptor("A", true),
            new FeatureFlagDescriptor("B", true),
            new FeatureFlagDescriptor("C", false),
            new FeatureFlagDescriptor("D", true),
        ];

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(flags);

        Assert.Equal(4, result.Total);
        Assert.Equal(3, result.Enabled);
        Assert.Equal(1, result.Disabled);
        Assert.Equal(0.75d, result.EnabledRatio);
    }

    [Fact]
    public void Compute_PicksNewestModification()
    {
        FeatureFlagDescriptor[] flags =
        [
            new FeatureFlagDescriptor("A", true, LastModifiedUtc: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), ModifiedBy: "a"),
            new FeatureFlagDescriptor("B", false, LastModifiedUtc: new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), ModifiedBy: "b"),
            new FeatureFlagDescriptor("C", true, LastModifiedUtc: new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), ModifiedBy: "c"),
        ];

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(flags);

        Assert.Equal(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), result.LastModifiedUtc);
        Assert.Equal("b", result.LastModifiedBy);
    }

    [Fact]
    public void Compute_EqualTimestamps_KeepsFirstEncountered()
    {
        var timestamp = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        FeatureFlagDescriptor[] flags =
        [
            new FeatureFlagDescriptor("A", true, LastModifiedUtc: timestamp, ModifiedBy: "first"),
            new FeatureFlagDescriptor("B", false, LastModifiedUtc: timestamp, ModifiedBy: "second"),
        ];

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(flags);

        Assert.Equal(timestamp, result.LastModifiedUtc);
        Assert.Equal("first", result.LastModifiedBy);
    }

    [Fact]
    public void Compute_NoTimestamps_LastModifiedNull()
    {
        FeatureFlagDescriptor[] flags =
        [
            new FeatureFlagDescriptor("A", true, ModifiedBy: "someone"),
            new FeatureFlagDescriptor("B", false),
        ];

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(flags);

        Assert.Null(result.LastModifiedUtc);
        Assert.Null(result.LastModifiedBy);
    }

    [Fact]
    public void Compute_DifferentOffsets_ComparesInstants()
    {
        // 10:00+02:00 is 08:00Z, which is earlier than 09:00Z even though its wall-clock hour is larger.
        FeatureFlagDescriptor[] flags =
        [
            new FeatureFlagDescriptor("A", true, LastModifiedUtc: new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.FromHours(2)), ModifiedBy: "offset"),
            new FeatureFlagDescriptor("B", true, LastModifiedUtc: new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero), ModifiedBy: "utc"),
        ];

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(flags);

        Assert.Equal("utc", result.LastModifiedBy);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero), result.LastModifiedUtc);
    }

    [Fact]
    public void Compute_EnumeratesSourceOnce()
    {
        var source = new CountingEnumerable(
        [
            new FeatureFlagDescriptor("A", true),
            new FeatureFlagDescriptor("B", false),
        ]);

        FeatureFlagStatistics result = FeatureFlagStatistics.Compute(source);

        Assert.Equal(2, result.Total);
        Assert.Equal(1, source.EnumerationCount);
    }

    [Fact]
    public async Task GetStatisticsAsync_ExcludesHiddenFeatures()
    {
        var store = new InMemoryFeatureFlagStore(
        [
            new FeatureFlagDescriptor("A", true),
            new FeatureFlagDescriptor("B", true),
        ]);
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("B");
        var manager = new FeatureFlagManager(store, new InProcessFeatureFlagChangeNotifier(), options);

        FeatureFlagStatistics result = await manager.GetStatisticsAsync();

        Assert.Equal(1, result.Total);
        Assert.Equal(1, result.Enabled);
        Assert.Equal(0, result.Disabled);
    }

    [Fact]
    public async Task GetStatisticsAsync_NullManager_Throws()
    {
        IFeatureFlagManager? manager = null;

        await Assert.ThrowsAsync<ArgumentNullException>(() => manager!.GetStatisticsAsync());
    }

    private sealed class CountingEnumerable(IReadOnlyList<FeatureFlagDescriptor> items) : IEnumerable<FeatureFlagDescriptor>
    {
        public int EnumerationCount { get; private set; }

        public IEnumerator<FeatureFlagDescriptor> GetEnumerator()
        {
            EnumerationCount++;
            return items.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
