using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;

namespace FeatureManagement.Ui;

/// <summary>
/// Validates <see cref="FeatureManagementUiOptions"/> and reports every problem found rather than stopping at the first.
/// </summary>
public sealed class FeatureManagementUiOptionsValidator : IValidateOptions<FeatureManagementUiOptions>
{
    /// <summary>
    /// The maximum allowed length of <see cref="FeatureManagementUiOptions.Title"/>, in characters.
    /// </summary>
    public const int MaxTitleLength = 100;

    /// <summary>
    /// A shared validator instance for callers that do not resolve one from a service provider.
    /// </summary>
    public static FeatureManagementUiOptionsValidator Instance { get; } = new();

    /// <summary>
    /// Validates the specified options.
    /// </summary>
    /// <param name="name">The name of the options instance being validated. Not used by this validator.</param>
    /// <param name="options">The options to validate.</param>
    /// <returns><see cref="ValidateOptionsResult.Success"/> when the options are valid; otherwise a failed result listing every problem.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    public ValidateOptionsResult Validate(string? name, FeatureManagementUiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();

        ValidateRoutePrefix(options.RoutePrefix, failures);

        if (string.IsNullOrWhiteSpace(options.Title))
        {
            failures.Add("FeatureManagementUiOptions.Title must not be empty.");
        }
        else if (options.Title.Length > MaxTitleLength)
        {
            failures.Add($"FeatureManagementUiOptions.Title must not exceed {MaxTitleLength} characters.");
        }
        else if (options.Title.Any(char.IsControl))
        {
            failures.Add("FeatureManagementUiOptions.Title must not contain control characters.");
        }

        if (options.AuthorizationPolicy is not null && string.IsNullOrWhiteSpace(options.AuthorizationPolicy))
        {
            failures.Add("FeatureManagementUiOptions.AuthorizationPolicy must not be empty or whitespace when set.");
        }

        foreach (string? feature in options.HiddenFeatures)
        {
            if (feature is null)
            {
                failures.Add("FeatureManagementUiOptions.HiddenFeatures contains a null entry.");
            }
            else if (!FeatureFlagNameValidator.IsValid(feature))
            {
                failures.Add($"FeatureManagementUiOptions.HiddenFeatures contains an invalid feature name '{FormatForMessage(feature)}'.");
            }
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }

    /// <summary>
    /// Throws if <paramref name="options"/> is invalid.
    /// </summary>
    /// <param name="options">The options to check.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="OptionsValidationException">One or more option values are invalid. Each failure is listed in <see cref="OptionsValidationException.Failures"/>.</exception>
    public static void EnsureValid(FeatureManagementUiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        ValidateOptionsResult result = Instance.Validate(FeatureManagementUiOptions.SectionName, options);
        if (result.Failed)
        {
            throw new OptionsValidationException(FeatureManagementUiOptions.SectionName, typeof(FeatureManagementUiOptions), result.Failures);
        }
    }

    private static string FormatForMessage(string value)
    {
        const int maxChars = 64;

        var builder = new StringBuilder();
        int count = Math.Min(value.Length, maxChars);

        for (int i = 0; i < count; i++)
        {
            char c = value[i];
            if (char.IsControl(c))
            {
                builder.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(c);
            }
        }

        if (value.Length > maxChars)
        {
            builder.Append("...");
        }

        return builder.ToString();
    }

    private static void ValidateRoutePrefix(string? routePrefix, List<string> failures)
    {
        if (string.IsNullOrEmpty(routePrefix))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not be empty.");
            return;
        }

        if (!routePrefix.StartsWith('/'))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must start with '/'.");
        }

        if (routePrefix == "/")
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must contain at least one path segment.");
        }
        else if (routePrefix.EndsWith('/'))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not end with '/'.");
        }

        if (routePrefix.Any(char.IsWhiteSpace))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain whitespace.");
        }

        if (routePrefix.IndexOfAny(['?', '#']) >= 0)
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain '?' or '#'.");
        }

        if (routePrefix.Split('/').Skip(1).Any(segment => segment is "" or "." or ".."))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain empty, '.' or '..' segments.");
        }

        if (routePrefix.Contains('\\'))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain '\\'.");
        }

        if (routePrefix.Contains('%'))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain '%'.");
        }

        if (routePrefix.Any(char.IsControl))
        {
            failures.Add("FeatureManagementUiOptions.RoutePrefix must not contain control characters.");
        }
    }
}
