using SmartParking.IoTService.Application.Assistant.Management;
namespace SmartParking.IoTService.Tests;

internal sealed class AssistantPostgresDiagnostics : IProviderDiagnostics
    {
        public int Calls;
        public Task<ProviderModel[]> DiscoverAsync(string provider, string secret, CancellationToken ct) =>
            throw new InvalidOperationException("No discovery expected in the acceptance test.");
        public Task TestAsync(string provider, string model, string secret, CancellationToken ct)
        {
            Assert.Equal("synthetic-local-openai-key", secret);
            Calls++;
            return Task.CompletedTask;
        }
    }
