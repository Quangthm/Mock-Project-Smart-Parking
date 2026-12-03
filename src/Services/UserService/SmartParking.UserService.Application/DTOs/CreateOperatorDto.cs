using System.ComponentModel.DataAnnotations;
using UserService.Application.Common.Validation;

namespace UserService.Application.DTOs;

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed class CreateOperatorDto : IValidatableObject
{
    [Required, StringLength(255)] public string FullName { get; set; } = "";
    [Required, AccountEmail, StringLength(255)] public string Email { get; set; } = "";
    [Required] public Guid[] SiteIds { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SiteIds == null || SiteIds.Length is < 1 or > 100 || SiteIds.Any(id => id == Guid.Empty)
            || SiteIds.Distinct().Count() != SiteIds.Length)
            yield return new("Select 1-100 distinct parking site IDs.", [nameof(SiteIds)]);
    }
}