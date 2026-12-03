using FluentValidation;

namespace UserService.Application.Usecase.Management;

public sealed class SetManagedUserStatusCommandValidator : AbstractValidator<SetManagedUserStatusCommand>
{
    public SetManagedUserStatusCommandValidator()
    {
        RuleFor(q => q.Body).Custom((body, context) => ManagementBodyValidation.Validate(body, context));
        RuleFor(q => q.Body.Reason).Must(reason => !string.IsNullOrWhiteSpace(reason))
            .WithMessage("Reason is required.");
    }
}