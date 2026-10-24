using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class InMemoryFeatureFlagAuditLogGuardTests
{
    private static FeatureFlagChanged CreateChange(string name = "Alpha") =>
        new(name, true, "tester", DateTimeOffset.UtcNow);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_CapacityBelowOne_ThrowsArgumentOutOfRange(int capacity)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new InMemoryFeatureFlagAuditLog(capacity));

        Assert.Equal("capacity", exception.ParamName);
    }

    [Fact]
    public async Task RecordAsync_NullChange_ThrowsArgumentNull()
    {
        var log = new InMemoryFeatureFlagAuditLog();

        var exception = await Assert.ThrowsAsync<ArgumentNullException>(() => log.RecordAsync(null!));

        Assert.Equal("change", exception.ParamName);
    }

    [Fact]
    public async Task RecordAsync_DefaultTimestamp_ThrowsArgumentException()
    {
        var log = new InMemoryFeatureFlagAuditLog();
        var change = new FeatureFlagChanged("Alpha", true, "tester", default);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => log.RecordAsync(change));

        Assert.Equal("change", exception.ParamName);
        Assert.Contains("TimestampUtc must be set", exception.Message);
        Assert.Empty(await log.GetRecentAsync(10));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GetHistoryAsync_NullOrWhitespaceName_ThrowsArgumentException(string? name)
    {
        var log = new InMemoryFeatureFlagAuditLog();

        await Assert.ThrowsAnyAsync<ArgumentException>(() => log.GetHistoryAsync(name!));
    }

    [Fact]
    public async Task GetRecentAsync_NegativeCount_ThrowsArgumentOutOfRange()
    {
        var log = new InMemoryFeatureFlagAuditLog();

        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => log.GetRecentAsync(-1));

        Assert.Equal("count", exception.ParamName);
    }

    [Fact]
    public void Attach_NullNotifier_ThrowsArgumentNull()
    {
        var log = new InMemoryFeatureFlagAuditLog();

        var exception = Assert.Throws<ArgumentNullException>(() => log.Attach(null!));

        Assert.Equal("notifier", exception.ParamName);
    }

    [Fact]
    public void Attach_SameNotifierTwice_ThrowsInvalidOperation()
    {
        var log = new InMemoryFeatureFlagAuditLog();
        var notifier = new InProcessFeatureFlagChangeNotifier();

        using IDisposable first = log.Attach(notifier);

        Assert.Throws<InvalidOperationException>(() => log.Attach(notifier));
    }

    [Fact]
    public async Task Attach_AfterDispose_AllowsReattachmentAndStopsRecordingWhileDetached()
    {
        var log = new InMemoryFeatureFlagAuditLog();
        var notifier = new InProcessFeatureFlagChangeNotifier();

        IDisposable subscription = log.Attach(notifier);
        subscription.Dispose();
        subscription.Dispose();

        await notifier.PublishAsync(CreateChange("Detached"));
        Assert.Empty(await log.GetRecentAsync(10));

        using IDisposable reattached = log.Attach(notifier);
        await notifier.PublishAsync(CreateChange("Attached"));

        IReadOnlyList<FeatureFlagChanged> recent = await log.GetRecentAsync(10);
        FeatureFlagChanged only = Assert.Single(recent);
        Assert.Equal("Attached", only.Name);
    }

    [Fact]
    public async Task Attach_RecordsPublishedChanges()
    {
        var log = new InMemoryFeatureFlagAuditLog();
        var notifier = new InProcessFeatureFlagChangeNotifier();
        var older = new FeatureFlagChanged("Alpha", true, "alice", DateTimeOffset.UtcNow.AddMinutes(-1));
        var newer = new FeatureFlagChanged("Beta", false, "bob", DateTimeOffset.UtcNow);

        using IDisposable subscription = log.Attach(notifier);
        await notifier.PublishAsync(older);
        await notifier.PublishAsync(newer);

        IReadOnlyList<FeatureFlagChanged> recent = await log.GetRecentAsync(10);
        Assert.Equal([newer, older], recent);

        IReadOnlyList<FeatureFlagChanged> alphaHistory = await log.GetHistoryAsync("alpha");
        Assert.Equal([older], alphaHistory);
    }

    [Fact]
    public async Task AsyncMethods_CancelledToken_ThrowOperationCanceled()
    {
        var log = new InMemoryFeatureFlagAuditLog();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => log.RecordAsync(CreateChange(), cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => log.GetHistoryAsync("Alpha", cts.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => log.GetRecentAsync(10, cts.Token));
    }
}
