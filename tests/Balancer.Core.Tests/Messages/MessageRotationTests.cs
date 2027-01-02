using Balancer.Core.Messages;

namespace Balancer.Core.Tests.Messages;

public class MessageRotationTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    [InlineData(10, 6)]
    public void A_message_rests_until_half_of_the_others_were_shown(int count, int distance)
    {
        Message[] messages = [.. Enumerable.Range(0, count).Select(i => new Message($"Reason {i}", ""))];
        List<Message> shown = [];
        Random random = new(1);
        for (int i = 0; i < 300; i++)
        {
            shown.Add(MessageRotation.Pick(messages, shown, random)!);
        }

        Assert.Equal(count, shown.Distinct().Count());
        Assert.All(Enumerable.Range(0, shown.Count - distance), i => Assert.Equal(distance, shown.Skip(i).Take(distance).Distinct().Count()));
    }

    [Fact]
    public void Only_messages_that_are_on_are_shown_and_counted()
    {
        Message first = new("First", ""), second = new("Second", "");
        Message off = new("Off", "", false), removed = new("Removed", "");

        Assert.Equal(second, MessageRotation.Pick([first, off, second], [first, off with { IsEnabled = true }, removed], new Random(1)));
        Assert.Null(MessageRotation.Pick([off], [], new Random(1)));
        Assert.Null(MessageRotation.Pick([], [first], new Random(1)));
    }
}
