using Iconclass.Core;

namespace Iconclass.Core.Test;

public sealed class IcoTextTest
{
    [Theory]
    [InlineData("Löwe", "lowe")]
    [InlineData("  Croix   de Saint-André ", "croix de saint-andre")]
    [InlineData("Andrew’s cross", "andrew's cross")]
    [InlineData("猛獣", "猛獣")]
    [InlineData(null, "")]
    public void Normalize_Ok(string? text, string expected)
    {
        Assert.Equal(expected, IcoTextNormalizer.Normalize(text));
    }

    [Theory]
    [InlineData("male saints (with NAME)", "(with NAME)")]
    [InlineData("männliche Heilige (mit NAMEN)", "(mit NAMEN)")]
    [InlineData("(scenes from) specific works of literature " +
        "(with AUTHOR, Title)", "(with AUTHOR, Title)")]
    [InlineData("x (with BOOK CHAPTER:VERSE)", "(with BOOK CHAPTER:VERSE)")]
    [InlineData("no hint", null)]
    [InlineData(null, null)]
    public void GetHint_Ok(string? text, string? expected)
    {
        Assert.Equal(expected, IcoPlaceholderText.GetHint(text));
    }

    [Fact]
    public void Substitute_TemplateText_Substituted()
    {
        string? text = IcoPlaceholderText.Substitute(
            "male saints (with NAME) - stigmatization of male saint",
            "(with NAME)", "FOO");
        Assert.Equal("male saints (FOO) - stigmatization of male saint", text);
    }

    [Fact]
    public void Substitute_EarlierParenthesis_NotTouched()
    {
        // the official regex would replace "(symbolic)" here
        string? text = IcoPlaceholderText.Substitute(
            "(symbolic) things (with NAME)", "(with NAME)", "FOO");
        Assert.Equal("(symbolic) things (FOO)", text);
    }

    [Theory]
    [InlineData("male saints (with NAME)", "male saints (FOO)")]
    [InlineData("no hint", "no hint: FOO")]
    [InlineData(null, "(FOO)")]
    public void BuildValueText_Ok(string? text, string expected)
    {
        Assert.Equal(expected, IcoPlaceholderText.BuildValueText(text, "FOO"));
    }
}
