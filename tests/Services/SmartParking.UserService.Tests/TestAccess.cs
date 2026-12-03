using Microsoft.Extensions.Logging.Abstractions;
using UserService.Application.Authorization;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal static class TestAccess
{
    public static ICurrentAccessService Service(ICurrentAccessStore store, ICurrentActor actor, TimeProvider clock) =>
        new CurrentAccessService(store, actor, clock, NullLogger<CurrentAccessService>.Instance);
}