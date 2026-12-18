using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Settings;

public sealed class MailSettingsConfiguration : IEntityTypeConfiguration<MailSettings>
{
	public void Configure(EntityTypeBuilder<MailSettings> b)
	{
		b.ToTable("MailSettings");
		b.HasKey(x => x.Id);
		b.Property(x => x.Host).HasMaxLength(200);
		b.Property(x => x.User).HasMaxLength(200);
		b.Property(x => x.FromAddress).HasMaxLength(200);
		b.Property(x => x.FromName).HasMaxLength(200);
		b.Property(x => x.TenantId).HasMaxLength(100);
		b.Property(x => x.ClientId).HasMaxLength(100);
	}
}
