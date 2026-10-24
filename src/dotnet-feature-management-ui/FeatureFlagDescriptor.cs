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
    string? ModifiedBy = null)
{
    private const int MaxDescriptionLength = 1024;

    private string _name = ValidateName(Name);

    private string? _description = ValidateDescription(Description);

    /// <summary>
    /// Gets the feature name. Validated on construction and on every <c>with</c> expression.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The value is empty or consists only of white-space.</exception>
    public string Name
    {
        get => _name;
        init => _name = ValidateName(value);
    }

    /// <summary>
    /// Gets the optional description. When non-null, it must be at most 1024 characters long.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is longer than 1024 characters.</exception>
    public string? Description
    {
        get => _description;
        init => _description = ValidateDescription(value);
    }

    private static string ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name;
    }

    private static string? ValidateDescription(string? description)
    {
        if (description is not null && description.Length > MaxDescriptionLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(description),
                description.Length,
                $"Description must be at most {MaxDescriptionLength} characters.");
        }

        return description;
    }
}
