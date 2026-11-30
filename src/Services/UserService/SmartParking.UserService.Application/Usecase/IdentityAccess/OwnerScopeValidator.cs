using FluentValidation;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed class OwnerScopeValidator : AbstractValidator<OwnerScopeQuery>
{
    public OwnerScopeValidator()
    {
        RuleFor(x => x.Actor).NotEmpty();
    }
}