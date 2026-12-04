using System.Diagnostics;
using System.Net;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Persistence;

namespace SmartParking.IoTService.Tests;

[Collection("Assistant PostgreSQL fixture")]
public sealed class InterruptedChatWorkerFactAttribute : FactAttribute
{
    public InterruptedChatWorkerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(AuthenticatedChatTests.CrashDirectoryVariable) is null)
            Skip = "Child process for the disposable PostgreSQL crash test.";
    }
}
