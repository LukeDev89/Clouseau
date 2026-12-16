using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.People;

namespace Quorum.Persistence.Configurations.People;

public sealed class PersonExternalAccountConfiguration : IEntityTypeConfiguration<PersonExternalAccount>
{
	public void Configure(EntityTypeBuilder<PersonExternalAccount> b)
	{
		b.ToTable("PersonExternalAccounts");
		b.HasKey(x => x.Id);
		b.Property(x => x.ExternalId).HasMaxLength(200).IsRequired();
		b.Property(x => x.DisplayName).HasMaxLength(200);
		b.Property(x => x.Email).HasMaxLength(200);
		b.HasOne(x => x.Person).WithMany(p => p.ExternalAccounts).HasForeignKey(x => x.PersonId).OnDelete(DeleteBehavior.Cascade);
		b.HasIndex(x => new { x.Provider, x.ExternalId }).IsUnique();
	}
}
