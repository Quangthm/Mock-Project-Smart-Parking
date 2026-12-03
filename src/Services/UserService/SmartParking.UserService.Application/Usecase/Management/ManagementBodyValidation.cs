using FluentValidation;

namespace UserService.Application.Usecase.Management;

// Reuse the established DTO constraints through the Application validation pipeline.
internal static class ManagementBodyValidation
{
    public static void Validate<TRequest>(object? body, ValidationContext<TRequest> context)
    {
        if (body is null) { context.AddFailure("A request body is required."); return; }
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        System.ComponentModel.DataAnnotations.Validator.TryValidateObject(body,
            new System.ComponentModel.DataAnnotations.ValidationContext(body), results, true);
        foreach (var result in results)
            context.AddFailure(result.MemberNames.FirstOrDefault() ?? string.Empty, result.ErrorMessage ?? "Invalid value.");
    }
}