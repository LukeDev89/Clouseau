using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
	public void Configure(EntityTypeBuilder<Role> b)
	{
		b.ToTable("Roles");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(100).IsRequired();
		b.Property(x => x.Description).HasMaxLength(500);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
