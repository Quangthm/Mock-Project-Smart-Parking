using FluentValidation;

namespace UserService.Application.Usecase.Management;

public sealed class SetManagedAccountStatusCommandValidator : AbstractValidator<SetManagedAccountStatusCommand>
{
    public SetManagedAccountStatusCommandValidator()
    {
        RuleFor(q => q.Body).Custom((body, context) => ManagementBodyValidation.Validate(body, context));
        RuleFor(q => q.Body.Reason).Must(reason => !string.IsNullOrWhiteSpace(reason))
            .WithMessage("Reason is required.");
    }
}