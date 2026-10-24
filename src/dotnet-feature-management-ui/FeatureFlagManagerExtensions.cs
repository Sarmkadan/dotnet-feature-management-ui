namespace FeatureManagement.Ui;

/// <summary>
/// Convenience extensions for <see cref="IFeatureFlagManager"/>.
/// </summary>
public static class FeatureFlagManagerExtensions
{
    /// <summary>
    /// Lists the visible flags and computes summary statistics over them.
    /// </summary>
    /// <param name="manager">The manager to query.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>Summary counts for the flags returned by <see cref="IFeatureFlagManager.ListAsync"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="manager"/> is null.</exception>
    public static async Task<FeatureFlagStatistics> GetStatisticsAsync(this IFeatureFlagManager manager, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manager);

        IReadOnlyList<FeatureFlagDescriptor> flags = await manager.ListAsync(cancellationToken);

        return FeatureFlagStatistics.Compute(flags);
    }
}
