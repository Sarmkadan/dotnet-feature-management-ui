namespace FeatureManagement.Ui;

/// <summary>
/// Thrown when a request to change a feature flag is rejected by the rules in <see cref="FeatureManagementUiOptions"/>.
/// </summary>
public sealed class FeatureToggleNotAllowedException : InvalidOperationException
{
    /// <summary>
    /// Creates a new <see cref="FeatureToggleNotAllowedException"/> for the given feature name and denial reason.
    /// </summary>
    /// <param name="featureName">The name of the feature flag whose change was rejected.</param>
    /// <param name="reason">The rule that caused the change to be rejected.</param>
    /// <exception cref="ArgumentNullException"><paramref name="featureName"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="reason"/> is not a defined <see cref="FeatureToggleDenialReason"/> value.</exception>
    public FeatureToggleNotAllowedException(string featureName, FeatureToggleDenialReason reason)
        : base(CreateMessage(featureName, reason))
    {
        FeatureName = featureName;
        Reason = reason;
    }

    /// <summary>
    /// Gets the name of the feature flag whose change was rejected.
    /// </summary>
    public string FeatureName { get; }

    /// <summary>
    /// Gets the rule that caused the change to be rejected.
    /// </summary>
    public FeatureToggleDenialReason Reason { get; }

    private static string CreateMessage(string featureName, FeatureToggleDenialReason reason)
    {
        ArgumentNullException.ThrowIfNull(featureName);

        return reason switch
        {
            FeatureToggleDenialReason.ReadOnly => "Toggling feature flags is disabled (FeatureManagementUiOptions.AllowToggle is false).",
            FeatureToggleDenialReason.Hidden => $"Feature flag '{featureName}' is hidden and cannot be changed through the UI.",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown feature toggle denial reason."),
        };
    }
}

/// <summary>
/// Identifies which <see cref="FeatureManagementUiOptions"/> rule rejected a feature flag change.
/// </summary>
public enum FeatureToggleDenialReason
{
    /// <summary>
    /// Toggling is disabled because <see cref="FeatureManagementUiOptions.AllowToggle"/> is <c>false</c>.
    /// </summary>
    ReadOnly,

    /// <summary>
    /// The feature is listed in <see cref="FeatureManagementUiOptions.HiddenFeatures"/>.
    /// </summary>
    Hidden,
}
