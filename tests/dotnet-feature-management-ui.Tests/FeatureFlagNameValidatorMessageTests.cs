using System.Text;
using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagNameValidatorMessageTests
{
    [Fact]
    public void EnsureValid_ControlChar_MessageHasCodePointNotRawChar()
    {
        var ex = Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.EnsureValid("a\u001bb"));

        Assert.Contains("U+001B at position 1", ex.Message);
        // Ordinal char search: culture-sensitive string search treats ESC as ignorable and matches it spuriously.
        Assert.False(ex.Message.Contains('\u001b'));
    }

    [Fact]
    public void EnsureValid_LoneSurrogate_MessageIsValidUtf16()
    {
        var ex = Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.EnsureValid("a\ud83d"));

        Assert.Contains("U+D83D", ex.Message);
        // Throws EncoderFallbackException if the message contains an unpaired surrogate.
        Encoding strictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        strictUtf8.GetBytes(ex.Message);
    }

    [Fact]
    public void EnsureValid_PrintableInvalidChar_ShowsChar()
    {
        var ex = Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.EnsureValid("a/b"));

        Assert.Contains("'/' (U+002F) at position 1", ex.Message);
    }

    [Fact]
    public void EnsureValid_ParamNameIsCallerExpression()
    {
        string? flagName = "bad name";

        var ex = Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.EnsureValid(flagName));

        Assert.Equal("flagName", ex.ParamName);
    }
}
