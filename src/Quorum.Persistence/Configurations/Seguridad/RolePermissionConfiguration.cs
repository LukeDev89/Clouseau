using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
	public void Configure(EntityTypeBuilder<RolePermission> b)
	{
		b.ToTable("RolePermissions");
		b.HasKey(x => x.Id);
		b.Property(x => x.Permission).HasMaxLength(100).IsRequired();
		b.HasOne(x => x.Role).WithMany(p => p.Permissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.RoleId, x.Permission }).IsUnique();
	}
}
