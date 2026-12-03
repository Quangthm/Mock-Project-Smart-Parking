using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Persistence.Configurations;

public sealed class ReportedIssueConfiguration : IEntityTypeConfiguration<ReportedIssue>
{
    public void Configure(EntityTypeBuilder<ReportedIssue> builder)
    {
        builder.ToTable("reported_issues", table =>
        {
            table.HasCheckConstraint(
                "ck_reported_issues_type",
                "issue_type IN ('LOST_VEHICLE_CARD', 'COMPLAINT', 'OTHER')");
            table.HasCheckConstraint(
                "ck_reported_issues_status",
                "status IN ('OPEN', 'RESOLVED')");
            table.HasCheckConstraint(
                "ck_reported_issues_resolution_state",
                "(status = 'OPEN' AND resolved_by_id IS NULL AND resolved_by_name IS NULL AND resolved_at IS NULL) OR " +
                "(status = 'RESOLVED' AND resolved_by_id IS NOT NULL AND resolved_by_name IS NOT NULL AND resolved_at IS NOT NULL)");
        });

        builder.HasKey(issue => issue.Id);
        builder.Property(issue => issue.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(issue => issue.RequesterId).HasColumnName("requester_id").IsRequired();
        builder.Property(issue => issue.SiteId).HasColumnName("site_id").IsRequired();
        builder.Property(issue => issue.ReporterName).HasColumnName("reporter_name").HasMaxLength(255).IsRequired();
        builder.Property(issue => issue.ReporterPhone).HasColumnName("reporter_phone").HasMaxLength(32).IsRequired();
        builder.Property(issue => issue.IssueType).HasColumnName("issue_type").HasMaxLength(32).IsRequired();
        builder.Property(issue => issue.Description).HasColumnName("description").IsRequired();
        builder.Property(issue => issue.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
        builder.Property(issue => issue.ResolvedById).HasColumnName("resolved_by_id");
        builder.Property(issue => issue.ResolvedByName).HasColumnName("resolved_by_name").HasMaxLength(255);
        builder.Property(issue => issue.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(issue => issue.ResolvedAt).HasColumnName("resolved_at");
        builder.Property(issue => issue.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(issue => new { issue.RequesterId, issue.CreatedAt })
            .HasDatabaseName("idx_reported_issues_requester_history")
            .HasFilter("deleted_at IS NULL");
        builder.HasIndex(issue => new { issue.SiteId, issue.Status, issue.CreatedAt })
            .HasDatabaseName("idx_reported_issues_site_status_created");
    }
}
