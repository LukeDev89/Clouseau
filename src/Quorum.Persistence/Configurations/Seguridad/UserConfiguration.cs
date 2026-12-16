using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;
using Quorum.Model.Seguridad;

namespace Quorum.Persistence.Configurations.Seguridad;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
	public void Configure(EntityTypeBuilder<User> b)
	{
		b.ToTable("Users");
		b.HasKey(x => x.Id);
		b.Property(x => x.UserName).HasMaxLength(100).IsRequired();
		b.Property(x => x.Email).HasMaxLength(200);
		b.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
		b.Property(x => x.PasswordHash).HasMaxLength(200).IsRequired();
		b.Property(x => x.PreferredCulture).HasMaxLength(10);
		b.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.UserName).IsUnique();
		b.HasIndex(x => x.PersonId).IsUnique();
		b.HasIndex(x => x.Email);
	}
}
