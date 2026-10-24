namespace FeatureManagement.Ui;

/// <summary>
/// Convenience extensions for subscribing to <see cref="IFeatureFlagChangeNotifier"/> changes
/// without manipulating the <see cref="IFeatureFlagChangeNotifier.Changed"/> event directly.
/// </summary>
public static class FeatureFlagChangeNotifierExtensions
{
    /// <summary>
    /// Subscribes an asynchronous handler to every flag change published by the notifier.
    /// </summary>
    /// <param name="notifier">The notifier to subscribe to.</param>
    /// <param name="handler">The handler invoked for each change.</param>
    /// <returns>
    /// An <see cref="IDisposable"/> that removes the subscription when disposed. Disposing it more than once has no further effect.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="notifier"/> or <paramref name="handler"/> is null.</exception>
    public static IDisposable Subscribe(this IFeatureFlagChangeNotifier notifier, Func<FeatureFlagChanged, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(handler);

        notifier.Changed += handler;
        return new Subscription(notifier, handler);
    }

    /// <summary>
    /// Subscribes a synchronous handler to every flag change published by the notifier.
    /// </summary>
    /// <param name="notifier">The notifier to subscribe to.</param>
    /// <param name="handler">The handler invoked for each change.</param>
    /// <returns>
    /// An <see cref="IDisposable"/> that removes the subscription when disposed. Disposing it more than once has no further effect.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="notifier"/> or <paramref name="handler"/> is null.</exception>
    public static IDisposable Subscribe(this IFeatureFlagChangeNotifier notifier, Action<FeatureFlagChanged> handler)
    {
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(handler);

        return notifier.Subscribe(change =>
        {
            handler(change);
            return Task.CompletedTask;
        });
    }

    /// <summary>
    /// Subscribes an asynchronous handler to changes of a single feature flag.
    /// </summary>
    /// <param name="notifier">The notifier to subscribe to.</param>
    /// <param name="featureName">The feature name to match. Compared case-insensitively.</param>
    /// <param name="handler">The handler invoked for changes to the named feature.</param>
    /// <returns>
    /// An <see cref="IDisposable"/> that removes the subscription when disposed. Disposing it more than once has no further effect.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="notifier"/> or <paramref name="handler"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="featureName"/> is null, empty, or whitespace.</exception>
    public static IDisposable Subscribe(this IFeatureFlagChangeNotifier notifier, string featureName, Func<FeatureFlagChanged, Task> handler)
    {
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(handler);

        if (string.IsNullOrWhiteSpace(featureName))
        {
            throw new ArgumentException("Feature name must not be null or whitespace.", nameof(featureName));
        }

        return notifier.Subscribe(change =>
            string.Equals(change.Name, featureName, StringComparison.OrdinalIgnoreCase)
                ? handler(change)
                : Task.CompletedTask);
    }

    /// <summary>
    /// Removes a handler from a notifier's <see cref="IFeatureFlagChangeNotifier.Changed"/> event when disposed.
    /// </summary>
    private sealed class Subscription : IDisposable
    {
        private IFeatureFlagChangeNotifier? _notifier;
        private readonly Func<FeatureFlagChanged, Task> _handler;

        /// <summary>
        /// Initializes a new instance of the <see cref="Subscription"/> class.
        /// </summary>
        /// <param name="notifier">The notifier the handler was added to.</param>
        /// <param name="handler">The handler to remove on disposal.</param>
        public Subscription(IFeatureFlagChangeNotifier notifier, Func<FeatureFlagChanged, Task> handler)
        {
            _notifier = notifier;
            _handler = handler;
        }

        /// <summary>
        /// Removes the handler from the notifier. Subsequent calls do nothing.
        /// </summary>
        public void Dispose()
        {
            IFeatureFlagChangeNotifier? notifier = Interlocked.Exchange(ref _notifier, null);
            if (notifier is null)
            {
                return;
            }

            notifier.Changed -= _handler;
        }
    }
}
