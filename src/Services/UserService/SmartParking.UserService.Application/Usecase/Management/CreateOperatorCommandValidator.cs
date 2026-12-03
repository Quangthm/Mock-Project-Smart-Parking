using FluentValidation;

namespace UserService.Application.Usecase.Management;

public sealed class CreateOperatorCommandValidator : AbstractValidator<CreateOperatorCommand>
{
    public CreateOperatorCommandValidator() =>
        RuleFor(q => q.Body).Custom((body, context) => ManagementBodyValidation.Validate(body, context));
}