using Balancer.Core.Statistics;

namespace Balancer.Core.Tests.Statistics;

public class CsvTableTests
{
    [Fact]
    public void Cells_with_special_characters_are_quoted() => Assert.Equal(
        "Game;Minutes\r\n\"One; two\";1,5\r\n\"The \"\"best\"\"\";\r\n\"Two\nlines\";2\r\n",
        CsvTable.Format([["Game", "Minutes"], ["One; two", "1,5"], ["The \"best\"", ""], ["Two\nlines", "2"]], ";"));
}
