using Iconclass.Core;
using System.Collections.Generic;

namespace Iconclass.Core.Test;

public sealed class IcoNotationSyntaxTest
{
    [Theory]
    [InlineData("71H7131", "71H7131")]
    [InlineData("  71 H 71 31 ", "71H7131")]
    [InlineData("11 H (ANTONY ABBOT) 35 1", "11H(ANTONY ABBOT)351")]
    [InlineData("11H(  ANTONY   ABBOT )", "11H(ANTONY ABBOT)")]
    [InlineData("25 F 23 (LION) (+12 3)", "25F23(LION)(+123)")]
    [InlineData("11hh", "11HH")]
    [InlineData("83(OVID, Metamorphoses I:1-20)",
        "83(OVID, Metamorphoses I:1-20)")]
    [InlineData("48C(+71(...))", "48C(+71(...))")]
    [InlineData("25FF(+7q15)", "25FF(+7q15)")]
    public void TryNormalize_Valid_Ok(string input, string expected)
    {
        bool ok = IcoNotationSyntax.TryNormalize(input, out string normalized,
            out string? error);

        Assert.True(ok, error);
        Assert.Equal(expected, normalized);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("11H(")]
    [InlineData("11H)")]
    [InlineData("11H((A))")]
    [InlineData("11H()")]
    public void TryNormalize_Invalid_False(string input)
    {
        Assert.False(IcoNotationSyntax.TryNormalize(input, out _,
            out string? error));
        Assert.NotNull(error);
    }

    [Fact]
    public void SplitCompound_ColonsInsideBrackets_Preserved()
    {
        IList<string> parts = IcoNotationSyntax.SplitCompound(
            "14:83(OVID, Metamorphoses I:1-20):49G9");

        Assert.Equal(["14", "83(OVID, Metamorphoses I:1-20)", "49G9"], parts);
    }

    [Theory]
    [InlineData("7", "7", null, "", null)]
    [InlineData("140", "140", null, "", null)]
    [InlineData("71H7131", "71H7131", null, "", null)]
    [InlineData("11HH", "11HH", null, "", null)]
    [InlineData("11H(...)", "11H", "...", "", null)]
    [InlineData("11H(FRANCIS)59", "11H", "FRANCIS", "59", null)]
    [InlineData("25F23(LION)(+12)", "25F23", "LION", "", "12")]
    [InlineData("25F(+12)", "25F", null, "", "12")]
    [InlineData("48C(+71(...))", "48C", null, "", "71(...)")]
    public void Parse_Valid_Parts(string notation, string prefix,
        string? bracket, string after, string? key)
    {
        IcoNotationParts? parts = IcoNotationSyntax.Parse(notation);

        Assert.NotNull(parts);
        Assert.Equal(prefix, parts.Prefix);
        Assert.Equal(bracket, parts.Bracket);
        Assert.Equal(after, parts.After);
        Assert.Equal(key, parts.Key);
        Assert.Equal(notation, parts.ToString());
    }

    [Theory]
    [InlineData("11J")]           // no J in Iconclass
    [InlineData("1H")]            // letter only at the 3rd position
    [InlineData("11HI")]          // two different letters
    [InlineData("11HHH")]         // tripled letter
    [InlineData("25FF(+7q15)")]   // q keys
    [InlineData("25F(+12)(+1)")]  // one key only
    [InlineData("25F(+12)3")]     // key must be last
    [InlineData("11H(A)B")]       // only digits after brackets
    [InlineData("11H(A)(B)")]     // one bracket only
    public void Parse_Invalid_Null(string notation)
    {
        Assert.Null(IcoNotationSyntax.Parse(notation));
    }

    [Fact]
    public void Parts_Template_ReplacesValue()
    {
        IcoNotationParts parts = IcoNotationSyntax.Parse("11H(FOO)59")!;
        Assert.Equal("11H(FOO)59", parts.Base);
        Assert.Equal("11H(...)59", parts.Template);
        Assert.True(parts.HasBracketValue);
    }

    [Fact]
    public void GetKeyTemplate_NamedKey_Template()
    {
        string? t = IcoNotationSyntax.GetKeyTemplate("71(MAGDALENIAN)",
            out string? value);
        Assert.Equal("71(...)", t);
        Assert.Equal("MAGDALENIAN", value);

        Assert.Null(IcoNotationSyntax.GetKeyTemplate("71(...)", out _));
        Assert.Null(IcoNotationSyntax.GetKeyTemplate("71", out _));
    }

    [Theory]
    [InlineData("11HH", "11H")]
    [InlineData("11DD31", "11D31")]
    [InlineData("25FF23(LION)", "25F23(LION)")]
    [InlineData("11H", null)]
    [InlineData("83(BARON MUNCHAUSSEN)", null)]   // doubled in bracket only
    public void Undouble_Ok(string notation, string? expected)
    {
        Assert.Equal(expected, IcoNotationSyntax.Undouble(notation));
    }

    // examples from the official formatter tests (iconclass/code)
    [Theory]
    [InlineData("11H1", "11 H 1")]
    [InlineData("25F(+0)", "25 F (+0)")]
    [InlineData("25F1(+123)", "25 F 1 (+12 3)")]
    [InlineData("1", "1")]
    [InlineData("11", "11")]
    [InlineData("11H", "11 H")]
    [InlineData("11H(...)", "11 H (...)")]
    [InlineData("25FF", "25 FF")]
    [InlineData("11H(JOHN)(+12345)", "11 H (JOHN) (+12 34 5)")]
    [InlineData("7(+5)", "7 (+5)")]
    [InlineData("31AA25(+0)", "31 AA 25 (+0)")]
    [InlineData("11HH(AGNES)31(+31)", "11 HH (AGNES) 31 (+31)")]
    [InlineData("43C78611(+3111)", "43 C 78 61 1 (+31 11)")]
    [InlineData("61B2(...)2(+5)", "61 B 2 (...) 2 (+5)")]
    [InlineData("34(+91)", "34 (+91)")]
    [InlineData("83(BOCCACCIO, Decamerone)", "83 (BOCCACCIO, Decamerone)")]
    public void Format_Official_Ok(string notation, string expected)
    {
        Assert.Equal(expected, IcoNotationSyntax.Format(notation));
    }

    [Theory]
    [InlineData("25F23(LION)(+12)(+1)", "Only one key")]
    [InlineData("25FF(+7q15)", "q are not supported")]
    [InlineData("25F(+12)3", "key must be at the end")]
    [InlineData("11J", "letter J")]
    public void GetSyntaxError_Specific(string notation, string expected)
    {
        Assert.Contains(expected, IcoNotationSyntax.GetSyntaxError(notation));
    }

    [Fact]
    public void ParseBaseOfInvalid_MultipleKeys_Base()
    {
        IcoNotationParts? parts = IcoNotationSyntax.ParseBaseOfInvalid(
            "25F23(LION)(+12)(+1)");
        Assert.NotNull(parts);
        Assert.Equal("25F23(LION)", parts.Base);
    }

    [Fact]
    public void EscapeLike_Specials_Escaped()
    {
        Assert.Equal(@"50\%\_a\\b", IcoNotationSyntax.EscapeLike(@"50%_a\b"));
    }
}
