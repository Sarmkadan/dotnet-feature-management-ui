namespace FeatureManagement.Ui;

/// <summary>
/// Abstraction over the persistence layer that holds feature flag state.
/// Implementations may target appsettings.json, a database, Azure App Configuration, etc.
/// </summary>
public interface IFeatureFlagStore
{
    /// <summary>
    /// Returns all known feature flags with their current state.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a single feature flag by name, or <c>null</c> if it does not exist.
    /// </summary>
    /// <param name="name">The feature name.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a new enabled/disabled state for the given feature flag.
    /// </summary>
    /// <param name="name">The feature name.</param>
    /// <param name="enabled">The new state.</param>
    /// <param name="modifiedBy">The identity performing the change, used for auditing.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default);
}
