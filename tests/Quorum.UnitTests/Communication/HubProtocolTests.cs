using System.Text;
using Quorum.Contracts.Communication;

namespace Quorum.UnitTests.Communication;

public class HubProtocolTests
{
	[Fact]
	public void Records_are_split_by_the_separator_keeping_the_incomplete_one()
	{
		var buffer = new StringBuilder("{}\u001e{\"type\":6}\u001e{\"type\":1");
		var records = HubProtocol.TakeRecords(buffer);
		Assert.Equal(["{}", "{\"type\":6}"], records);
		Assert.Equal("{\"type\":1", buffer.ToString());
	}

	[Fact]
	public void An_invocation_is_parsed_with_its_arguments()
	{
		var id = Guid.NewGuid();
		var message = HubProtocol.Parse($"{{\"type\":1,\"target\":\"postCreated\",\"arguments\":[{{\"channelId\":\"{id}\",\"postId\":null}}]}}");
		Assert.Equal(HubProtocol.InvocationType, message.Type);
		Assert.Equal(RealtimeHub.PostCreated, message.Target);
		Assert.Equal(id, HubProtocol.Argument<WallEvent>(message)!.ChannelId);
	}

	[Fact]
	public void A_rejected_handshake_carries_the_error()
	{
		var message = HubProtocol.Parse("{\"error\":\"Requested protocol 'x' is not available.\"}");
		Assert.Equal(0, message.Type);
		Assert.NotNull(message.Error);
	}

	[Fact]
	public void Client_messages_end_with_the_separator()
	{
		var id = Guid.Parse("01a27c5f-5b87-7b5e-8b92-d772fa8c7a15");
		Assert.Equal("{\"type\":1,\"target\":\"JoinChannel\",\"arguments\":[\"01a27c5f-5b87-7b5e-8b92-d772fa8c7a15\"]}\u001e", HubProtocol.Invocation(RealtimeHub.JoinChannel, id));
		Assert.EndsWith("\u001e", HubProtocol.Handshake);
		Assert.Equal("{\"type\":6}\u001e", HubProtocol.Ping);
	}
}
