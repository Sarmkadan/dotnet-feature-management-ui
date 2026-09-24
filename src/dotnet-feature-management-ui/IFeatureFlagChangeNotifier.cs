namespace FeatureManagement.Ui;

/// <summary>
/// Describes a change to a feature flag that has been applied to the store.
/// </summary>
/// <param name="Name">The feature name.</param>
/// <param name="Enabled">The new state after the change.</param>
/// <param name="ModifiedBy">The identity that performed the change, if known.</param>
/// <param name="TimestampUtc">When the change was applied.</param>
public sealed record FeatureFlagChanged(string Name, bool Enabled, string? ModifiedBy, DateTimeOffset TimestampUtc);

/// <summary>
/// Publishes and subscribes to feature flag changes so connected UI clients
/// and in-process consumers can react in real time.
/// </summary>
public interface IFeatureFlagChangeNotifier
{
    /// <summary>
    /// Raised after a flag state change has been committed to the store.
    /// </summary>
    event Func<FeatureFlagChanged, Task>? Changed;

    /// <summary>
    /// Publishes a change to all subscribers (in-process and, where configured, over SignalR).
    /// </summary>
    /// <param name="change">The change to broadcast.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default);
}
