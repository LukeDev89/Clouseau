using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
	public void Configure(EntityTypeBuilder<AuditLog> b)
	{
		b.ToTable("AuditLogs");
		b.HasKey(x => x.Id);
		b.Property(x => x.UserName).HasMaxLength(100);
		b.Property(x => x.Action).HasMaxLength(100).IsRequired();
		b.Property(x => x.EntityType).HasMaxLength(100);
		b.Property(x => x.EntityId).HasMaxLength(100);
		b.Property(x => x.Data).HasColumnType("jsonb");
		b.Property(x => x.IpAddress).HasMaxLength(64);
		b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.At);
		b.HasIndex(x => x.Action);
		b.HasIndex(x => new { x.EntityType, x.EntityId });
	}
}
