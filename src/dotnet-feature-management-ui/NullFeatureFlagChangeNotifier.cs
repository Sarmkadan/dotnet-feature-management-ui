namespace FeatureManagement.Ui;

/// <summary>
/// No-op <see cref="IFeatureFlagChangeNotifier"/> that discards every published change.
/// </summary>
/// <remarks>
/// Use this when real-time updates are disabled (<see cref="FeatureManagementUiOptions.EnableRealtimeUpdates"/> is <c>false</c>)
/// or in tests that do not need broadcasting. Subscribers are accepted but never invoked.
/// </remarks>
public sealed class NullFeatureFlagChangeNotifier : IFeatureFlagChangeNotifier
{
    /// <summary>
    /// Gets the shared instance. The type is stateless, so a single instance can be reused everywhere.
    /// </summary>
    public static NullFeatureFlagChangeNotifier Instance { get; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="NullFeatureFlagChangeNotifier"/> class.
    /// Use <see cref="Instance"/> instead.
    /// </summary>
    private NullFeatureFlagChangeNotifier()
    {
    }

    /// <summary>
    /// Never raised. Subscriptions are accepted and silently ignored.
    /// </summary>
    public event Func<FeatureFlagChanged, Task>? Changed
    {
        add
        {
        }

        remove
        {
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="change"/> is null.</exception>
    public Task PublishAsync(FeatureFlagChanged change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);

        return Task.CompletedTask;
    }
}
