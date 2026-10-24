namespace FeatureManagement.Ui;

/// <summary>
/// Append-only record of feature flag changes, used to answer "who changed what, and when".
/// </summary>
public interface IFeatureFlagAuditLog
{
    /// <summary>
    /// Appends a change to the audit log.
    /// </summary>
    /// <param name="change">The change to record.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task RecordAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the recorded changes for a single flag, newest first.
    /// </summary>
    /// <param name="name">The feature name. Matched case-insensitively.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task<IReadOnlyList<FeatureFlagChanged>> GetHistoryAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the most recent changes across all flags, newest first.
    /// </summary>
    /// <param name="count">The maximum number of entries to return. Must be zero or greater.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task<IReadOnlyList<FeatureFlagChanged>> GetRecentAsync(int count, CancellationToken cancellationToken = default);
}
