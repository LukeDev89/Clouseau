using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Sistema;

namespace Quorum.Persistence.Configurations.Sistema;

public sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
	public void Configure(EntityTypeBuilder<SystemSetting> b)
	{
		b.ToTable("SystemSettings");
		b.HasKey(x => x.Id);
		b.Property(x => x.Key).HasMaxLength(100).IsRequired();
		b.HasIndex(x => x.Key).IsUnique();
	}
}
