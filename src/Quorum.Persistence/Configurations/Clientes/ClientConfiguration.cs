using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Clientes;

namespace Quorum.Persistence.Configurations.Clientes;

public sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
	public void Configure(EntityTypeBuilder<Client> b)
	{
		b.ToTable("Clients");
		b.HasKey(x => x.Id);
		b.Property(x => x.Name).HasMaxLength(200).IsRequired();
		b.Property(x => x.TaxId).HasMaxLength(20);
		b.Property(x => x.Industry).HasMaxLength(100);
		b.HasIndex(x => x.Name).IsUnique();
	}
}
