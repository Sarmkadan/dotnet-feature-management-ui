namespace FeatureManagement.Ui;

/// <summary>
/// In-process <see cref="IFeatureFlagChangeNotifier"/> that invokes <see cref="Changed"/> subscribers
/// sequentially, in subscription order, so that notification ordering is deterministic.
/// </summary>
/// <remarks>
/// If a subscriber throws, the remaining subscribers are still invoked. Once all subscribers have run,
/// any captured exceptions are rethrown together as an <see cref="AggregateException"/>.
/// </remarks>
public sealed class InProcessFeatureFlagChangeNotifier : IFeatureFlagChangeNotifier
{
    /// <inheritdoc />
    public event Func<FeatureFlagChanged, Task>? Changed;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled before the first subscriber was invoked. Once publishing has started, every subscriber runs regardless of cancellation.</exception>
    /// <exception cref="AggregateException">One or more subscribers threw, including with <see cref="OperationCanceledException"/>; contains every exception raised.</exception>
    public async Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        Func<FeatureFlagChanged, Task>? handlers = Changed;
        if (handlers is null)
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();

        List<Exception>? exceptions = null;

        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                await ((Func<FeatureFlagChanged, Task>)handler)(change).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                exceptions ??= [];
                exceptions.Add(ex);
            }
        }

        if (exceptions is not null)
        {
            throw new AggregateException(exceptions);
        }
    }
}
