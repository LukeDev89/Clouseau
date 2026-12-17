using Microsoft.EntityFrameworkCore;
using Quorum.Model.Communication;

namespace Quorum.Persistence.Context;

public partial class QuorumDbContext
{
	public DbSet<Channel> Channels => Set<Channel>();
	public DbSet<Post> Posts => Set<Post>();
	public DbSet<PostAttachment> PostAttachments => Set<PostAttachment>();
	public DbSet<PostQuestion> PostQuestions => Set<PostQuestion>();
	public DbSet<PostFormResponse> PostFormResponses => Set<PostFormResponse>();
	public DbSet<PostFormAnswer> PostFormAnswers => Set<PostFormAnswer>();
	public DbSet<Comment> Comments => Set<Comment>();
	public DbSet<Reaction> Reactions => Set<Reaction>();
	public DbSet<Mention> Mentions => Set<Mention>();
	public DbSet<ChannelReadState> ChannelReadStates => Set<ChannelReadState>();
	public DbSet<NotificationDigestState> NotificationDigestStates => Set<NotificationDigestState>();
}
