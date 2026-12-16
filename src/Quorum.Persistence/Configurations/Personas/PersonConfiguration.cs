using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Personas;
using Quorum.Model.Sistema;

namespace Quorum.Persistence.Configurations.Personas;

public sealed class PersonConfiguration : IEntityTypeConfiguration<Person>
{
	public void Configure(EntityTypeBuilder<Person> b)
	{
		b.ToTable("Persons");
		b.HasKey(x => x.Id);
		b.Property(x => x.FirstName).HasMaxLength(100).IsRequired();
		b.Property(x => x.LastName).HasMaxLength(100).IsRequired();
		b.Property(x => x.Email).HasMaxLength(200).IsRequired();
		b.Property(x => x.Phone).HasMaxLength(50);
		b.Property(x => x.DocumentNumber).HasMaxLength(30);
		b.Property(x => x.ExternalCompany).HasMaxLength(200);
		b.Property(x => x.Province).HasMaxLength(100);
		b.Property(x => x.Location).HasMaxLength(200);
		b.Property(x => x.WorkdayHours).HasPrecision(4, 2);
		b.HasOne(x => x.JobRole).WithMany().HasForeignKey(x => x.JobRoleId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Seniority).WithMany().HasForeignKey(x => x.SeniorityId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Manager).WithMany(p => p.DirectReports).HasForeignKey(x => x.ManagerId).OnDelete(DeleteBehavior.SetNull);
		b.HasOne(x => x.AvatarFile).WithMany().HasForeignKey(x => x.AvatarFileId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => x.Email);
		b.HasIndex(x => new { x.LastName, x.FirstName });
		b.Ignore(x => x.FullName);
	}
}
