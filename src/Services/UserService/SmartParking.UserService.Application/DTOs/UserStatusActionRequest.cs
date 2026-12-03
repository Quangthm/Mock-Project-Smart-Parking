using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace UserService.Application.DTOs;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UserStatusActionRequest
{
    [Required, RegularExpression("^(LOCK_USER|UNLOCK_USER|DISABLE_USER|RE_ENABLE_USER)$")]
    public string Action { get; set; } = "";

    [Required, StringLength(500, MinimumLength = 1)]
    public string Reason { get; set; } = "";

    [StringLength(128)]
    public string? IdempotencyKey { get; set; }
}