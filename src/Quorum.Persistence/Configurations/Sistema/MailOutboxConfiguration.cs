using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Sistema;

namespace Quorum.Persistence.Configurations.Sistema;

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
	}
}
