using Balancer.Core.Messages;

namespace Balancer.Core.Tests.Messages;

public class MessageTests
{
    [Fact]
    public void A_message_has_two_lines_and_an_empty_line_after_it()
    {
        Assert.Equal(
            [new Message("Evenings are short.", "Cook something new."), new Message("Start now.", "Call a friend.")],
            Message.Parse("Evenings are short.\r\nCook something new.\r\n\r\nStart now.\r\nCall a friend."));
    }

    [Fact]
    public void Extra_lines_spaces_and_repetitions_are_skipped()
    {
        Assert.Equal(
            [new Message("One", "Two"), new Message("Only a reason", "")],
            Message.Parse("\uFEFF\n\n  One \n Two\nThree\n \n\nOne\nTwo\n\nOnly a reason\n"));
    }

    [Fact]
    public void Empty_text_has_no_messages() => Assert.Empty(Message.Parse(" \n\n"));
}
