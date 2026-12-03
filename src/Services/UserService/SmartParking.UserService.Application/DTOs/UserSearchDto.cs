using System.ComponentModel.DataAnnotations;

namespace UserService.Application.DTOs;

public sealed class UserSearchDto
{
    [StringLength(200)] public string? Search { get; set; }
    [RegularExpression("^(driver|owner|operator|admin)$")] public string? Role { get; set; }
    [RegularExpression("^(active|locked|disabled|pendingVerification|pendingApproval|rejected)$")] public string? Status { get; set; }
    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 20;
}