using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using SmartParking.IoTService.Application.Assistant.Knowledge;

namespace SmartParking.IoTService.Infrastructure.Assistant.Knowledge;

internal sealed class KnowledgeChatGenerator(IHttpClientFactory? clients, Histogram<double>? duration,
    string thinkingLevel = "LOW")
{
    private const int ResponseLimit = 128 * 1024;
    private static readonly HttpClient StandaloneClient = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2)
    }) { Timeout = Timeout.InfiniteTimeSpan };

    private static readonly JsonSerializerOptions ModelInputJson = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly JsonSerializerOptions GeminiWireJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };
    private static readonly string[] OutputFields = ["kind", "reply", "sourceIds"];
    private static readonly string[] Kinds = [KnowledgeChatKinds.Answer, KnowledgeChatKinds.Clarify,
        KnowledgeChatKinds.Handoff, KnowledgeChatKinds.Limit];
    private static readonly object OpenAiSchema = new
    {
        type = "object",
        additionalProperties = false,
        properties = SchemaProperties("string", "array"),
        required = OutputFields
    };
    private static readonly object GeminiSchema = new
    {
        type = "OBJECT",
        properties = SchemaProperties("STRING", "ARRAY"),
        required = OutputFields,
        propertyOrdering = OutputFields
    };
    private static readonly Regex HtmlMarkup = new(
        @"</?[a-zA-Z][^>]*>|<!--|<![a-zA-Z\[]|<\?", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public async Task<GroundedReply> GenerateAsync(KnowledgeChatRequest request, string provider, string model,
        string secret, CancellationToken ct)
    {
        // Final transport boundary, including direct adapters, retry and repair.
        if (!ProviderPrivacy.CanSendQuestion(request.Question) ||
            request.Revision is not null && (ProviderPrivacy.Unsafe(request.Revision.PreviousReply) || ProviderPrivacy.Unsafe(request.Revision.Problem)) ||
            request.ComputedFacts?.Any(ProviderPrivacy.Unsafe) == true)
            throw new DemoGroundedUnavailableException(DemoGroundedFailure.InvalidResponse);
        request = request with { History = [] };
        var started = duration?.Enabled == true ? Stopwatch.GetTimestamp() : 0L;
        var outcome = "failed";
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            ct.ThrowIfCancellationRequested();
            if (provider is not ("openai" or "gemini") || !DemoKnowledgeCorpus.Identifier(model) ||
                string.IsNullOrWhiteSpace(secret) || secret.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) ||
                string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 4000)
                throw new DemoGroundedUnavailableException(DemoGroundedFailure.Configuration);

            using var ownedClient = clients?.CreateClient(ProviderTransport.ClientName);
            using var outgoing = CreateRequest(request, provider, model, secret, thinkingLevel);
            using var response = await (ownedClient ?? StandaloneClient)
                .SendAsync(outgoing, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
                throw new DemoGroundedUnavailableException(DemoGroundedFailure.ProviderRejected, (int)response.StatusCode);

            using var body = await ReadResponseAsync(response.Content, deadline.Token);
            var reply = ParseReply(body, request.Articles, provider, model);
            deadline.Token.ThrowIfCancellationRequested();
            outcome = "completed";
            return reply;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = "cancelled";
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new DemoGroundedUnavailableException(DemoGroundedFailure.Timeout);
        }
        catch (Exception error) when (error is HttpRequestException or IOException)
        {
            throw new DemoGroundedUnavailableException(DemoGroundedFailure.Network);
        }
        finally
        {
            if (started != 0)
                duration!.Record(Stopwatch.GetElapsedTime(started).TotalSeconds,
                    new KeyValuePair<string, object?>("smartpark.assistant.outcome", outcome));
        }
    }

    private static object SchemaProperties(string stringType, string arrayType) => new
    {
        kind = new { type = stringType, @enum = Kinds },
        reply = new { type = stringType },
        sourceIds = new { type = arrayType, items = new { type = stringType } }
    };

    private static HttpRequestMessage CreateRequest(KnowledgeChatRequest request, string provider, string model, string secret,
        string thinkingLevel)
    {
        var input = JsonSerializer.Serialize(new
        {
            question = request.Question,
            answerLanguage = request.AnswerLanguage,
            role = request.Role,
            navigation = request.Navigation,
            history = request.History.Select(turn => new { question = turn.Question, answer = turn.Answer }),
            // Present only when the question states a cancellation lead time; omitted otherwise.
            computedFacts = request.ComputedFacts is { Count: > 0 } facts ? facts : null,
            sources = request.Articles.Select(article => new { id = article.ArticleId, title = article.Title, content = article.Excerpt }),
            // Present only on the single rewrite request; omitted otherwise so the first request is unchanged.
            revisionRequest = request.Revision is null ? null : new
            {
                instruction = request.Revision.Problem + " Return a new JSON reply for the same question.",
                rejectedReply = request.Revision.PreviousReply
            }
        }, ModelInputJson);

        if (provider == "openai")
        {
            var outgoing = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");
            outgoing.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
            outgoing.Content = JsonContent.Create(new
            {
                model, instructions = request.Instructions, input, store = false, stream = false, max_output_tokens = 2048,
                text = new { format = new { type = "json_schema", name = "smartpark_knowledge_chat", strict = true, schema = OpenAiSchema } }
            });
            return outgoing;
        }

        var gemini = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent");
        gemini.Headers.Add("x-goog-api-key", secret);
        gemini.Content = JsonContent.Create(new
        {
            systemInstruction = new { parts = new[] { new { text = request.Instructions } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = input } } } },
            generationConfig = new
            {
                temperature = 0,
                maxOutputTokens = 2048,
                thinkingConfig = model.StartsWith("gemini-3", StringComparison.Ordinal)
                    ? new { thinkingLevel, includeThoughts = false } : null,
                responseMimeType = "application/json",
                responseSchema = GeminiSchema
            }
        }, options: GeminiWireJson);
        return gemini;
    }

    private static async Task<MemoryStream> ReadResponseAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength > ResponseLimit)
            throw new DemoGroundedUnavailableException(DemoGroundedFailure.ResponseTooLarge);

        await using var stream = await content.ReadAsStreamAsync(ct);
        var body = new MemoryStream();
        try
        {
            var buffer = new byte[4096];
            while (true)
            {
                var count = await stream.ReadAsync(buffer, ct);
                if (count == 0) return body;
                if (body.Length + count > ResponseLimit)
                    throw new DemoGroundedUnavailableException(DemoGroundedFailure.ResponseTooLarge);
                body.Write(buffer, 0, count);
            }
        }
        catch
        {
            body.Dispose();
            throw;
        }
    }

    private static GroundedReply ParseReply(MemoryStream body, IReadOnlyList<GroundedSource> articles, string provider, string model)
    {
        try
        {
            using var envelope = JsonDocument.Parse(body.GetBuffer().AsMemory(0, (int)body.Length),
                new JsonDocumentOptions { MaxDepth = 32, AllowDuplicateProperties = false });
            var output = provider == "openai" ? ExtractOpenAi(envelope.RootElement) : ExtractGemini(envelope.RootElement);
            using var answer = JsonDocument.Parse(output, new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
            var root = answer.RootElement;
            if (root.EnumerateObject().Count() != OutputFields.Length) throw new JsonException();
            var kind = root.GetProperty("kind").GetString();
            var reply = root.GetProperty("reply").GetString();
            var ids = root.GetProperty("sourceIds");
            if (!KnowledgeChatKinds.IsValid(kind) || string.IsNullOrWhiteSpace(reply) || reply.Length > 8000 ||
                reply.Contains("```", StringComparison.Ordinal) || reply.Contains("~~~", StringComparison.Ordinal) ||
                HtmlMarkup.IsMatch(reply) || ids.GetArrayLength() > 3)
                throw new JsonException();
            // An uncited answer is kept; the pipeline delivers it as navigation-only handoff guidance.

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var sources = new List<GroundedSource>(ids.GetArrayLength());
            foreach (var item in ids.EnumerateArray())
            {
                var id = item.GetString();
                var article = id is null ? null : articles.FirstOrDefault(article => article.ArticleId == id);
                if (article is null || !seen.Add(article.ArticleId)) throw new JsonException();
                sources.Add(article);
            }

            return new GroundedReply(reply, sources.ToArray(), provider, model, "provider", kind);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            throw new DemoGroundedUnavailableException(DemoGroundedFailure.InvalidResponse);
        }
    }

    private static string ExtractOpenAi(JsonElement root)
    {
        if (root.GetProperty("status").GetString() != "completed") throw new JsonException();
        string? output = null;
        foreach (var item in root.GetProperty("output").EnumerateArray())
        {
            var type = item.GetProperty("type").GetString();
            if (type == "reasoning") continue;
            if (type != "message" || item.GetProperty("role").GetString() != "assistant") throw new JsonException();
            foreach (var part in item.GetProperty("content").EnumerateArray())
            {
                if (output is not null || part.GetProperty("type").GetString() != "output_text") throw new JsonException();
                output = part.GetProperty("text").GetString() ?? throw new JsonException();
            }
        }
        return output ?? throw new JsonException();
    }

    private static string ExtractGemini(JsonElement root)
    {
        if (root.TryGetProperty("promptFeedback", out var feedback) && feedback.TryGetProperty("blockReason", out _))
            throw new JsonException();

        var candidates = root.GetProperty("candidates");
        if (candidates.GetArrayLength() != 1 || candidates[0].GetProperty("finishReason").GetString() != "STOP")
            throw new JsonException();
        var content = candidates[0].GetProperty("content");
        if (content.GetProperty("role").GetString() != "model") throw new JsonException();
        var output = new StringBuilder();
        foreach (var part in content.GetProperty("parts").EnumerateArray())
        {
            if (part.EnumerateObject().Any(property => property.Name is not ("text" or "thought" or "thoughtSignature")))
                throw new JsonException();
            if (part.TryGetProperty("thought", out var thought) && thought.GetBoolean()) continue;
            output.Append(part.GetProperty("text").GetString() ?? throw new JsonException());
        }
        return output.ToString();
    }
}
