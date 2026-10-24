using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace FeatureManagement.Ui;

/// <summary>
/// Extension methods that register the feature management UI services with an <see cref="IServiceCollection"/>.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the feature management UI services. Services that are already registered are kept as they are,
    /// so an application can supply its own <see cref="IFeatureFlagStore"/> before or after calling this method.
    /// </summary>
    /// <param name="services">The service collection to add the services to.</param>
    /// <param name="configure">An optional callback that customizes <see cref="FeatureManagementUiOptions"/>.</param>
    /// <returns>The same <paramref name="services"/> instance, so calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
    public static IServiceCollection AddFeatureManagementUi(this IServiceCollection services, Action<FeatureManagementUiOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        OptionsBuilder<FeatureManagementUiOptions> optionsBuilder = services.AddOptions<FeatureManagementUiOptions>();
        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        services.AddSingleton<IValidateOptions<FeatureManagementUiOptions>, FeatureManagementUiOptionsValidator>();
        optionsBuilder.ValidateOnStart();

        services.TryAddSingleton(static provider => provider.GetRequiredService<IOptions<FeatureManagementUiOptions>>().Value);
        services.TryAddSingleton<IFeatureFlagChangeNotifier, InProcessFeatureFlagChangeNotifier>();
        services.TryAddSingleton<IFeatureFlagStore, InMemoryFeatureFlagStore>();
        services.TryAddScoped<IFeatureFlagManager, FeatureFlagManager>();

        return services;
    }

    /// <summary>
    /// Registers the feature management UI services with <typeparamref name="TStore"/> as the <see cref="IFeatureFlagStore"/>.
    /// Any existing <see cref="IFeatureFlagStore"/> registration is replaced.
    /// </summary>
    /// <typeparam name="TStore">The store implementation to register as a singleton.</typeparam>
    /// <param name="services">The service collection to add the services to.</param>
    /// <param name="configure">An optional callback that customizes <see cref="FeatureManagementUiOptions"/>.</param>
    /// <returns>The same <paramref name="services"/> instance, so calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is null.</exception>
    public static IServiceCollection AddFeatureManagementUi<TStore>(this IServiceCollection services, Action<FeatureManagementUiOptions>? configure = null)
        where TStore : class, IFeatureFlagStore
    {
        ArgumentNullException.ThrowIfNull(services);

        services.RemoveAll<IFeatureFlagStore>();
        services.AddSingleton<IFeatureFlagStore, TStore>();

        return services.AddFeatureManagementUi(configure);
    }
}
