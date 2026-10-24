namespace FeatureManagement.Ui;

/// <summary>
/// Summary counts over a set of feature flags, used by the management UI header.
/// </summary>
/// <param name="Total">The number of flags considered.</param>
/// <param name="Enabled">The number of flags that are enabled.</param>
/// <param name="Disabled">The number of flags that are disabled.</param>
/// <param name="LastModifiedUtc">The most recent <see cref="FeatureFlagDescriptor.LastModifiedUtc"/> value, or <c>null</c> if no flag has a timestamp.</param>
/// <param name="LastModifiedBy">The <see cref="FeatureFlagDescriptor.ModifiedBy"/> of the flag that was modified most recently, or <c>null</c> if unknown.</param>
public sealed record FeatureFlagStatistics(
    int Total,
    int Enabled,
    int Disabled,
    DateTimeOffset? LastModifiedUtc,
    string? LastModifiedBy)
{
    /// <summary>
    /// Gets the fraction of flags that are enabled, between 0 and 1. Returns 0 when there are no flags.
    /// </summary>
    public double EnabledRatio => Total == 0 ? 0 : (double)Enabled / Total;

    /// <summary>
    /// Computes statistics for the given flags in a single pass.
    /// </summary>
    /// <param name="flags">The flags to summarize.</param>
    /// <returns>The computed statistics. When several flags share the greatest timestamp, the first one wins.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="flags"/> is null.</exception>
    public static FeatureFlagStatistics Compute(IEnumerable<FeatureFlagDescriptor> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);

        int total = 0;
        int enabled = 0;
        int disabled = 0;
        DateTimeOffset? lastModifiedUtc = null;
        string? lastModifiedBy = null;

        foreach (FeatureFlagDescriptor flag in flags)
        {
            total++;

            if (flag.Enabled)
            {
                enabled++;
            }
            else
            {
                disabled++;
            }

            if (flag.LastModifiedUtc is { } modified && (lastModifiedUtc is null || modified > lastModifiedUtc.Value))
            {
                lastModifiedUtc = modified;
                lastModifiedBy = flag.ModifiedBy;
            }
        }

        return new FeatureFlagStatistics(total, enabled, disabled, lastModifiedUtc, lastModifiedBy);
    }
}
