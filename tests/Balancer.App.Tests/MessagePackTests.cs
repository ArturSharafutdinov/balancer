using Balancer.App.Localization;
using Balancer.App.Messages;
using Balancer.Core.Messages;

namespace Balancer.App.Tests;

public class MessagePackTests
{
    [Theory]
    [InlineData(MessageSet.OutsideSchedule)]
    [InlineData(MessageSet.LimitReached)]
    [InlineData(MessageSet.EndOfSession)]
    public void EverySet_HasCompleteMessagesInEveryLanguage(MessageSet set)
    {
        int[] counts = [.. Language.All.Select(language =>
        {
            IReadOnlyList<Message> messages = MessagePack.Load(set, language);
            Assert.All(messages, message => Assert.NotEmpty(message.Activity));
            return messages.Count;
        })];

        Assert.True(counts[0] >= 4);
        Assert.Single(counts.Distinct());
    }

    [Fact]
    public void Pick_ReturnsMessageFromSet()
    {
        Assert.Contains(MessagePack.Pick(MessageSet.LimitReached, Language.English, new Random(1)), MessagePack.Load(MessageSet.LimitReached, Language.English));
    }
}
