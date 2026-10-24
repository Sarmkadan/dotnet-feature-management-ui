namespace FeatureManagement.Ui;

/// <summary>
/// Thread-safe, process-local <see cref="IFeatureFlagAuditLog"/> that keeps a bounded history in memory.
/// Intended for tests, samples and single-instance hosts; history is lost when the process exits.
/// </summary>
/// <remarks>
/// When the number of entries exceeds the configured capacity, the oldest entries are discarded.
/// </remarks>
public sealed class InMemoryFeatureFlagAuditLog : IFeatureFlagAuditLog
{
    private readonly object _gate = new();
    private readonly List<FeatureFlagChanged> _entries = [];
    private readonly int _capacity;

    /// <summary>
    /// Creates an <see cref="InMemoryFeatureFlagAuditLog"/> that retains at most <paramref name="capacity"/> entries.
    /// </summary>
    /// <param name="capacity">The maximum number of entries to retain. Defaults to 1000.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is less than 1.</exception>
    public InMemoryFeatureFlagAuditLog(int capacity = 1000)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
    }

    /// <summary>
    /// Subscribes to <see cref="IFeatureFlagChangeNotifier.Changed"/> so that every published change is recorded.
    /// </summary>
    /// <param name="notifier">The notifier to listen to.</param>
    /// <returns>
    /// An <see cref="IDisposable"/> that unsubscribes from <paramref name="notifier"/> when disposed.
    /// Disposing it more than once is safe.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="notifier"/> is null.</exception>
    public IDisposable Attach(IFeatureFlagChangeNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(notifier);

        Func<FeatureFlagChanged, Task> handler = change => RecordAsync(change);
        notifier.Changed += handler;

        return new Subscription(notifier, handler);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
    public Task RecordAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            _entries.Add(change);

            int overflow = _entries.Count - _capacity;
            if (overflow > 0)
            {
                _entries.RemoveRange(0, overflow);
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException"><paramref name="name"/> is null, empty or whitespace.</exception>
    public Task<IReadOnlyList<FeatureFlagChanged>> GetHistoryAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A feature name must be provided.", nameof(name));
        }

        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            IReadOnlyList<FeatureFlagChanged> history = Newest(_entries)
                .Where(entry => string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return Task.FromResult(history);
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is less than 0.</exception>
    public Task<IReadOnlyList<FeatureFlagChanged>> GetRecentAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            IReadOnlyList<FeatureFlagChanged> recent = Newest(_entries)
                .Take(count)
                .ToList();

            return Task.FromResult(recent);
        }
    }

    /// <summary>
    /// Orders entries newest first. Entries sharing a timestamp are ordered by insertion, latest first,
    /// so the result is deterministic even when the clock does not advance between two changes.
    /// </summary>
    private static IEnumerable<FeatureFlagChanged> Newest(IEnumerable<FeatureFlagChanged> entries) =>
        entries.Reverse().OrderByDescending(entry => entry.TimestampUtc);

    /// <summary>
    /// Removes a notifier subscription when disposed.
    /// </summary>
    private sealed class Subscription : IDisposable
    {
        private readonly IFeatureFlagChangeNotifier _notifier;
        private readonly Func<FeatureFlagChanged, Task> _handler;
        private int _disposed;

        public Subscription(IFeatureFlagChangeNotifier notifier, Func<FeatureFlagChanged, Task> handler)
        {
            _notifier = notifier;
            _handler = handler;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _notifier.Changed -= _handler;
            }
        }
    }
}
