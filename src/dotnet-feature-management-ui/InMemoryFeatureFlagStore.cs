using System.Collections.Concurrent;

namespace FeatureManagement.Ui;

/// <summary>
/// Thread-safe, process-local <see cref="IFeatureFlagStore"/> that keeps flag state in memory.
/// Intended for tests, samples and single-instance hosts; state is lost when the process exits.
/// </summary>
public sealed class InMemoryFeatureFlagStore : IFeatureFlagStore
{
    private readonly ConcurrentDictionary<string, FeatureFlagDescriptor> _flags =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Creates an empty <see cref="InMemoryFeatureFlagStore"/>.
    /// </summary>
    public InMemoryFeatureFlagStore()
    {
    }

    /// <summary>
    /// Creates an <see cref="InMemoryFeatureFlagStore"/> pre-populated with the given flags.
    /// </summary>
    /// <param name="seed">The initial flags. If several descriptors share a name, the last one wins.</param>
    /// <exception cref="ArgumentNullException"><paramref name="seed"/> is null, or contains a null entry.</exception>
    public InMemoryFeatureFlagStore(IEnumerable<FeatureFlagDescriptor> seed)
    {
        ArgumentNullException.ThrowIfNull(seed);

        foreach (FeatureFlagDescriptor descriptor in seed)
        {
            Add(descriptor);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<FeatureFlagDescriptor> snapshot = _flags.Values
            .OrderBy(descriptor => descriptor.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Task.FromResult(snapshot);
    }

    /// <inheritdoc />
    public Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(name);

        _flags.TryGetValue(name, out FeatureFlagDescriptor? descriptor);

        return Task.FromResult(descriptor);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Updates an existing flag in place (preserving its stored name and description), or creates a new flag
    /// with no description if none exists. The update is atomic with respect to other callers.
    /// </remarks>
    public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(name);

        DateTimeOffset timestamp = DateTimeOffset.UtcNow;

        _flags.AddOrUpdate(
            name,
            _ => new FeatureFlagDescriptor(name, enabled, null, timestamp, modifiedBy),
            (_, existing) => existing with { Enabled = enabled, LastModifiedUtc = timestamp, ModifiedBy = modifiedBy });

        return Task.CompletedTask;
    }

    /// <summary>
    /// Adds or replaces a flag synchronously. Intended for seeding stores in tests.
    /// </summary>
    /// <param name="descriptor">The flag to store. An existing flag with the same name is replaced.</param>
    /// <exception cref="ArgumentNullException"><paramref name="descriptor"/> is null.</exception>
    public void Add(FeatureFlagDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);

        _flags[descriptor.Name] = descriptor;
    }
}
