namespace FeatureManagement.Ui;

/// <summary>
/// <see cref="IFeatureFlagChangeNotifier"/> that fans each change out to several inner notifiers,
/// for example an in-process notifier together with a SignalR-backed one.
/// </summary>
/// <remarks>
/// Inner notifiers are published to sequentially, in the order they were supplied. Only after every
/// inner notifier has completed is <see cref="Changed"/> raised on this instance, so subscribers to the
/// composite observe each change exactly once. If an inner notifier throws, the exception propagates
/// immediately: the remaining inner notifiers are not called and <see cref="Changed"/> is not raised.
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
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled while publishing to an inner notifier.</exception>
    public async Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        foreach (IFeatureFlagChangeNotifier notifier in _notifiers)
        {
            await notifier.PublishAsync(change, cancellationToken);
        }

        Func<FeatureFlagChanged, Task>? handlers = Changed;
        if (handlers is null)
        {
            return;
        }

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            await ((Func<FeatureFlagChanged, Task>)handler)(change);
        }
    }
}
