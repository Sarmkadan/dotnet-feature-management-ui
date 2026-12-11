namespace FeatureManagement.Ui;

/// <summary>
/// Default <see cref="IFeatureFlagManager"/> implementation that reads and writes flags through an
/// <see cref="IFeatureFlagStore"/> and broadcasts changes via <see cref="IFeatureFlagChangeNotifier"/>.
/// </summary>
public sealed class FeatureFlagManager : IFeatureFlagManager
{
    private const int MaxModifiedByLength = 256;

    // Process-local striped gates. ToggleAsync reads the current state and then writes its inverse; holding
    // the flag's stripe across both steps stops concurrent toggles of the same flag from reading the same
    // state. Flags that hash to the same stripe wait on each other, but no call holds more than one stripe,
    // so this cannot deadlock. The guarantee does NOT extend across processes: multi-instance hosts need a
    // store whose write is atomic (e.g. a conditional update), not this lock.
    private static readonly SemaphoreSlim[] ToggleGates = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    private readonly IFeatureFlagStore _store;
    private readonly IFeatureFlagChangeNotifier _notifier;
    private readonly FeatureManagementUiOptions _options;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Creates a new <see cref="FeatureFlagManager"/>.
    /// </summary>
    /// <param name="store">The backing flag store.</param>
    /// <param name="notifier">The change notifier used to broadcast updates.</param>
    /// <param name="options">UI behaviour options.</param>
    /// <param name="timeProvider">The clock used to timestamp changes when the store does not report <see cref="FeatureFlagDescriptor.LastModifiedUtc"/>. Defaults to <see cref="TimeProvider.System"/>.</param>
    public FeatureFlagManager(IFeatureFlagStore store, IFeatureFlagChangeNotifier notifier, FeatureManagementUiOptions options, TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? TimeProvider.System;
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
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace, or violates <see cref="FeatureFlagNameValidator"/> rules.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiedBy"/> is longer than 256 characters.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    /// <exception cref="FeatureToggleNotAllowedException">Toggling is disabled (read-only UI) or the flag is hidden.</exception>
    /// <exception cref="FeatureFlagNotFoundException">No flag with the given name exists in the store.</exception>
    public Task<FeatureFlagDescriptor> SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        ValidateArguments(name, modifiedBy);
        cancellationToken.ThrowIfCancellationRequested();

        return SetCoreAsync(name, enabled, modifiedBy, cancellationToken);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is empty or whitespace, or violates <see cref="FeatureFlagNameValidator"/> rules.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="modifiedBy"/> is longer than 256 characters.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    /// <exception cref="FeatureFlagNotFoundException">No flag with the given name exists in the store.</exception>
    public Task<FeatureFlagDescriptor> ToggleAsync(string name, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        ValidateArguments(name, modifiedBy);
        cancellationToken.ThrowIfCancellationRequested();

        return ToggleCoreAsync(name, modifiedBy, cancellationToken);
    }

    private static void ValidateArguments(string name, string? modifiedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (modifiedBy is { Length: > MaxModifiedByLength })
        {
            throw new ArgumentOutOfRangeException(nameof(modifiedBy), modifiedBy.Length, $"Must not exceed {MaxModifiedByLength} characters.");
        }
    }

    private async Task<FeatureFlagDescriptor> SetCoreAsync(string name, bool enabled, string? modifiedBy, CancellationToken cancellationToken)
    {
        FeatureFlagNameValidator.EnsureValid(name);

        if (!_options.AllowToggle)
        {
            throw new FeatureToggleNotAllowedException(name, FeatureToggleDenialReason.ReadOnly);
        }

        if (_options.HiddenFeatures.Contains(name))
        {
            throw new FeatureToggleNotAllowedException(name, FeatureToggleDenialReason.Hidden);
        }

        FeatureFlagDescriptor? existing = await _store.GetAsync(name, cancellationToken);
        if (existing is null)
        {
            throw new FeatureFlagNotFoundException(name);
        }

        await _store.SetAsync(name, enabled, modifiedBy, cancellationToken);

        FeatureFlagDescriptor? persisted = await _store.GetAsync(name, cancellationToken);
        DateTimeOffset timestamp = persisted?.LastModifiedUtc ?? _timeProvider.GetUtcNow();
        FeatureFlagDescriptor result = persisted?.LastModifiedUtc is not null
            ? persisted
            : existing with { Enabled = enabled, LastModifiedUtc = timestamp, ModifiedBy = modifiedBy };

        var change = new FeatureFlagChanged(name, enabled, modifiedBy, timestamp);
        await _notifier.PublishAsync(change, cancellationToken);

        return result;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="name"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="name"/> is null or whitespace, or violates <see cref="FeatureFlagNameValidator"/> rules.</exception>
    /// <exception cref="FeatureFlagNotFoundException">No flag with the given name exists in the store.</exception>
    private async Task<FeatureFlagDescriptor> ToggleCoreAsync(string name, string? modifiedBy, CancellationToken cancellationToken)
    {
        FeatureFlagNameValidator.EnsureValid(name);

        SemaphoreSlim gate = ToggleGates[StringComparer.OrdinalIgnoreCase.GetHashCode(name) & 63];
        await gate.WaitAsync(cancellationToken);
        try
        {
            FeatureFlagDescriptor? current = await _store.GetAsync(name, cancellationToken);
            if (current is null)
            {
                throw new FeatureFlagNotFoundException(name);
            }

            return await SetCoreAsync(name, !current.Enabled, modifiedBy, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }
}
