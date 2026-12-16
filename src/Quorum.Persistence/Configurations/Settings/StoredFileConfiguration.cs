using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Settings;

namespace Quorum.Persistence.Configurations.Settings;

public sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
	public void Configure(EntityTypeBuilder<StoredFile> b)
	{
		b.ToTable("StoredFiles");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(260).IsRequired();
		b.Property(x => x.ContentType).HasMaxLength(200).IsRequired();
		b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
		b.Property(x => x.Path).HasMaxLength(500);
		b.HasIndex(x => x.Sha256);
	}
}
