using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class ExceptionContractTests
{
    [Fact]
    public void NotFound_IsKeyNotFoundException()
    {
        var exception = new FeatureFlagNotFoundException("Beta");

        Assert.IsAssignableFrom<KeyNotFoundException>(exception);
        Assert.Equal("Beta", exception.FeatureName);
    }

    [Fact]
    public void NotFound_MessageContainsName()
    {
        var exception = new FeatureFlagNotFoundException("Beta");

        Assert.Equal("Feature flag 'Beta' was not found in the store.", exception.Message);
    }

    [Fact]
    public void NotFound_InnerExceptionPreserved()
    {
        var inner = new InvalidOperationException("store offline");

        var exception = new FeatureFlagNotFoundException("Beta", inner);

        Assert.Same(inner, exception.InnerException);
        Assert.Equal("Beta", exception.FeatureName);
        Assert.Contains("Beta", exception.Message);
    }

    [Fact]
    public void NotFound_NullName_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new FeatureFlagNotFoundException(null!));
    }

    [Fact]
    public void NotAllowed_ReadOnly_MessageMentionsAllowToggle()
    {
        var exception = new FeatureToggleNotAllowedException("Beta", FeatureToggleDenialReason.ReadOnly);

        Assert.Contains("AllowToggle", exception.Message);
        Assert.Equal("Beta", exception.FeatureName);
        Assert.Equal(FeatureToggleDenialReason.ReadOnly, exception.Reason);
    }

    [Fact]
    public void NotAllowed_Hidden_MessageContainsName()
    {
        var exception = new FeatureToggleNotAllowedException("Kill", FeatureToggleDenialReason.Hidden);

        Assert.Contains("'Kill'", exception.Message);
        Assert.Equal("Kill", exception.FeatureName);
        Assert.Equal(FeatureToggleDenialReason.Hidden, exception.Reason);
    }

    [Fact]
    public void NotAllowed_IsInvalidOperationException()
    {
        var exception = new FeatureToggleNotAllowedException("Beta", FeatureToggleDenialReason.ReadOnly);

        Assert.IsAssignableFrom<InvalidOperationException>(exception);
    }

    [Fact]
    public void NotAllowed_UnknownReason_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FeatureToggleNotAllowedException("Beta", (FeatureToggleDenialReason)42));
    }

    [Fact]
    public void NotAllowed_NullName_ThrowsArgumentNull()
    {
        Assert.Throws<ArgumentNullException>(() => new FeatureToggleNotAllowedException(null!, FeatureToggleDenialReason.Hidden));
    }

    [Fact]
    public async Task ToggleAsync_HiddenFlag_ReasonIsHidden()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Kill", true)]);
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("Kill");
        var manager = CreateManager(store, options);

        FeatureToggleNotAllowedException exception = await Assert.ThrowsAsync<FeatureToggleNotAllowedException>(
            () => manager.ToggleAsync("Kill", "alice"));

        Assert.Equal(FeatureToggleDenialReason.Hidden, exception.Reason);
        Assert.Equal("Kill", exception.FeatureName);
    }

    [Fact]
    public async Task SetAsync_ReadOnly_ReasonIsReadOnly()
    {
        var store = new InMemoryFeatureFlagStore([new FeatureFlagDescriptor("Beta", false)]);
        var options = new FeatureManagementUiOptions { AllowToggle = false };
        var manager = CreateManager(store, options);

        FeatureToggleNotAllowedException exception = await Assert.ThrowsAsync<FeatureToggleNotAllowedException>(
            () => manager.SetAsync("Beta", true, "alice"));

        Assert.Equal(FeatureToggleDenialReason.ReadOnly, exception.Reason);
        Assert.Equal("Beta", exception.FeatureName);
    }

    [Fact]
    public async Task SetAsync_Unknown_FeatureNameMatchesInput()
    {
        var store = new InMemoryFeatureFlagStore();
        var manager = CreateManager(store, new FeatureManagementUiOptions());

        FeatureFlagNotFoundException exception = await Assert.ThrowsAsync<FeatureFlagNotFoundException>(
            () => manager.SetAsync("Missing", true, "alice"));

        Assert.Equal("Missing", exception.FeatureName);
    }

    private static FeatureFlagManager CreateManager(IFeatureFlagStore store, FeatureManagementUiOptions options)
    {
        return new FeatureFlagManager(store, new InProcessFeatureFlagChangeNotifier(), options);
    }
}
