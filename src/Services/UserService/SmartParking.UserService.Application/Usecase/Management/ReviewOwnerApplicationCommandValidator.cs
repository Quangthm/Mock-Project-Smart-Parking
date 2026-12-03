using FluentValidation;

namespace UserService.Application.Usecase.Management;

public sealed class ReviewOwnerApplicationCommandValidator : AbstractValidator<ReviewOwnerApplicationCommand>
{
    public ReviewOwnerApplicationCommandValidator() =>
        RuleFor(q => q.Body).Custom((body, context) => ManagementBodyValidation.Validate(body, context));
}