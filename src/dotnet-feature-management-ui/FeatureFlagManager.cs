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
    public Task<FeatureFlagDescriptor> SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public Task<FeatureFlagDescriptor> ToggleAsync(string name, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
