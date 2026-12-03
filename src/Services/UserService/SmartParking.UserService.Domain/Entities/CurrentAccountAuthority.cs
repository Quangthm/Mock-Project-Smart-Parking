namespace SmartParking.UserService.Domain.Entities;

public sealed record CurrentAccountAuthority(bool UserActive, bool AccountActive, bool DriverRoleExists)
{
    public bool Allows(string operation) => UserActive && AccountActive && DriverRoleExists &&
        operation is "CREATE_RESERVATION" or "CANCEL_OWN_RESERVATION" or "SUBSCRIBE_MONTHLY_PASS";
}
