using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using SmartParking.OperationService.API;
using SmartParking.OperationService.Application.Discovery;
using SmartParking.OperationService.Domain;

namespace SmartParking.UserService.Tests;

internal sealed class SearchTestClock : TimeProvider
{
    private DateTimeOffset fixedTime = DateTimeOffset.Parse("2031-01-01T00:00:00Z");
    public bool UseSystemTime;
    public DateTimeOffset Now { get => UseSystemTime ? DateTimeOffset.UtcNow : fixedTime; set => fixedTime = value; }
    public override DateTimeOffset GetUtcNow() => Now;
}
