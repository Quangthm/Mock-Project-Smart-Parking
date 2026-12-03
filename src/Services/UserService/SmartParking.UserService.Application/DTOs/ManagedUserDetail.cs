namespace UserService.Application.DTOs;

public sealed record ManagedUserDetail(ManagedUserDto User, IReadOnlyList<UserLoginActivity> LoginActivity);