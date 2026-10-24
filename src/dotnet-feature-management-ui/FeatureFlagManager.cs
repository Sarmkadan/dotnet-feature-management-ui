namespace FeatureManagement.Ui;

/// <summary>
/// Default <see cref="IFeatureFlagManager"/> implementation that reads and writes flags through an
/// <see cref="IFeatureFlagStore"/> and broadcasts changes via <see cref="IFeatureFlagChangeNotifier"/>.
/// </summary>
public sealed class FeatureFlagManager : IFeatureFlagManager
{
    private readonly IFeatureFlagStore _store;
    private readonly IFeatureFlagChangeNotifier _notifier;
    private readonly FeatureManagementUiOptions _options;

    /// <summary>
    /// Creates a new <see cref="FeatureFlagManager"/>.
    /// </summary>
    /// <param name="store">The backing flag store.</param>
    /// <param name="notifier">The change notifier used to broadcast updates.</param>
    /// <param name="options">UI behaviour options.</param>
    public FeatureFlagManager(IFeatureFlagStore store, IFeatureFlagChangeNotifier notifier, FeatureManagementUiOptions options)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FeatureFlagDescriptor>> ListAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FeatureFlagDescriptor> all = await _store.GetAllAsync(cancellationToken);

        return all
            .Where(descriptor => !_options.HiddenFeatures.Contains(descriptor.Name))
            .OrderBy(descriptor => descriptor.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="InvalidOperationException">Toggling is disabled (read-only UI) or the flag is hidden.</exception>
    /// <exception cref="KeyNotFoundException">No flag with the given name exists in the store.</exception>
    public async Task<FeatureFlagDescriptor> SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Feature name must not be null or whitespace.", nameof(name));
        }

        if (!_options.AllowToggle)
        {
            throw new InvalidOperationException("Feature flags cannot be changed: the UI is read-only (AllowToggle is false).");
        }

        if (_options.HiddenFeatures.Contains(name))
        {
            throw new InvalidOperationException($"Feature '{name}' is hidden and cannot be toggled through the UI.");
        }

        FeatureFlagDescriptor? existing = await _store.GetAsync(name, cancellationToken);
        if (existing is null)
        {
            throw new KeyNotFoundException($"Feature flag '{name}' was not found.");
        }

        await _store.SetAsync(name, enabled, modifiedBy, cancellationToken);

        DateTimeOffset timestamp = DateTimeOffset.UtcNow;
        var change = new FeatureFlagChanged(name, enabled, modifiedBy, timestamp);
        await _notifier.PublishAsync(change, cancellationToken);

        return existing with { Enabled = enabled, LastModifiedUtc = timestamp, ModifiedBy = modifiedBy };
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace.</exception>
    /// <exception cref="KeyNotFoundException">No flag with the given name exists in the store.</exception>
    public async Task<FeatureFlagDescriptor> ToggleAsync(string name, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Feature name must not be null or whitespace.", nameof(name));
        }

        FeatureFlagDescriptor? current = await _store.GetAsync(name, cancellationToken);
        if (current is null)
        {
            throw new KeyNotFoundException($"Feature flag '{name}' was not found.");
        }

        return await SetAsync(name, !current.Enabled, modifiedBy, cancellationToken);
    }
}
