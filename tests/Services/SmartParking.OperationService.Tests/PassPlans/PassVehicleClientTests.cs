using System.Net;
using System.Text;
using Microsoft.AspNetCore.Http;
using SmartParking.OperationService.Infrastructure.Passes;

namespace SmartParking.OperationService.Tests.PassPlans;

public sealed class PassVehicleClientTests
{
    [Fact]
    public async Task ListOwnVehicles_forwards_the_driver_bearer_to_UserService()
    {
        var vehicleId = Guid.NewGuid();
        var handler = new CapturingHandler(
            $$"""{"success":true,"data":[{"id":"{{vehicleId}}","canonicalPlate":"51A12345","vehicleType":"CAR"}]}""");
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://user-service/") };
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = "Bearer driver-token";
        var service = new PassVehicleClient(client, new HttpContextAccessor { HttpContext = context });

        var vehicles = await service.ListOwnVehiclesAsync(CancellationToken.None);

        var vehicle = Assert.Single(vehicles);
        Assert.Equal(vehicleId, vehicle.VehicleId);
        Assert.Equal("51A12345", vehicle.CanonicalPlate);
        Assert.Equal("GET", handler.Method);
        Assert.Equal("/api/vehicles", handler.Path);
        Assert.Equal("Bearer driver-token", handler.Authorization);
    }

    private sealed class CapturingHandler(string body) : HttpMessageHandler
    {
        public string? Method { get; private set; }
        public string? Path { get; private set; }
        public string? Authorization { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Method = request.Method.Method;
            Path = request.RequestUri?.AbsolutePath;
            Authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
