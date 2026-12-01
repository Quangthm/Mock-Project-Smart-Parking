using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartParking.IoTService.Application.Assistant;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Persistence;

namespace SmartParking.IoTService.API.Http;

public static class ChatHosting
{
    public static void AddChat(this WebApplicationBuilder builder)
    {
        builder.AddReadTools();
        builder.Services.TryAddSingleton(new ChatOptions(builder.Configuration.GetValue<bool>("Assistant:Chat:ReleaseEnabled")));
        builder.Services.TryAddSingleton<IChatStore, AssistantChatStore>();
        builder.Services.TryAddSingleton<IChatCursors, ChatCursors>();
        builder.Services.TryAddSingleton<ChatReadiness>();
        builder.Services.AddScoped<ChatBudget>();
        builder.Services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ChatDeadlineBehavior<,>));
        builder.Services.TryAddSingleton<ChatExecution>();
        builder.Services.TryAddSingleton<IChatExecution>(sp => sp.GetRequiredService<ChatExecution>());
        builder.Services.AddHostedService(sp => sp.GetRequiredService<ChatExecution>());
    }
    private static async Task<T> Body<T>(HttpContext ctx, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(ctx.RequestServices.GetRequiredService<ChatBudget>().Remaining);
        ct = timeout.Token;
        if (ctx.Request.QueryString.HasValue) throw new ChatFailure(400, "VALIDATION_FAILED");
        if (!ctx.Request.HasJsonContentType() || !Microsoft.Net.Http.Headers.MediaTypeHeaderValue.TryParse(ctx.Request.ContentType, out var media) ||
            media.Charset.HasValue && !string.Equals(media.Charset.Value.Trim('"'), "utf-8", StringComparison.OrdinalIgnoreCase)) throw new ChatFailure(415, "UNSUPPORTED_MEDIA_TYPE");
        using var bytes = new MemoryStream(); var buffer = new byte[4096]; int count;
        while ((count = await ctx.Request.Body.ReadAsync(buffer, ct)) > 0)
        { if (bytes.Length + count > 16384) throw new ChatFailure(413, "PAYLOAD_TOO_LARGE"); bytes.Write(buffer, 0, count); }
        try { return JsonSerializer.Deserialize<T>(bytes.ToArray(), new JsonSerializerOptions(JsonSerializerDefaults.Web) { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict }) ?? throw new ChatFailure(400, "VALIDATION_FAILED"); }
        catch (JsonException) { throw new ChatFailure(400, "VALIDATION_FAILED"); }
    }
    private static Guid Id(string value) => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : throw new ChatFailure(400, "VALIDATION_FAILED");
    private static IResult Result(HttpContext ctx, object data, int status = 200)
    {
        if (data is RequestResult request)
        {
            ctx.Response.Headers.Location = $"/api/assistant/conversations/{request.ConversationId}/requests/{request.ClientMessageId}";
            if (request.State == "running") ctx.Response.Headers.RetryAfter = "2";
        }
        return Results.Json(new SuccessEnvelope<object>(true, data, ctx.TraceIdentifier), statusCode: status);
    }
    public static void MapChat(this WebApplication app)
    {
        var group = app.MapGroup("/api/assistant").RequireAuthorization("AssistantChat").RequireRateLimiting("chat-read");
        group.AddEndpointFilter(async (context, next) =>
        {
            _ = context.HttpContext.RequestServices.GetRequiredService<ChatBudget>();
            try { return await next(context); }
            catch (OperationCanceledException) when (!context.HttpContext.RequestAborted.IsCancellationRequested)
            { throw new ChatFailure(504, "REQUEST_TIMEOUT"); }
        });
        group.MapGet("/capabilities", async (HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        { NoQuery(ctx); return Result(ctx, await mediator.Send(new GetAssistantCapabilitiesQuery(), ct)); });
        group.MapPost("/conversations", async (HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var input = await Body<CreateConversation>(ctx, ct);
            var result = await mediator.Send(input, ct);
            ctx.Response.Headers.Location = $"/api/assistant/conversations/{result.Conversation.Id}";
            return Result(ctx, result.Conversation, result.Created ? 201 : 200);
        });
        group.MapPost("/conversations/{id}/reset", async (string id, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var body = await Body<JsonElement>(ctx, ct);
            if (body.ValueKind != JsonValueKind.Object) throw new ChatFailure(400, "VALIDATION_FAILED");
            var reset = await mediator.Send(new ResetConversation(Id(id)), ct);
            return Result(ctx, new { reset });
        });
        group.MapGet("/conversations", (HttpContext ctx, IMediator mediator, CancellationToken ct) => Page(ctx, mediator, null, ct));
        group.MapGet("/conversations/deleted", (HttpContext ctx, IMediator mediator, CancellationToken ct) => Page(ctx, mediator, null, ct, trash: true));
        group.MapPost("/conversations/{id}/restore", async (string id, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var body = await Body<JsonElement>(ctx, ct);
            if (body.ValueKind != JsonValueKind.Object) throw new ChatFailure(400, "VALIDATION_FAILED");
            return Result(ctx, await mediator.Send(new RestoreConversation(Id(id)), ct));
        });
        group.MapGet("/conversations/{id}", async (string id, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        { NoQuery(ctx); return Result(ctx, await mediator.Send(new ReadChat(Id(id)), ct)); });
        group.MapGet("/conversations/{id}/messages", (string id, HttpContext ctx, IMediator mediator, CancellationToken ct) => Page(ctx, mediator, Id(id), ct));
        group.MapPost("/conversations/{id}/messages", async (string id, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var input = await Body<ChatMessageInput>(ctx, ct);
            var result = await mediator.Send(new SendChat(Id(id), input.ClientMessageId, input.ExpectedRevision, input.Message, input.Origin), ct);
            return Result(ctx, result, result.State == "running" ? 202 : 200);
        });
        group.MapGet("/conversations/{id}/requests/{key}", async (string id, string key, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        { NoQuery(ctx); return Result(ctx, await mediator.Send(new ReadChat(Id(id), Id(key)), ct)); });
        group.MapPost("/conversations/{id}/requests/{key}/cancel", async (string id, string key, HttpContext ctx, IMediator mediator, CancellationToken ct) =>
        {
            var body = await Body<JsonElement>(ctx, ct);
            if (body.ValueKind != JsonValueKind.Object) throw new ChatFailure(400, "VALIDATION_FAILED");
            return Result(ctx, await mediator.Send(new ReadChat(Id(id), Id(key), true), ct));
        });
    }
    private static void NoQuery(HttpContext ctx) { if (ctx.Request.QueryString.HasValue) throw new ChatFailure(400, "VALIDATION_FAILED"); }
    private static async Task<IResult> Page(HttpContext ctx, IMediator mediator, Guid? id, CancellationToken ct, bool trash = false)
    {
        if (ctx.Request.Query.Any(x => x.Key is not ("limit" or "cursor") || x.Value.Count != 1 || string.IsNullOrEmpty(x.Value[0]))) throw new ChatFailure(400, "VALIDATION_FAILED");
        var limit = id is null ? 20 : 50;
        if (ctx.Request.Query.TryGetValue("limit", out var raw) && (!int.TryParse(raw, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out limit))) throw new ChatFailure(400, "VALIDATION_FAILED");
        return Result(ctx, await mediator.Send(new ListChat(id, limit, ctx.Request.Query.TryGetValue("cursor", out var cursor) ? cursor.ToString() : null, trash), ct));
    }
}
