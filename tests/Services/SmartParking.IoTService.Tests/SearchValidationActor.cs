using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Infrastructure.Assistant;

namespace SmartParking.IoTService.Tests;

internal sealed class SearchValidationActor : ICurrentActor
{
    public CurrentActor Actor { get; } = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "driver", SearchOwnerValidationTests.Now.AddHours(1));
}
