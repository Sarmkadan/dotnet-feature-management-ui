namespace FeatureManagement.Ui;

/// <summary>
/// Thrown when the contents of a feature flag store file cannot be interpreted, for example because the JSON is malformed,
/// an entry is <c>null</c>, an entry fails validation, or two entries share a name ignoring case.
/// </summary>
public sealed class FeatureFlagStoreException : InvalidOperationException
{
    /// <summary>
    /// Creates a new <see cref="FeatureFlagStoreException"/> for the store file at <paramref name="filePath"/>.
    /// </summary>
    /// <param name="filePath">The full path of the store file that could not be read.</param>
    /// <param name="message">A message describing the problem, including the file path.</param>
    /// <param name="innerException">The underlying parsing or validation error, or <c>null</c> if there is none.</param>
    /// <exception cref="ArgumentNullException"><paramref name="filePath"/> or <paramref name="message"/> is null.</exception>
    public FeatureFlagStoreException(string filePath, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        ArgumentNullException.ThrowIfNull(message);

        FilePath = filePath;
    }

    /// <summary>
    /// Gets the full path of the store file whose contents were rejected.
    /// </summary>
    public string FilePath { get; }
}
