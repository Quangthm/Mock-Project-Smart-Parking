using FluentValidation;

namespace UserService.Application.Usecase.Management;

public sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator() =>
        RuleFor(q => q.Filter).Custom((body, context) => ManagementBodyValidation.Validate(body, context));
}