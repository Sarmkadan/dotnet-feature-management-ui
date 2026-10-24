namespace FeatureManagement.Ui;

/// <summary>
/// Thrown when a feature flag required by a <see cref="IFeatureFlagManager"/> operation does not exist in the store.
/// </summary>
public sealed class FeatureFlagNotFoundException : KeyNotFoundException
{
    /// <summary>
    /// Creates a new <see cref="FeatureFlagNotFoundException"/> for the given feature name.
    /// </summary>
    /// <param name="featureName">The name of the feature flag that was not found.</param>
    /// <exception cref="ArgumentNullException"><paramref name="featureName"/> is null.</exception>
    public FeatureFlagNotFoundException(string featureName)
        : base(CreateMessage(featureName))
    {
        FeatureName = featureName;
    }

    /// <summary>
    /// Creates a new <see cref="FeatureFlagNotFoundException"/> for the given feature name, wrapping an underlying error.
    /// </summary>
    /// <param name="featureName">The name of the feature flag that was not found.</param>
    /// <param name="innerException">The exception that caused the lookup to fail.</param>
    /// <exception cref="ArgumentNullException"><paramref name="featureName"/> is null.</exception>
    public FeatureFlagNotFoundException(string featureName, Exception innerException)
        : base(CreateMessage(featureName), innerException)
    {
        FeatureName = featureName;
    }

    /// <summary>
    /// Gets the name of the feature flag that was not found.
    /// </summary>
    public string FeatureName { get; }

    private static string CreateMessage(string featureName)
    {
        ArgumentNullException.ThrowIfNull(featureName);

        return $"Feature flag '{featureName}' was not found in the store.";
    }
}
