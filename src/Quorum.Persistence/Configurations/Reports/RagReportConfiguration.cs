using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Quorum.Model.Communication;
using Quorum.Model.Projects;
using Quorum.Model.Reports;
using Quorum.Model.Security;

namespace Quorum.Persistence.Configurations.Reports;

public sealed class RagReportConfiguration : IEntityTypeConfiguration<RagReport>
{
	public void Configure(EntityTypeBuilder<RagReport> b)
	{
		b.ToTable("RagReports");
		b.HasKey(x => x.Id);
		b.Property(x => x.OverrideReason).HasMaxLength(2000);
		b.HasOne(x => x.Project).WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.AuthorUser).WithMany().HasForeignKey(x => x.AuthorUserId).OnDelete(DeleteBehavior.Restrict);
		b.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.SetNull);
		b.HasIndex(x => new { x.ProjectId, x.WeekStart }).IsUnique();
	}
}
