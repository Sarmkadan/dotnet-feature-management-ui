namespace FeatureManagement.Ui;

/// <summary>
/// The application-facing service used by the management UI to list and toggle flags.
/// Coordinates <see cref="IFeatureFlagStore"/> and <see cref="IFeatureFlagChangeNotifier"/>.
/// </summary>
public interface IFeatureFlagManager
{
    /// <summary>
    /// Lists all feature flags visible in the UI, applying any filters from <see cref="FeatureManagementUiOptions"/>.
    /// </summary>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    Task<IReadOnlyList<FeatureFlagDescriptor>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables or disables a flag, persists the change and notifies subscribers.
    /// </summary>
    /// <param name="name">The feature name.</param>
    /// <param name="enabled">The requested state.</param>
    /// <param name="modifiedBy">The identity performing the change.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The updated descriptor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace, or violates the feature name rules.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiedBy"/> is longer than 256 characters.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    /// <exception cref="FeatureToggleNotAllowedException">Toggling is disabled (read-only UI) or the flag is hidden.</exception>
    /// <exception cref="FeatureFlagNotFoundException">No flag with the given name exists in the store.</exception>
    Task<FeatureFlagDescriptor> SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Flips the current state of a flag.
    /// </summary>
    /// <param name="name">The feature name.</param>
    /// <param name="modifiedBy">The identity performing the change.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The updated descriptor.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace, or violates the feature name rules.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiedBy"/> is longer than 256 characters.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    /// <exception cref="FeatureFlagNotFoundException">No flag with the given name exists in the store.</exception>
    Task<FeatureFlagDescriptor> ToggleAsync(string name, string? modifiedBy = null, CancellationToken cancellationToken = default);
}
