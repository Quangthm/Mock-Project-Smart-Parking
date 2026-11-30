using FluentValidation;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed class ReissueOperatorInvitationValidator : AbstractValidator<ReissueOperatorInvitationCommand>
{
    public ReissueOperatorInvitationValidator()
    {
        RuleFor(request => request.Actor).NotEmpty();
        RuleFor(request => request.OperatorId).NotEmpty();
    }
}