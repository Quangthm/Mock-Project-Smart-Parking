namespace UserService.Application.DTOs;

public sealed record ManagedUsersPage(IReadOnlyList<ManagedUserDto> Items, int Total, int Page, int PageSize);