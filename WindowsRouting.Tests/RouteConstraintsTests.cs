using System.Globalization;
using Shouldly;
using WindowsRouting.SourceGenerators.Routing;

namespace WindowsRouting.Tests;

public class RouteConstraintsTests
{
    #region Template parsing

    [Theory]
    [InlineData("{id}", "id", false, "")]
    [InlineData("{id?}", "id", true, "")]
    [InlineData("{id:int}", "id", false, "int")]
    [InlineData("{id:int?}", "id", true, "int")]
    [InlineData("{id:min(1):max(10)}", "id", false, "min(1)|max(10)")]
    [InlineData("{code:length(2,4)?}", "code", true, "length(2,4)")]
    //A regex may contain parentheses: its arguments end at a ')' followed by ':', or '?' or nothing at the end
    [InlineData("{code:regex(^(a|b)+$)}", "code", false, "regex(^(a|b)+$)")]
    [InlineData("{code:regex(^(a)?b$)}", "code", false, "regex(^(a)?b$)")]
    [InlineData("{code:regex(^(a):alpha}", "code", false, "regex(^(a)|alpha")]
    //Doubled braces are unescaped
    [InlineData("{code:regex(^[0-9]{{3}}$)}", "code", false, "regex(^[0-9]{3}$)")]
    [InlineData("{code:regex(^[0-9]{3}$)}", "code", false, "regex(^[0-9]{3}$)")]
    public void ParsesParameters(string text, string name, bool optional, string constraints)
    {
        RouteModelBuilder.TryParseParameter(text, out var actualName, out var actualOptional, out var actualConstraints)
            .ShouldBeTrue();
        actualName.ShouldBe(name);
        actualOptional.ShouldBe(optional);
        string.Join("|", actualConstraints.Select(c => c.Arguments == null ? c.Name : $"{c.Name}({c.Arguments})"))
            .ShouldBe(constraints);
    }

    [Theory]
    [InlineData("id")]
    [InlineData("{}")]
    [InlineData("{id")]
    [InlineData("{:int}")]
    [InlineData("{id:}")]
    [InlineData("{id?:int}")]
    [InlineData("{id:int(}")]
    [InlineData("{id:int)}")]
    [InlineData("{id=5}")]
    [InlineData("{*rest}")]
    [InlineData("{id}x")]
    public void RejectsInvalidParameters(string text)
    {
        RouteModelBuilder.TryParseParameter(text, out _, out _, out _).ShouldBeFalse();
    }

    #endregion

    #region Runtime checks, as ASP.NET Core's constraints

    [Theory]
    [InlineData("5", true)]
    [InlineData("-5", true)]
    [InlineData("2147483648", false)]
    [InlineData("1,000", false)]
    [InlineData("1.5", false)]
    [InlineData("abc", false)]
    public void Int(string value, bool expected) => RouteConstraints.Int(value).ShouldBe(expected);

    [Theory]
    [InlineData("1.5", true)]
    [InlineData("1,000.5", true)]
    [InlineData("1e3", false)]
    public void Decimal(string value, bool expected) => RouteConstraints.Decimal(value).ShouldBe(expected);

    [Theory]
    [InlineData("1e3", true)]
    [InlineData("1,000.5", true)]
    [InlineData("abc", false)]
    public void Double(string value, bool expected)
    {
        RouteConstraints.Double(value).ShouldBe(expected);
        RouteConstraints.Float(value).ShouldBe(expected);
    }

    [Fact]
    public void NumbersIgnoreCurrentCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            RouteConstraints.Decimal("1.5").ShouldBeTrue();
            RouteConstraints.Double("1,5").ShouldBeTrue(); //1,5 with ',' as the thousands separator: 15
            RouteConstraints.DateTime("2026-12-11").ShouldBeTrue();
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData("abc", true)]
    [InlineData("ABC", true)]
    [InlineData("", true)]
    [InlineData("ab1", false)]
    [InlineData("é", false)]
    public void Alpha(string value, bool expected) => RouteConstraints.Alpha(value).ShouldBe(expected);

    [Fact]
    public void Lengths()
    {
        RouteConstraints.MinLength("ab", 2).ShouldBeTrue();
        RouteConstraints.MinLength("a", 2).ShouldBeFalse();
        RouteConstraints.MaxLength("ab", 2).ShouldBeTrue();
        RouteConstraints.MaxLength("abc", 2).ShouldBeFalse();
        RouteConstraints.Length("ab", 2).ShouldBeTrue();
        RouteConstraints.Length("abc", 2).ShouldBeFalse();
        RouteConstraints.Length("abc", 2, 4).ShouldBeTrue();
        RouteConstraints.Length("abcde", 2, 4).ShouldBeFalse();
    }

    [Fact]
    public void Ranges()
    {
        RouteConstraints.Min("5", 5).ShouldBeTrue();
        RouteConstraints.Min("4", 5).ShouldBeFalse();
        RouteConstraints.Min("abc", 5).ShouldBeFalse();
        RouteConstraints.Max("5", 5).ShouldBeTrue();
        RouteConstraints.Max("6", 5).ShouldBeFalse();
        RouteConstraints.Range("5", 1, 10).ShouldBeTrue();
        RouteConstraints.Range("11", 1, 10).ShouldBeFalse();
        RouteConstraints.Range("9999999999", 1, 99999999999).ShouldBeTrue();
    }

    [Fact]
    public void Regex()
    {
        RouteConstraints.Regex("ABC", "^[a-z]{3}$").ShouldBeTrue(); //Ignores case
        RouteConstraints.Regex("abcd", "^[a-z]{3}$").ShouldBeFalse();
        RouteConstraints.Regex("xabcx", "[a-z]{3}").ShouldBeTrue(); //Not anchored
    }

    [Theory]
    [InlineData("a.txt", true)]
    [InlineData(".hidden", true)]
    [InlineData("a.", false)]
    [InlineData("a..", false)]
    [InlineData("a", false)]
    public void File(string value, bool expected)
    {
        RouteConstraints.File(value).ShouldBe(expected);
        RouteConstraints.NonFile(value).ShouldBe(!expected);
    }

    [Fact]
    public void Others()
    {
        RouteConstraints.Bool("TRUE").ShouldBeTrue();
        RouteConstraints.Bool("1").ShouldBeFalse();
        RouteConstraints.Guid("0f8fad5b-d9cb-469f-a165-70867728950e").ShouldBeTrue();
        RouteConstraints.Guid("abc").ShouldBeFalse();
        RouteConstraints.Long("9999999999").ShouldBeTrue();
        RouteConstraints.Required("").ShouldBeFalse();
        RouteConstraints.Required("a").ShouldBeTrue();
    }

    #endregion
}
