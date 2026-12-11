using System.Runtime.CompilerServices;

namespace FeatureManagement.Ui;

/// <summary>
/// Validates feature flag names against the rules used by Microsoft.FeatureManagement.
/// A valid name is non-blank, at most <see cref="MaxLength"/> characters long, contains no whitespace,
/// and consists only of letters, digits, <c>_</c>, <c>-</c>, <c>.</c> and <c>:</c>.
/// </summary>
public static class FeatureFlagNameValidator
{
    /// <summary>
    /// The maximum allowed length of a feature flag name, in characters.
    /// </summary>
    public const int MaxLength = 128;

    /// <summary>
    /// Determines whether <paramref name="name"/> is a valid feature flag name.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <returns><c>true</c> if the name satisfies all rules; otherwise <c>false</c>.</returns>
    public static bool IsValid(string? name)
    {
        return GetViolation(name) is null;
    }

    /// <summary>
    /// Throws if <paramref name="name"/> is not a valid feature flag name.
    /// </summary>
    /// <param name="name">The candidate name.</param>
    /// <param name="paramName">The argument name reported in the exception. Inferred from the call site by default.</param>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> violates a naming rule.</exception>
    public static void EnsureValid(string? name, [CallerArgumentExpression(nameof(name))] string? paramName = null)
    {
        if (name is null)
        {
            throw new ArgumentNullException(paramName);
        }

        string? violation = GetViolation(name);
        if (violation is not null)
        {
            throw new ArgumentException(violation, paramName);
        }
    }

    /// <summary>
    /// Validates <paramref name="name"/> and returns it with leading and trailing whitespace removed.
    /// </summary>
    /// <param name="name">The name to normalize.</param>
    /// <returns>The trimmed, validated name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> violates a naming rule.</exception>
    public static string Normalize(string name)
    {
        EnsureValid(name);
        return name.Trim();
    }

    private static string? GetViolation(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Feature flag name must not be null, empty or whitespace.";
        }

        if (name.Length > MaxLength)
        {
            return $"Feature flag name must not exceed {MaxLength} characters.";
        }

        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsWhiteSpace(c))
            {
                return "Feature flag name must not contain whitespace characters.";
            }

            if (!char.IsLetterOrDigit(c) && c is not ('_' or '-' or '.' or ':'))
            {
                // Control, surrogate and format characters are shown as code points only, so that
                // raw escape sequences or lone surrogates never reach logs or JSON sinks.
                bool printable = !char.IsControl(c)
                    && !char.IsSurrogate(c)
                    && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format;
                string described = printable
                    ? $"'{c}' (U+{(int)c:X4})"
                    : $"U+{(int)c:X4}";
                return $"Feature flag name contains invalid character {described} at position {i}. Allowed characters are letters, digits, '_', '-', '.' and ':'.";
            }
        }

        return null;
    }
}
