using System.Diagnostics;
using System.Net;
using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Persistence;

namespace SmartParking.IoTService.Tests;

[Collection("Assistant PostgreSQL fixture")]
internal sealed record PendingChat(Guid Account, Guid User, Guid Conversation, Guid Message);
