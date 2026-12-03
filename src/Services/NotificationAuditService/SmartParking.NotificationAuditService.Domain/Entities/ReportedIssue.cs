using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Domain.Entities;

public sealed class ReportedIssue
{
    public const string TypeLostVehicleCard = "LOST_VEHICLE_CARD";
    public const string TypeComplaint = "COMPLAINT";
    public const string TypeOther = "OTHER";
    public const string StatusOpen = "OPEN";
    public const string StatusResolved = "RESOLVED";

    public static readonly string[] SupportedTypes = [TypeLostVehicleCard, TypeComplaint, TypeOther];

    private ReportedIssue() { }

    public Guid Id { get; private set; }
    public Guid RequesterId { get; private set; }
    public Guid SiteId { get; private set; }
    public string ReporterName { get; private set; } = string.Empty;
    public string ReporterPhone { get; private set; } = string.Empty;
    public string IssueType { get; private set; } = TypeOther;
    public string Description { get; private set; } = string.Empty;
    public string Status { get; private set; } = StatusOpen;
    public Guid? ResolvedById { get; private set; }
    public string? ResolvedByName { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ResolvedAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public static ReportedIssue Create(
        Guid id,
        Guid requesterId,
        Guid siteId,
        string reporterName,
        string reporterPhone,
        string issueType,
        string description,
        DateTimeOffset now)
    {
        if (id == Guid.Empty || requesterId == Guid.Empty || siteId == Guid.Empty)
            throw new NotificationDomainException("Report, requester, and site identifiers are required.");
        if (string.IsNullOrWhiteSpace(reporterName) || reporterName.Trim().Length > 255)
            throw new NotificationDomainException("Reporter name must contain 1 to 255 characters.");
        if (string.IsNullOrWhiteSpace(reporterPhone) || reporterPhone.Trim().Length > 32)
            throw new NotificationDomainException("Reporter phone must contain 1 to 32 characters.");
        if (!IsSupportedType(issueType))
            throw new NotificationDomainException("Issue type is unsupported.");
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 4000)
            throw new NotificationDomainException("Description must contain 1 to 4000 characters.");

        return new ReportedIssue
        {
            Id = id,
            RequesterId = requesterId,
            SiteId = siteId,
            ReporterName = reporterName.Trim(),
            ReporterPhone = reporterPhone.Trim(),
            IssueType = issueType.Trim().ToUpperInvariant(),
            Description = description.Trim(),
            Status = StatusOpen,
            CreatedAt = now
        };
    }

    public void Resolve(Guid staffId, string staffName, DateTimeOffset now)
    {
        if (staffId == Guid.Empty)
            throw new NotificationDomainException("Resolving staff identifier is required.");
        if (string.IsNullOrWhiteSpace(staffName) || staffName.Trim().Length > 255)
            throw new NotificationDomainException("Resolving staff name is required.");
        if (Status != StatusOpen)
            throw new NotificationConflictException("ISSUE_ALREADY_RESOLVED", "This reported issue has already been resolved.");

        Status = StatusResolved;
        ResolvedById = staffId;
        ResolvedByName = staffName.Trim();
        ResolvedAt = now;
    }

    public void HideFromRequester(Guid requesterId, DateTimeOffset now)
    {
        if (requesterId != RequesterId)
            throw new NotificationForbiddenException("You do not have permission to delete this report.");
        DeletedAt ??= now;
    }

    public static bool IsSupportedType(string? issueType) =>
        !string.IsNullOrWhiteSpace(issueType) &&
        SupportedTypes.Contains(issueType.Trim().ToUpperInvariant(), StringComparer.Ordinal);
}
