using Balancer.Core.Steam;

namespace Balancer.Core.Tests.Steam;

public sealed class VdfNodeTests
{
    [Fact]
    public void Parse_ReadsNestedSections()
    {
        const string text = """
            "AppState"
            {
                "appid"		"1643320"
                "UserConfig"
                {
                    "language"		"english"
                }
                "StateFlags"		"4"
            }
            """;

        VdfNode root = VdfNode.Parse(text);

        Assert.Equal(string.Empty, root.Key);
        Assert.Null(root.Value);
        VdfNode state = Assert.Single(root.Children);
        Assert.Equal("AppState", state.Key);
        Assert.Null(state.Value);
        Assert.Equal(["appid", "UserConfig", "StateFlags"], state.Children.Select(child => child.Key));
        Assert.Equal("1643320", state["appid"]?.Value);
        Assert.Empty(state["appid"]!.Children);
        Assert.Equal("english", state["UserConfig"]?["language"]?.Value);
    }

    [Fact]
    public void Indexer_IgnoresCaseAndReturnsNullForMissingKey()
    {
        VdfNode root = VdfNode.Parse("\"AppID\" \"10\"");

        Assert.Equal("10", root["appid"]?.Value);
        Assert.Null(root["name"]);
    }

    [Fact]
    public void Parse_KeepsDuplicateKeysAndIndexerReturnsFirst()
    {
        VdfNode root = VdfNode.Parse("key first KEY second");

        Assert.Equal(["first", "second"], root.Children.Select(child => child.Value));
        Assert.Equal("first", root["key"]?.Value);
    }

    [Theory]
    [InlineData("""key value""", "value")]
    [InlineData("""key "value" """, "value")]
    [InlineData("""key"value" """, "value")]
    [InlineData("""key "" """, "")]
    [InlineData("""key "a // b { } [$X]" """, "a // b { } [$X]")]
    [InlineData("""key http://example.com""", "http://example.com")]
    [InlineData("""key [value]""", "[value]")]
    public void Parse_ReadsQuotedAndUnquotedValues(string text, string expected)
    {
        Assert.Equal(expected, Assert.Single(VdfNode.Parse(text).Children).Value);
    }

    [Theory]
    [InlineData("""key "D:\\Games\\new" """, @"D:\Games\new")]
    [InlineData("""key "say \"hi\"" """, "say \"hi\"")]
    [InlineData("""key "a\nb\tc" """, "a\nb\tc")]
    [InlineData("""key "D:\Games" """, @"D:\Games")]
    [InlineData("""key D:\new""", @"D:\new")]
    public void Parse_HandlesEscapes(string text, string expected)
    {
        Assert.Equal(expected, VdfNode.Parse(text)["key"]?.Value);
    }

    [Fact]
    public void Parse_IgnoresCommentsAndConditions()
    {
        const string text = """
            // header
            "section" [$WIN32] // about the section
            {
                "a" "1" [$WIN32||$OSX] // about the value
                // "hidden" "value"
                "b" "2" [!$X360]
            }
            "c" "3" // no line break at the end
            """;

        VdfNode root = VdfNode.Parse(text);

        Assert.Equal(["section", "c"], root.Children.Select(child => child.Key));
        Assert.Equal(["1", "2"], root["section"]!.Children.Select(child => child.Value));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\uFEFF")]
    [InlineData(" \r\n\t// nothing here")]
    public void Parse_ReturnsEmptyRootWhenThereAreNoKeys(string text)
    {
        Assert.Empty(VdfNode.Parse(text).Children);
    }

    [Fact]
    public void Parse_IgnoresByteOrderMark()
    {
        Assert.Equal("value", VdfNode.Parse("\uFEFFkey value")["key"]?.Value);
    }

    [Theory]
    [InlineData("a 1\n}", 2)]
    [InlineData("a 1\r\n\r\n{ }", 3)]
    [InlineData("a\n{\nb 1\n", 4)]
    [InlineData("a 1\nb", 2)]
    [InlineData("a\n{\nb\n}", 3)]
    [InlineData("a 1\nb \"open\n\n", 2)]
    [InlineData("a \"two\nlines\"\n}", 3)]
    [InlineData("// comment\na 1 [$WIN32\n", 2)]
    public void Parse_ReportsLineOfMalformedInput(string text, int line)
    {
        FormatException exception = Assert.Throws<FormatException>(() => VdfNode.Parse(text));

        Assert.Contains($"(line {line})", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_LimitsNesting()
    {
        static string Nest(int depth) =>
            string.Concat(Enumerable.Repeat("a{", depth)) + new string('}', depth);

        Assert.Single(VdfNode.Parse(Nest(64)).Children);
        Assert.Throws<FormatException>(() => VdfNode.Parse(Nest(65)));
        Assert.Throws<FormatException>(() => VdfNode.Parse(Nest(100_000)));
    }
}
