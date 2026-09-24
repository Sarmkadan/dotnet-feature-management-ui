using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureManagementUiOptionsTests
{
    [Fact]
    public void Defaults_AreSensible()
    {
        var options = new FeatureManagementUiOptions();

        Assert.Equal("/feature-flags", options.RoutePrefix);
        Assert.True(options.AllowToggle);
        Assert.True(options.EnableRealtimeUpdates);
        Assert.Null(options.AuthorizationPolicy);
        Assert.Empty(options.HiddenFeatures);
    }

    [Fact]
    public void HiddenFeatures_IsCaseInsensitive()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("KillSwitch");

        Assert.Contains("killswitch", options.HiddenFeatures);
    }
}
