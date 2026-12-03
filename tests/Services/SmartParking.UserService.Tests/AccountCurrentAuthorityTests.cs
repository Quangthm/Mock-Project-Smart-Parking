using SmartParking.UserService.Domain.Entities;

namespace SmartParking.UserService.Tests;

public sealed class AccountCurrentAuthorityTests
{
    [Theory]
    [InlineData(false, true, true, "CREATE_RESERVATION")]
    [InlineData(true, false, true, "CREATE_RESERVATION")]
    [InlineData(true, true, false, "CREATE_RESERVATION")]
    [InlineData(false, true, true, "SUBSCRIBE_MONTHLY_PASS")]
    [InlineData(true, false, true, "SUBSCRIBE_MONTHLY_PASS")]
    [InlineData(true, true, false, "SUBSCRIBE_MONTHLY_PASS")]
    public void CurrentAuthorityDeniesInactiveOrWrongRole(bool user, bool account, bool role, string operation) =>
        Assert.False(new CurrentAccountAuthority(user, account, role).Allows(operation));

    [Theory]
    [InlineData("CREATE_RESERVATION", true)]
    [InlineData("CANCEL_OWN_RESERVATION", true)]
    [InlineData("SUBSCRIBE_MONTHLY_PASS", true)]
    [InlineData("UNKNOWN_OPERATION", false)]
    public void AllowedOperationsFollowTheActiveDriverMembership(string operation, bool expected) =>
        Assert.Equal(expected, new CurrentAccountAuthority(true, true, true).Allows(operation));
}
