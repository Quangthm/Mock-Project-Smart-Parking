using FluentValidation;

namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed class IssueSessionFineCommandValidator : AbstractValidator<IssueSessionFineCommand>
{
    public IssueSessionFineCommandValidator()
    {
        RuleFor(x => x.SiteId).NotEmpty();
        RuleFor(x => x.SessionId).NotEmpty();
        RuleFor(x => x.Request).NotNull();
        RuleFor(x => x.Request.FineCode).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Request.Reason).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Request.Amount).GreaterThan(0);
    }
}
