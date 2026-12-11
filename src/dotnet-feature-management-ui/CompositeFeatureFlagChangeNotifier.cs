namespace FeatureManagement.Ui;

/// <summary>
/// <see cref="IFeatureFlagChangeNotifier"/> that fans each change out to several inner notifiers,
/// for example an in-process notifier together with a SignalR-backed one.
/// </summary>
/// <remarks>
/// Inner notifiers are published to sequentially, in the order they were supplied. Only after every
/// inner notifier has completed is <see cref="Changed"/> raised on this instance, so subscribers to the
/// composite observe each change exactly once. If an inner notifier or subscriber throws, the remaining
/// inner notifiers and subscribers are still invoked; once all have run, the captured exceptions are
/// rethrown together as an <see cref="AggregateException"/>.
/// </remarks>
public sealed class CompositeFeatureFlagChangeNotifier : IFeatureFlagChangeNotifier
{
    private readonly IFeatureFlagChangeNotifier[] _notifiers;

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositeFeatureFlagChangeNotifier"/> class.
    /// </summary>
    /// <param name="notifiers">The inner notifiers to publish to, in order. The sequence is copied.</param>
    /// <exception cref="ArgumentNullException"><paramref name="notifiers"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="notifiers"/> contains a null element.</exception>
    public CompositeFeatureFlagChangeNotifier(IEnumerable<IFeatureFlagChangeNotifier> notifiers)
    {
        ArgumentNullException.ThrowIfNull(notifiers);

        _notifiers = notifiers.ToArray();

        if (_notifiers.Any(notifier => notifier is null))
        {
            throw new ArgumentException("Notifiers must not contain null elements.", nameof(notifiers));
        }

        Notifiers = _notifiers;
    }

    /// <summary>
    /// Gets the inner notifiers, in the order they are published to.
    /// </summary>
    public IReadOnlyList<IFeatureFlagChangeNotifier> Notifiers { get; }

    /// <inheritdoc />
    public event Func<FeatureFlagChanged, Task>? Changed;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before all inner notifiers and subscribers were invoked.</exception>
    /// <exception cref="AggregateException">One or more inner notifiers or subscribers threw; contains every exception raised, with nested aggregates flattened.</exception>
    public async Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        List<Exception>? exceptions = null;

        foreach (IFeatureFlagChangeNotifier notifier in _notifiers)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await notifier.PublishAsync(change, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                AddException(ref exceptions, ex);
            }
        }

        Func<FeatureFlagChanged, Task>? handlers = Changed;
        if (handlers is not null)
        {
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await ((Func<FeatureFlagChanged, Task>)handler)(change).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    AddException(ref exceptions, ex);
                }
            }
        }

        if (exceptions is not null)
        {
            throw new AggregateException(exceptions);
        }
    }

    private static void AddException(ref List<Exception>? exceptions, Exception exception)
    {
        exceptions ??= [];

        if (exception is AggregateException aggregate)
        {
            exceptions.AddRange(aggregate.Flatten().InnerExceptions);
        }
        else
        {
            exceptions.Add(exception);
        }
    }
}
