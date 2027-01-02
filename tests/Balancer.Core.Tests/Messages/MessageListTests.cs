using Balancer.Core.Messages;

namespace Balancer.Core.Tests.Messages;

public class MessageListTests
{
    private static readonly string s_long = new('a', Message.MaxLength + 1);

    [Fact]
    public void Exported_messages_are_read_back()
    {
        Message[] messages = [new("One", "Two"), new("Only a reason", ""), new("Three", "Four")];

        Assert.Equal(messages, Message.Parse(Message.Format(messages)));
        Assert.Equal("", Message.Format([]));
    }

    [Fact]
    public void Import_leaves_out_known_and_long_messages()
    {
        MessageImport import = MessageImport.Read($"Known\nTurned off\n\nNew\nOne\n\n{s_long}\n\nNew\n{s_long}\n\nNew\nTwo", [new Message("Known", "Turned off", false)]);

        Assert.Equal([new Message("New", "One"), new Message("New", "Two")], import.New);
        Assert.Equal(2, import.TooLong);
    }

    [Fact]
    public void A_message_needs_a_reason_and_short_lines()
    {
        Assert.True(new Message(s_long[1..], "").CanBeSaved());
        Assert.False(new Message(" ", "Activity").CanBeSaved());
        Assert.False(new Message(s_long, "").CanBeSaved());
        Assert.False(new Message("Reason", s_long).CanBeSaved());
        Assert.False(new Message("Reason", "Two\nlines").CanBeSaved());
        Assert.False(new Message("Reason", null!).CanBeSaved());
    }

    [Fact]
    public void A_list_from_another_process_is_checked()
    {
        MessageList list = new("en", MessageSet.LimitReached, [new Message("One", "Two", false)]);
        Assert.True(list.IsValid(out string? problem));
        Assert.Null(problem);
        Assert.True((list with { Messages = [] }).IsValid(out _));

        MessageList[] broken =
        [
            list with { Language = null! }, list with { Language = "" }, list with { Set = (MessageSet)7 }, list with { Messages = null! },
            list with { Messages = [null!] }, list with { Messages = [new Message("", "Two")] },
        ];
        Assert.All(broken, item =>
        {
            Assert.False(item.IsValid(out string? text));
            Assert.NotEmpty(text);
        });
    }
}
