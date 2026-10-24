using FeatureManagement.Ui;
using Microsoft.Extensions.DependencyInjection;

namespace FeatureManagement.Ui.Tests;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddFeatureManagementUi_ResolvesFeatureFlagManager()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddFeatureManagementUi()
            .BuildServiceProvider(validateScopes: true);

        using IServiceScope scope = provider.CreateScope();
        IFeatureFlagManager manager = scope.ServiceProvider.GetRequiredService<IFeatureFlagManager>();

        Assert.IsType<FeatureFlagManager>(manager);
    }

    [Fact]
    public void AddFeatureManagementUi_AppliesConfigureCallback()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddFeatureManagementUi(options => options.RoutePrefix = "/admin/flags")
            .BuildServiceProvider();

        FeatureManagementUiOptions options = provider.GetRequiredService<FeatureManagementUiOptions>();

        Assert.Equal("/admin/flags", options.RoutePrefix);
    }

    [Fact]
    public void AddFeatureManagementUi_WithoutConfigure_UsesDefaults()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddFeatureManagementUi()
            .BuildServiceProvider();

        FeatureManagementUiOptions options = provider.GetRequiredService<FeatureManagementUiOptions>();

        Assert.Equal("/feature-flags", options.RoutePrefix);
    }

    [Fact]
    public void AddFeatureManagementUi_RegistersDefaultStore()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddFeatureManagementUi()
            .BuildServiceProvider();

        Assert.IsType<InMemoryFeatureFlagStore>(provider.GetRequiredService<IFeatureFlagStore>());
    }

    [Fact]
    public void AddFeatureManagementUi_Generic_ResolvesCustomStore()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddFeatureManagementUi<CustomStore>()
            .BuildServiceProvider();

        Assert.IsType<CustomStore>(provider.GetRequiredService<IFeatureFlagStore>());
    }

    [Fact]
    public void AddFeatureManagementUi_Generic_ReplacesPreRegisteredStore()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IFeatureFlagStore>(new InMemoryFeatureFlagStore())
            .AddFeatureManagementUi<CustomStore>()
            .BuildServiceProvider();

        Assert.IsType<CustomStore>(provider.GetRequiredService<IFeatureFlagStore>());
        Assert.Single(provider.GetServices<IFeatureFlagStore>());
    }

    [Fact]
    public void AddFeatureManagementUi_DoesNotOverwritePreRegisteredStore()
    {
        var store = new InMemoryFeatureFlagStore();

        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IFeatureFlagStore>(store)
            .AddFeatureManagementUi()
            .BuildServiceProvider();

        Assert.Same(store, provider.GetRequiredService<IFeatureFlagStore>());
    }

    [Fact]
    public void AddFeatureManagementUi_ReturnsSameCollection()
    {
        var services = new ServiceCollection();

        IServiceCollection result = services.AddFeatureManagementUi();

        Assert.Same(services, result);
    }

    [Fact]
    public void AddFeatureManagementUi_NullServices_Throws()
    {
        IServiceCollection services = null!;

        Assert.Throws<ArgumentNullException>(() => services.AddFeatureManagementUi());
    }

    private sealed class CustomStore : IFeatureFlagStore
    {
        public Task<IReadOnlyList<FeatureFlagDescriptor>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<FeatureFlagDescriptor>>(Array.Empty<FeatureFlagDescriptor>());

        public Task<FeatureFlagDescriptor?> GetAsync(string name, CancellationToken cancellationToken = default) =>
            Task.FromResult<FeatureFlagDescriptor?>(null);

        public Task SetAsync(string name, bool enabled, string? modifiedBy = null, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
