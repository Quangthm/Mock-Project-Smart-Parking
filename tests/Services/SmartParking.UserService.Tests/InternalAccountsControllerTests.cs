using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UserService.API.Controllers;
using UserService.API.Extensions;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Usecase.IdentityAccess.Queries;

namespace SmartParking.UserService.Tests;

public sealed class InternalAccountsControllerTests
{
    private sealed class FakeAccountIdentityReadRepository(AccountIdentitySnapshot? snapshot)
        : IAccountIdentityReadRepository
    {
        public Task<AccountIdentitySnapshot?> GetByAccountIdAsync(Guid accountId, CancellationToken ct) =>
            Task.FromResult(snapshot is not null && snapshot.AccountId == accountId ? snapshot : null);
    }

    [Fact]
    public async Task InternalAccountIdentity_EnforcesServiceKeyAndReturnsUserIdAndFullName()
    {
        var accountId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var snapshot = new AccountIdentitySnapshot(accountId, userId, "Nguyễn Văn A", "DRIVER", "ACTIVE");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Services:Key"] = "isolated-user-service-tests-key-20261012"
        });
        builder.Services.AddControllers().AddApplicationPart(typeof(InternalAccountsController).Assembly);
        builder.Services.AddApiErrorResponses();
        builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(GetAccountIdentityQuery).Assembly));
        builder.Services.AddScoped<VehicleBindingKeyFilter>();
        builder.Services.AddSingleton<IAccountIdentityReadRepository>(new FakeAccountIdentityReadRepository(snapshot));

        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();

        using var client = app.GetTestClient();

        // Missing key -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/internal/accounts/{accountId}/identity")).StatusCode);

        // Wrong key -> 401
        client.DefaultRequestHeaders.Add("X-Service-Key", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/internal/accounts/{accountId}/identity")).StatusCode);

        // Valid key, unknown account -> 404
        client.DefaultRequestHeaders.Remove("X-Service-Key");
        client.DefaultRequestHeaders.Add("X-Service-Key", "isolated-user-service-tests-key-20261012");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/internal/accounts/{Guid.NewGuid()}/identity")).StatusCode);

        // Valid key, existing account -> 200 with userId & fullName
        var response = await client.GetAsync($"/internal/accounts/{accountId}/identity");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("success").GetBoolean());
        var data = body.GetProperty("data");
        Assert.Equal(accountId, data.GetProperty("accountId").GetGuid());
        Assert.Equal(userId, data.GetProperty("userId").GetGuid());
        Assert.Equal("Nguyễn Văn A", data.GetProperty("fullName").GetString());
        Assert.Equal("DRIVER", data.GetProperty("roleCode").GetString());
    }
}
