using FluentValidation;
using UserService.Application.Common.Validation;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed class CreateOperatorValidator : AbstractValidator<CreateOperatorCommand>
{
    public CreateOperatorValidator()
    {
        RuleFor(x => x.Actor).NotEmpty();
        RuleFor(x => x.Body).NotNull();
        When(x => x.Body is not null, () =>
        {
            RuleFor(x => x.Body.FullName).NotEmpty().MaximumLength(255);
            RuleFor(x => x.Body.Email).NotEmpty().MaximumLength(255).Must(SignInContact.IsValidEmail);
            RuleFor(x => x.Body.SiteIds).Must(ids => ids is { Length: > 0 and <= 100 } &&
                ids.All(id => id != Guid.Empty) && ids.Distinct().Count() == ids.Length);
        });
    }
}