namespace FeatureManagement.Ui;

/// <summary>
/// A read model describing a single feature flag as shown in the management UI.
/// </summary>
/// <param name="Name">The feature name as registered with Microsoft.FeatureManagement.</param>
/// <param name="Enabled">Whether the flag is currently enabled in the backing store.</param>
/// <param name="Description">An optional human-readable description of the flag.</param>
/// <param name="LastModifiedUtc">The UTC timestamp of the last change, or <c>null</c> if unknown.</param>
/// <param name="ModifiedBy">The identity that performed the last change, or <c>null</c> if unknown.</param>
public sealed record FeatureFlagDescriptor(
    string Name,
    bool Enabled,
    string? Description = null,
    DateTimeOffset? LastModifiedUtc = null,
    string? ModifiedBy = null);
