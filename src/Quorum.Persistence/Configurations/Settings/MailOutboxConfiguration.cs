using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Settings;

public sealed class MailOutboxConfiguration : IEntityTypeConfiguration<MailOutbox>
{
	public void Configure(EntityTypeBuilder<MailOutbox> b)
	{
		b.ToTable("MailOutboxes");
		b.HasKey(x => x.Id);
		b.Property(x => x.To).HasMaxLength(500).IsRequired();
		b.Property(x => x.Subject).HasMaxLength(300).IsRequired();
		b.Property(x => x.HtmlBody).IsRequired();
		b.Property(x => x.LastError).HasMaxLength(2000);
		b.Property(x => x.Category).HasMaxLength(100);
		b.HasIndex(x => new { x.Status, x.NextAttemptAt });
		b.HasMany(x => x.Attachments).WithOne().HasForeignKey(x => x.MailOutboxId).OnDelete(DeleteBehavior.Cascade);
	}
}

public sealed class MailOutboxAttachmentConfiguration : IEntityTypeConfiguration<MailOutboxAttachment>
{
	public void Configure(EntityTypeBuilder<MailOutboxAttachment> b)
	{
		b.ToTable("MailOutboxAttachments");
		b.HasKey(x => x.Id);
		b.Property(x => x.FileName).HasMaxLength(260).IsRequired();
		b.Property(x => x.ContentType).HasMaxLength(150).IsRequired();
		b.Property(x => x.Content).IsRequired();
	}
}
