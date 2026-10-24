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
    private readonly HashSet<IFeatureFlagChangeNotifier> _attached = new(ReferenceEqualityComparer.Instance);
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
    /// An <see cref="IDisposable"/> that unsubscribes from <paramref name="notifier"/> and releases it for
    /// re-attachment when disposed. Disposing it more than once is safe.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="notifier"/> is null.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="notifier"/> is already attached to this audit log and has not been detached.</exception>
    public IDisposable Attach(IFeatureFlagChangeNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(notifier);

        lock (_gate)
        {
            if (!_attached.Add(notifier))
            {
                throw new InvalidOperationException("The notifier is already attached to this audit log.");
            }
        }

        Func<FeatureFlagChanged, Task> handler = change => RecordAsync(change);
        notifier.Changed += handler;

        return new Subscription(this, notifier, handler);
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="change"/> has a default <see cref="FeatureFlagChanged.TimestampUtc"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    public Task RecordAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (change.TimestampUtc == default)
        {
            throw new ArgumentException("TimestampUtc must be set.", nameof(change));
        }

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
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
    public Task<IReadOnlyList<FeatureFlagChanged>> GetHistoryAsync(string name, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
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
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> has been cancelled.</exception>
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
    /// Forgets an attached notifier so that it may be attached again.
    /// </summary>
    /// <param name="notifier">The notifier to release.</param>
    private void Release(IFeatureFlagChangeNotifier notifier)
    {
        lock (_gate)
        {
            _attached.Remove(notifier);
        }
    }

    /// <summary>
    /// Unsubscribes a notifier and releases it from the attached set when disposed.
    /// </summary>
    private sealed class Subscription : IDisposable
    {
        private readonly InMemoryFeatureFlagAuditLog _owner;
        private readonly IFeatureFlagChangeNotifier _notifier;
        private readonly Func<FeatureFlagChanged, Task> _handler;
        private int _disposed;

        public Subscription(InMemoryFeatureFlagAuditLog owner, IFeatureFlagChangeNotifier notifier, Func<FeatureFlagChanged, Task> handler)
        {
            _owner = owner;
            _notifier = notifier;
            _handler = handler;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                _notifier.Changed -= _handler;
                _owner.Release(_notifier);
            }
        }
    }
}
