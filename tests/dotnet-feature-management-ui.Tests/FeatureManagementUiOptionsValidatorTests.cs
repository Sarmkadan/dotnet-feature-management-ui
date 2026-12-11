using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureManagementUiOptionsValidatorTests
{
    private static FeatureManagementUiOptionsValidator Validator => FeatureManagementUiOptionsValidator.Instance;

    [Fact]
    public void DefaultOptions_AreValid()
    {
        ValidateOptionsResult result = Validator.Validate(null, new FeatureManagementUiOptions());

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("flags")]
    [InlineData("/flags/")]
    [InlineData("/")]
    [InlineData("/fl ags")]
    [InlineData("/flags?x")]
    [InlineData("/flags#x")]
    [InlineData("//admin")]
    [InlineData("/admin//flags")]
    [InlineData("/admin/../x")]
    [InlineData("/./flags")]
    [InlineData("/a\\b")]
    [InlineData("/%2e%2e/x")]
    [InlineData("/a\u0001b")]
    public void RoutePrefix_Invalid_Fails(string routePrefix)
    {
        var options = new FeatureManagementUiOptions { RoutePrefix = routePrefix };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("RoutePrefix", StringComparison.Ordinal));
    }

    [Fact]
    public void RoutePrefix_NestedPath_IsValid()
    {
        var options = new FeatureManagementUiOptions { RoutePrefix = "/admin/feature-flags" };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("/admin/v1.2-flags")]
    [InlineData("/feature_flags")]
    public void RoutePrefix_ValidWithDotsInsideSegment_IsValid(string routePrefix)
    {
        var options = new FeatureManagementUiOptions { RoutePrefix = routePrefix };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Title_Empty_Fails()
    {
        var options = new FeatureManagementUiOptions { Title = "" };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("Title", StringComparison.Ordinal));
    }

    [Fact]
    public void Title_TooLong_Fails()
    {
        var options = new FeatureManagementUiOptions { Title = new string('x', FeatureManagementUiOptionsValidator.MaxTitleLength + 1) };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("Title", StringComparison.Ordinal));
    }

    [Fact]
    public void Title_WithControlCharacter_Fails()
    {
        var options = new FeatureManagementUiOptions { Title = "Flags\r" };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("Title", StringComparison.Ordinal));
    }

    [Fact]
    public void Title_WithUnicodeLetters_IsValid()
    {
        var options = new FeatureManagementUiOptions { Title = "Funktionsschalter Übersicht" };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void AuthorizationPolicy_Whitespace_Fails()
    {
        var options = new FeatureManagementUiOptions { AuthorizationPolicy = " " };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("AuthorizationPolicy", StringComparison.Ordinal));
    }

    [Fact]
    public void AuthorizationPolicy_Null_IsValid()
    {
        var options = new FeatureManagementUiOptions { AuthorizationPolicy = null };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void HiddenFeature_Whitespace_Fails()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add(" ");

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains(result.Failures!, failure => failure.Contains("HiddenFeatures", StringComparison.Ordinal));
    }

    [Fact]
    public void HiddenFeature_Null_FailsWithNullMessage()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add(null!);

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Contains("FeatureManagementUiOptions.HiddenFeatures contains a null entry.", result.Failures!);
    }

    [Fact]
    public void HiddenFeature_WithNewline_MessageIsSingleLine()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("a\nb");

        ValidateOptionsResult result = Validator.Validate(null, options);

        string failure = Assert.Single(result.Failures!);
        Assert.Contains("\\u000A", failure, StringComparison.Ordinal);
        Assert.DoesNotContain('\n', failure);
    }

    [Fact]
    public void HiddenFeature_VeryLong_MessageIsTruncated()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add(new string('x', 500));

        ValidateOptionsResult result = Validator.Validate(null, options);

        string failure = Assert.Single(result.Failures!);
        Assert.True(failure.Length < 250);
    }

    [Fact]
    public void HiddenFeature_ValidName_IsValid()
    {
        var options = new FeatureManagementUiOptions();
        options.HiddenFeatures.Add("Killswitch.Payments");

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void MultipleProblems_ReportEachFailure()
    {
        var options = new FeatureManagementUiOptions
        {
            RoutePrefix = "flags",
            Title = "",
            AuthorizationPolicy = " ",
        };

        ValidateOptionsResult result = Validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Equal(3, result.Failures!.Count());
    }

    [Fact]
    public void EnsureValid_InvalidOptions_Throws()
    {
        var options = new FeatureManagementUiOptions { RoutePrefix = "flags" };

        OptionsValidationException exception = Assert.Throws<OptionsValidationException>(
            () => FeatureManagementUiOptionsValidator.EnsureValid(options));

        Assert.Equal(FeatureManagementUiOptions.SectionName, exception.OptionsName);
        Assert.Equal(typeof(FeatureManagementUiOptions), exception.OptionsType);
        Assert.Contains(exception.Failures, failure => failure.Contains("RoutePrefix", StringComparison.Ordinal));
    }

    [Fact]
    public void EnsureValid_ValidOptions_DoesNotThrow()
    {
        var exception = Record.Exception(() => FeatureManagementUiOptionsValidator.EnsureValid(new FeatureManagementUiOptions()));

        Assert.Null(exception);
    }

    [Fact]
    public void AddFeatureManagementUi_InvalidOptions_FailOnResolve()
    {
        var services = new ServiceCollection();
        services.AddFeatureManagementUi(options => options.RoutePrefix = "flags");

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(
            () => provider.GetRequiredService<IOptions<FeatureManagementUiOptions>>().Value);
    }
}
