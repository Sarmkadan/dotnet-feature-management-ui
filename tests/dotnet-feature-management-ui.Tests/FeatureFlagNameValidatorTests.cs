using System.Globalization;
using FeatureManagement.Ui;

namespace FeatureManagement.Ui.Tests;

public class FeatureFlagNameValidatorTests
{
    private const int PropertyIterations = 5000;
    private const int PropertySeed = 12345;

    // Letters and digits (including non-ASCII): a b c X Y Z 0 1 9, U+00DC, U+4E2D, U+0663 (Arabic-Indic digit three).
    private static readonly char[] LetterDigitChars = "abcXYZ019\u00DC\u4E2D\u0663".ToCharArray();
    private static readonly char[] AllowedPunctuationChars = "_-.:".ToCharArray();

    // Space, ASCII punctuation, tab, newline, carriage return, NBSP, em space, ideographic space,
    // zero-width space, combining acute accent, and an emoji as a surrogate pair.
    private static readonly char[] ForbiddenChars =
        " /\\@!#$%^&*()+=,;'\"<>?[]{}|`~\t\n\r\u00A0\u2003\u3000\u200B\u0301\uD83D\uDE00".ToCharArray();

    [Fact]
    public void IsValid_Null_False()
    {
        Assert.False(FeatureFlagNameValidator.IsValid(null));
    }

    [Fact]
    public void IsValid_Empty_False()
    {
        Assert.False(FeatureFlagNameValidator.IsValid(string.Empty));
    }

    [Fact]
    public void IsValid_MaxLength_True()
    {
        string name = new('a', FeatureFlagNameValidator.MaxLength);

        Assert.True(FeatureFlagNameValidator.IsValid(name));
    }

    [Fact]
    public void IsValid_MaxLengthPlusOne_False()
    {
        string name = new('a', FeatureFlagNameValidator.MaxLength + 1);

        Assert.False(FeatureFlagNameValidator.IsValid(name));
    }

    [Theory]
    [InlineData("Checkout.V2")]
    [InlineData("a_b-c:d")]
    [InlineData("\u00DCn\u00EFcode")]
    public void IsValid_AllowedPunctuation_True(string name)
    {
        Assert.True(FeatureFlagNameValidator.IsValid(name));
    }

    [Theory]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("a\tb")]
    [InlineData("a\u00A0b")]
    [InlineData("a@b")]
    [InlineData("a\u200Bb")]
    public void IsValid_ForbiddenChars_False(string name)
    {
        Assert.False(FeatureFlagNameValidator.IsValid(name));
    }

    [Fact]
    public void EnsureValid_Null_ThrowsArgumentNull()
    {
        string? name = null;

        var ex = Assert.Throws<ArgumentNullException>(() => FeatureFlagNameValidator.EnsureValid(name, "name"));

        Assert.Equal("name", ex.ParamName);
    }

    [Fact]
    public void EnsureValid_Invalid_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.EnsureValid("a b", "name"));
    }

    [Fact]
    public void Normalize_ValidName_ReturnsSame()
    {
        Assert.Equal("Checkout.V2", FeatureFlagNameValidator.Normalize("Checkout.V2"));
    }

    [Fact]
    public void Normalize_Invalid_Throws()
    {
        Assert.Throws<ArgumentException>(() => FeatureFlagNameValidator.Normalize("a b"));
    }

    [Fact]
    public void Property_IsValidMatchesReferenceRule()
    {
        int valid = 0;
        int invalid = 0;
        int index = 0;

        foreach (string candidate in GenerateCandidates())
        {
            bool expected = ReferenceIsValid(candidate);
            bool actual = FeatureFlagNameValidator.IsValid(candidate);

            Assert.True(
                expected == actual,
                $"Iteration {index} (seed {PropertySeed}): IsValid returned {actual}, reference returned {expected} for code units [{DescribeCodeUnits(candidate)}].");

            if (expected)
            {
                valid++;
            }
            else
            {
                invalid++;
            }

            index++;
        }

        // Guard against a generator that only produces one class of input.
        Assert.True(valid > 0 && invalid > 0, $"Generator produced valid={valid}, invalid={invalid}.");
    }

    [Fact]
    public void Property_IsValidAgreesWithEnsureValid()
    {
        int index = 0;

        foreach (string candidate in GenerateCandidates())
        {
            bool isValid = FeatureFlagNameValidator.IsValid(candidate);
            Exception? thrown = Record.Exception(() => FeatureFlagNameValidator.EnsureValid(candidate, "name"));

            Assert.True(
                (thrown is not null) == !isValid,
                $"Iteration {index} (seed {PropertySeed}): IsValid={isValid} but EnsureValid threw {thrown?.GetType().Name ?? "nothing"} for code units [{DescribeCodeUnits(candidate)}].");

            index++;
        }
    }

    private static IEnumerable<string> GenerateCandidates()
    {
        var random = new Random(PropertySeed);

        for (int i = 0; i < PropertyIterations; i++)
        {
            int length = random.Next(0, FeatureFlagNameValidator.MaxLength + 13);

            // A quarter of the inputs use only allowed characters, so that valid names are well represented.
            bool allowedOnly = random.Next(4) == 0;
            char[] pool = allowedOnly
                ? [.. LetterDigitChars, .. AllowedPunctuationChars]
                : [.. LetterDigitChars, .. AllowedPunctuationChars, .. ForbiddenChars];

            char[] buffer = new char[length];
            for (int j = 0; j < length; j++)
            {
                buffer[j] = pool[random.Next(pool.Length)];
            }

            yield return new string(buffer);
        }
    }

    /// <summary>
    /// Independent restatement of the naming rule, written from the specification rather than from the production code.
    /// </summary>
    private static bool ReferenceIsValid(string? name)
    {
        if (name is null || name.Length == 0 || name.All(char.IsWhiteSpace))
        {
            return false;
        }

        if (name.Length > FeatureFlagNameValidator.MaxLength)
        {
            return false;
        }

        foreach (char c in name)
        {
            if (char.IsWhiteSpace(c))
            {
                return false;
            }

            bool isLetterOrDigit = CharUnicodeInfo.GetUnicodeCategory(c) switch
            {
                UnicodeCategory.UppercaseLetter
                    or UnicodeCategory.LowercaseLetter
                    or UnicodeCategory.TitlecaseLetter
                    or UnicodeCategory.ModifierLetter
                    or UnicodeCategory.OtherLetter
                    or UnicodeCategory.DecimalDigitNumber => true,
                _ => false,
            };

            if (!isLetterOrDigit && c is not ('_' or '-' or '.' or ':'))
            {
                return false;
            }
        }

        return true;
    }

    private static string DescribeCodeUnits(string value) =>
        string.Join(" ", value.Select(c => ((int)c).ToString("X4", CultureInfo.InvariantCulture)));
}
