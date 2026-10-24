namespace FeatureManagement.Ui;

/// <summary>
/// Decorator over an <see cref="IFeatureFlagStore"/> that caches the result of <see cref="GetAllAsync"/> for a fixed time-to-live.
/// Single-flag lookups are served from the same cached snapshot. Writes through <see cref="SetAsync"/> invalidate the cache.
/// </summary>
/// <remarks>
/// Concurrent callers that miss the cache are serialized, so the inner store is queried once per expiry rather than once per caller.
/// The cache is process-local; changes made directly to the inner store (bypassing this decorator) are only visible after the TTL elapses
/// or after <see cref="Invalidate"/> is called.
/// </remarks>
public sealed class CachingFeatureFlagStore : IFeatureFlagStore
{
    private readonly IFeatureFlagStore _inner;
    private readonly TimeSpan _ttl;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private IReadOnlyList<FeatureFlagDescriptor>? _cached;
    private DateTimeOffset _cachedAt;

    /// <summary>
    /// Creates a <see cref="CachingFeatureFlagStore"/> that wraps <paramref name="inner"/>.
    /// </summary>
    /// <param name="inner">The store to read from and write to.</param>
    /// <param name="ttl">How long a cached snapshot remains valid. Must be greater than zero.</param>
    /// <param name="timeProvider">The clock used to measure cache age. Defaults to <see cref="TimeProvider.System"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="inner"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="ttl"/> is less than or equal to zero.</exception>
    public CachingFeatureFlagStore(IFeatureFlagStore inner, TimeSpan ttl, TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(ttl, TimeSpan.Zero);

        _inner = inner;
        _ttl = ttl;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Returns the cached snapshot while it is younger than the TTL; otherwise reloads it from the inner store.
    /// </remarks>
    public async Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_cached is not null && IsFresh())
            {
                return _cached;
            }

            IReadOnlyList<FeatureFlagDescriptor> snapshot = await _inner.GetAllAsync(cancellationToken).ConfigureAwait(false);

            _cached = snapshot;
            _cachedAt = _timeProvider.GetUtcNow();

            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    public async Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Feature name must not be null, empty or whitespace.", nameof(name));
        }

        IReadOnlyList<FeatureFlagDescriptor> flags = await GetAllAsync(cancellationToken).ConfigureAwait(false);

        foreach (FeatureFlagDescriptor flag in flags)
        {
            if (string.Equals(flag.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return flag;
            }
        }

        return null;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Forwards the change to the inner store and then invalidates the cache, so the next read observes the new state.
    /// </remarks>
    public async Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        await _inner.SetAsync(name, enabled, modifiedBy, cancellationToken).ConfigureAwait(false);

        Invalidate();
    }

    /// <summary>
    /// Discards the cached snapshot so the next <see cref="GetAllAsync"/> call reloads from the inner store.
    /// </summary>
    public void Invalidate()
    {
        _cached = null;
    }

    private bool IsFresh()
    {
        return _timeProvider.GetUtcNow() - _cachedAt < _ttl;
    }
}
