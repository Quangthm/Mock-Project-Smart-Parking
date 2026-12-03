using FluentValidation;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Usecase.ReportedIssues;

public sealed class CreateReportedIssueCommandValidator : AbstractValidator<CreateReportedIssueCommand>
{
    public CreateReportedIssueCommandValidator()
    {
        RuleFor(x => x.RequesterId).NotEmpty();
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.SiteId).NotEmpty();
        RuleFor(x => x.Request.ReporterName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.Request.ReporterPhone)
            .NotEmpty()
            .MaximumLength(32)
            .Matches(@"^\+?[0-9\s().-]{7,32}$")
            .WithMessage("Phone number must contain 7 to 32 digits, spaces, or phone punctuation.");
        RuleFor(x => x.Request.IssueType)
            .NotEmpty()
            .Must(ReportedIssue.IsSupportedType)
            .WithMessage("Issue type must be LOST_VEHICLE_CARD, COMPLAINT, or OTHER.");
        RuleFor(x => x.Request.Description).NotEmpty().MinimumLength(5).MaximumLength(4000);
    }
}
