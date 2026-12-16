using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
	public void Configure(EntityTypeBuilder<UserRole> b)
	{
		b.ToTable("UserRoles");
		b.HasKey(x => x.Id);
		b.HasOne(x => x.User).WithMany(p => p.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
		b.HasOne(x => x.Role).WithMany(p => p.UserRoles).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.UserId, x.RoleId }).IsUnique();
	}
}
