using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using SmartParking.IoTService.API;
using SmartParking.IoTService.API.Authentication;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

internal sealed class AuthenticatedChatCorpus : IPublicKnowledge
{
    public PublicKnowledge? Value=new GuestFaqTests.Corpus().Value;
    public bool Stall; public int Reads; public Func<int,Task>? Hook;
    public async Task<PublicKnowledge?> ReadAsync(CancellationToken ct)
    {var count=Interlocked.Increment(ref Reads);if(Hook is not null)await Hook(count);if(Stall)await new TaskCompletionSource().Task;return Value;}
}
