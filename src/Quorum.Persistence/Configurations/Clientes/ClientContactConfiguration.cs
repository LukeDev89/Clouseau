using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Clientes;

namespace Quorum.Persistence.Configurations.Clientes;

public sealed class ClientContactConfiguration : IEntityTypeConfiguration<ClientContact>
{
	public void Configure(EntityTypeBuilder<ClientContact> b)
	{
		b.ToTable("ClientContacts");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.Email).HasMaxLength(200);
		b.Property(x => x.Phone).HasMaxLength(50);
		b.Property(x => x.Role).HasMaxLength(100);
		b.HasOne(x => x.Client).WithMany(p => p.Contacts).HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.Cascade);
	}
}
