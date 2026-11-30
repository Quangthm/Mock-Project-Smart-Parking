using SmartParking.UserService.Domain.Entities;

namespace SmartParking.UserService.Tests;

public sealed class AccountCurrentAuthorityTests
{
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void CurrentAuthorityDeniesInactiveOrWrongRole(bool user, bool account, bool role) =>
        Assert.False(new CurrentAccountAuthority(user, account, role).Allows("CREATE_RESERVATION"));

    [Theory]
    [InlineData("CREATE_RESERVATION", true)]
    [InlineData("CANCEL_OWN_RESERVATION", true)]
    [InlineData("UNKNOWN_OPERATION", false)]
    public void AllowedOperationsFollowTheActiveDriverMembership(string operation, bool expected) =>
        Assert.Equal(expected, new CurrentAccountAuthority(true, true, true).Allows(operation));
}