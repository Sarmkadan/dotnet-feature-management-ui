using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagDescriptorTests
{
    [Fact]
    public void Constructor_NullName_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => new FeatureFlagDescriptor(null!, true));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void Constructor_WhiteSpaceName_Throws(string name)
    {
        Assert.Throws<ArgumentException>(() => new FeatureFlagDescriptor(name, true));
    }

    [Fact]
    public void Constructor_DescriptionLongerThanLimit_Throws()
    {
        string description = new('x', 2000);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new FeatureFlagDescriptor("Alpha", true, description));
    }

    [Fact]
    public void Constructor_DescriptionAtLimit_IsAccepted()
    {
        string description = new('x', 1024);

        var flag = new FeatureFlagDescriptor("Alpha", true, description);

        Assert.Equal(description, flag.Description);
    }

    [Fact]
    public void Constructor_ValidArguments_SetsProperties()
    {
        var modified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var flag = new FeatureFlagDescriptor("Alpha", true, "Test flag", modified, "ops");

        Assert.Equal("Alpha", flag.Name);
        Assert.True(flag.Enabled);
        Assert.Equal("Test flag", flag.Description);
        Assert.Equal(modified, flag.LastModifiedUtc);
        Assert.Equal("ops", flag.ModifiedBy);
    }

    [Fact]
    public void With_EnabledChange_PreservesNameAndDescription()
    {
        var original = new FeatureFlagDescriptor("Alpha", false, "Test flag");

        var updated = original with { Enabled = true };

        Assert.True(updated.Enabled);
        Assert.Equal("Alpha", updated.Name);
        Assert.Equal("Test flag", updated.Description);
        Assert.NotEqual(original, updated);
    }

    [Fact]
    public void With_EmptyName_Throws()
    {
        var original = new FeatureFlagDescriptor("Alpha", true);

        Assert.ThrowsAny<ArgumentException>(() => original with { Name = "" });
    }

    [Fact]
    public void With_TooLongDescription_Throws()
    {
        var original = new FeatureFlagDescriptor("Alpha", true);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => original with { Description = new string('x', 2000) });
    }

    [Fact]
    public void Equality_SameValues_AreEqual()
    {
        var first = new FeatureFlagDescriptor("Alpha", true, "Test flag");
        var second = new FeatureFlagDescriptor("Alpha", true, "Test flag");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }
}
