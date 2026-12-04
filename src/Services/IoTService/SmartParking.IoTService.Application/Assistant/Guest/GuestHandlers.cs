using SmartParking.IoTService.Application.Assistant.Chat;
using MediatR;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using Microsoft.Extensions.Logging;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed class GuestHandlers(IAssistantManagementStore store, IPublicKnowledge corpus,
    ManagedDemoGenerator generator, IGuestAnswerFactory answers, GuestOptions options, AssistantStageMetrics? metrics = null,
    FaqPipelineOptions? faqPipeline = null, FaqLlmOptions? faqLlm = null, ILogger<FaqRequestTrace>? faqLog = null, DemoKnowledgeContainmentOptions? containment = null,
    IPublicParkingSearch? parkingSearch = null, ReadToolOptions? reads = null, TimeProvider? clock = null)
    : IRequestHandler<GetGuestStatus, GuestStatus>, IRequestHandler<GuestMessage, GuestReply>
{
    private string Pipeline => faqPipeline?.Pipeline == "llm" ? "llm" : "legacy";

    public async Task<GuestStatus> Handle(GetGuestStatus request, CancellationToken ct)
    {
        if (!options.ReleaseEnabled) return new(false, false, ["vi", "en"]);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(options.TimeoutMilliseconds);
        try
        {
            var state = await State(deadline.Token);
            return new(state.Enabled, state.Enabled && await corpus.ReadAsync(deadline.Token).WaitAsync(deadline.Token) is not null, ["vi", "en"]);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE"); }
    }

    public async Task<GuestReply> Handle(GuestMessage request, CancellationToken ct)
    {
        // An Operator with a verified token gets Operator navigation; guard and empty history stay as for Guest.
        if (request.Role != "operator") request = request with { Role = "guest" };
        var trace = new FaqRequestTrace(request.RequestId, Pipeline, request.Role);
        trace.SurfaceDeadline = TimeSpan.FromMilliseconds(options.TimeoutMilliseconds);
        GuestReply? delivered = null;
        string? error = null;
        try { return delivered = await Reply(request, trace, ct); }
        catch (GuestFailure failure) { error = failure.Code; throw; }
        catch (OperationCanceledException) { error = "REQUEST_CANCELLED"; throw; }
        catch { error = "INTERNAL_ERROR"; throw; }
        finally { trace.Write(faqLog, delivered, error); }
    }

    private async Task<GuestReply> Reply(GuestMessage request, FaqRequestTrace trace, CancellationToken ct)
    {
        if (request.RequestId == Guid.Empty || request.Locale is not ("vi" or "en" or "auto") ||
            string.IsNullOrWhiteSpace(request.Message) || request.Message.Trim().Length > 4000 ||
            request.Origin is not null && !request.Origin.Valid)
            throw new GuestFailure(400, "VALIDATION_FAILED");
        if (!options.ReleaseEnabled) throw new GuestFailure(503, "ASSISTANT_DISABLED");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(options.TimeoutMilliseconds);
        var token = deadline.Token;
        try
        {
            var state = await State(token);
            if (!state.Enabled) throw new GuestFailure(503, "ASSISTANT_DISABLED");
            var knowledge = await corpus.ReadAsync(token).WaitAsync(token) ?? throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE");
            var answerLocale = AnswerLanguage.Requested(request.Message!) ??
                (faqPipeline?.Pipeline == "llm" ? AnswerLanguage.DetectWritten(AnswerLanguage.Question(request.Message!)) : null) ??
                (request.Locale == "auto" ? AnswerLanguage.Detect(request.Message!) : request.Locale!);
            if (request.Role != "operator" && ParkingSearchParser.IsRequest(request.Message!))
            {
                var searchReply = await GuestParkingSearch.Answer(request, parkingSearch, reads, clock ?? TimeProvider.System, answerLocale == "en", token);
                var searchState = await State(token);
                if (!searchState.Enabled || searchState.Revision != state.Revision) throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE");
                return searchReply with { ReplyLocale = request.Locale == "auto" ? answerLocale : null };
            }
            var contained = DemoKnowledgeContainment.Reply(request.RequestId, request.Message!, answerLocale == "en", knowledge, containment);
            knowledge = DemoKnowledgeContainment.Apply(knowledge, containment);
            var reply = contained is not null
                ? contained with { ReplyLocale = request.Locale == "auto" ? answerLocale : null }
                : faqPipeline?.Pipeline == "llm"
                    ? await KnowledgeAnswer(request, knowledge, state, trace, token)
                    : await LegacyAnswer(request, knowledge, state, token, trace: trace);
            var current = await State(token);
            if (!current.Enabled) throw new GuestFailure(503, "ASSISTANT_DISABLED");
            if (current.Revision != state.Revision || (await corpus.ReadAsync(token).WaitAsync(token))?.Fingerprint != knowledge.Fingerprint)
                throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE");
            token.ThrowIfCancellationRequested();
            return reply;
        }
        catch (AssistantMaintenanceException) { throw new GuestFailure(503, "ASSISTANT_DISABLED"); }
        catch (ManagementUnavailableException) { throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE"); }
        catch (DemoGroundedUnavailableException ex)
        {
            throw ex.Failure switch
            {
                DemoGroundedFailure.Timeout => new GuestFailure(504, "REQUEST_TIMEOUT"),
                DemoGroundedFailure.InvalidResponse or DemoGroundedFailure.ResponseTooLarge => new GuestFailure(502, "INVALID_MODEL_OUTPUT"),
                _ => new GuestFailure(503, "DEPENDENCY_UNAVAILABLE")
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new GuestFailure(504, "REQUEST_TIMEOUT"); }
    }
    private async Task<GuestReply> KnowledgeAnswer(GuestMessage request, PublicKnowledge knowledge, ManagementState state,
        FaqRequestTrace trace, CancellationToken ct)
    {
        // SPARK-273 TJ: an explicit instruction, then the language the question itself is written in; the request
        // locale only when that cannot be told.
        var locale = AnswerLanguage.Requested(request.Message!) ??
            AnswerLanguage.DetectWritten(AnswerLanguage.Question(request.Message!)) ??
            (request.Locale == "auto" ? "vi" : request.Locale!);
        var en = locale == "en";
        var classification = KnowledgeChatGuard.Classify(request.Message!, "guest");
        var reply = classification switch
        {
            "sensitive" => KnowledgeChatPipeline.SensitiveReply(request.RequestId, en),
            "summary" => SummaryReply(request.RequestId, en),
            _ => await KnowledgeChatPipeline.AnswerAsync(request.RequestId, request.Message!, locale, request.Role, knowledge, [],
                ManagementRules.Candidates(state).Count > 0, answers, generator,
                (faqLlm ?? new()).Failover(options.TimeoutMilliseconds),
                token => LegacyAnswer(request, knowledge, state, token, knowledgeOnly: true, localeOverride: locale), metrics, ct,
                trace: trace,
                surfaceDeadline: trace.SurfaceDeadline - trace.Elapsed, containment: containment)
        };
        return request.Locale == "auto" && reply.ReplyLocale is null ? reply with { ReplyLocale = locale } : reply;
    }

    private static GuestReply SummaryReply(Guid requestId, bool en) => new(requestId, "system", "clarification", en
        ? "Guest chat does not keep a conversation history I can summarize. Sign in to start a conversation whose recent questions I can summarize."
        : "Chat khách không lưu lịch sử để mình tóm tắt. Bạn có thể đăng nhập và bắt đầu một hội thoại để mình tóm tắt các câu hỏi gần đây trong đó.",
        [], [], []);

    private async Task<GuestReply> LegacyAnswer(GuestMessage request, PublicKnowledge knowledge, ManagementState state,
        CancellationToken token, bool knowledgeOnly = false, FaqRequestTrace? trace = null, string? localeOverride = null)
    {
        var message = request.Message!;
        var answerLocale = localeOverride ?? AnswerLanguage.Requested(message) ??
            (request.Locale == "auto" ? AnswerLanguage.Detect(message) : request.Locale!);
        if (ProviderPrivacy.Unsafe(message)) return KnowledgeChatPipeline.SensitiveReply(request.RequestId, answerLocale == "en");
        if (KnowledgeChatPipeline.UnsupportedPlaceReply(request.RequestId, message, answerLocale == "en") is { } place) return place;
        GuestFaqPresentation? presentation;
        string intent;
        using (metrics?.Start("faq_retrieval"))
        {
            presentation = GuestFaqPresentation.Resolve(message, knowledge.Articles);
            // knowledgeOnly is the llm fallback, reached only after KnowledgeChatGuard returned null.
            intent = presentation?.Intent ?? GuestIntents.Resolve(message, knowledge.Articles, guestPolicyHelp: true,
                allowDigits: knowledgeOnly);
        }
        // The llm fallback answers in the language the llm path chose (SPARK-273 TJ).
        var locale = localeOverride ?? AnswerLanguage.Requested(message) ??
            (request.Locale == "auto" ? AnswerLanguage.Detect(presentation?.Question ?? message) : request.Locale!);
        var en = locale == "en";
        GuestReply reply;
        if (GuestIntents.LocalReply(intent, request.RequestId, en) is { } local)
            reply = local;
        else if (presentation is null && ConversationSummary.Matches(message))
            reply = SummaryReply(request.RequestId, en);
        else if (intent == "vehicle-navigation")
            reply = new(request.RequestId, "system", "answered", PublicQuestionPatterns.VehicleNavigationReply(en), [], [], []);
        else if (ReadRequestHandoff.Reply(request.RequestId, message, request.Role, en, knowledge) is { } handoff)
            reply = handoff;
        else if (intent is "private" or "dynamic" or "unknown" or "sensitive" or GuestIntents.ParkingTimeClarification or GuestIntents.LateArrival)
        {
            var content = intent switch
            {
                "private" when ReadTools.IsReservationRead(ReadTools.Normalize(message)) =>
                    BusinessDataHandoff.PersonalReservations(en).Content,
                "private" => en
                    ? "Use the account and workspace authorized for the record. Sign in if needed. This chat cannot read personal records or create a booking."
                    : "Hãy đăng nhập nếu cần, rồi mở màn hình chứa bản ghi bằng tài khoản được cấp quyền. Chat này không đọc dữ liệu cá nhân hoặc tạo đặt chỗ.",
                "dynamic" when PublicWorkflowQuestions.WantsParkingSearch(PublicWorkflowQuestions.NormalizeWording(message)) =>
                    en ? "I cannot verify live parking availability or prices in chat. Choose Find parking, sign in as a Driver and open Search Parking."
                       : "Mình chưa thể xác nhận chỗ trống hoặc giá trực tiếp. Để tìm chỗ, chọn Find parking, đăng nhập bằng tài khoản Driver rồi mở Search Parking.",
                "dynamic" => en ? "Live parking search, prices and availability are not connected to this assistant yet. I cannot confirm a lot, price or free space." : "Trợ lý chưa kết nối tra cứu bãi, giá và chỗ trống trực tiếp. Mình chưa thể xác nhận bãi, giá hoặc số chỗ còn trống.",
                "sensitive" => en ? "Please do not send personal details or secrets. Ask a general SmartPark question without those details." : "Vui lòng không gửi thông tin cá nhân hoặc mã bí mật. Hãy hỏi về SmartPark mà không kèm thông tin đó.",
                _ => GuestIntents.ParkingTimeGuidance(intent, en) ?? PublicFaqClarification.Ask(message, knowledge.Articles, en) ??
                    // knowledgeOnly is the llm fallback: a short role reply instead of the generic legacy text.
                    (knowledgeOnly ? KnowledgeChatFallback.Reply(message, request.Role, en) : en
                    ? "I do not have an approved source for that question. You can ask about SmartPark, vehicle types, booking guidance, payments or support."
                    : "Mình chưa có nguồn được duyệt cho câu hỏi này. Bạn có thể hỏi về SmartPark, loại xe, hướng dẫn đặt chỗ, thanh toán hoặc hỗ trợ.")
            };
            reply = new(request.RequestId, "system", intent == "private" ? "handoff" : "clarification", content, [], [], intent == "private" ? [new("login")] : []);
        }
        else
        {
            var articleId = GuestIntents.ArticleId(intent);
            var article = knowledge.Articles.SingleOrDefault(a => a.Id == articleId);
            if (article is null) throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE");
            var adapter = answers.Create(knowledge, article, locale, presentation?.ProviderInstruction(en));
            var canonicalQuestion = GuestIntents.CanonicalQuestion(intent);
            var question = presentation?.BookingExample == true
                ? "Vì sao tài xế cần kiểm tra loại xe, thời gian và thông tin bãi trước khi đặt chỗ?"
                : canonicalQuestion ?? (en ? article.TitleEn : article.TitleVi);
            var screenedQuestion = presentation is null && canonicalQuestion is null
                ? PublicFaqQuestion.Screen(AnswerLanguage.Question(message), article) : null;
            var bookingExample = presentation?.BookingExample == true
                ? GuestBookingPreparationAnswer.FromPublishedArticle(article, en) : null;
            var answer = knowledgeOnly || GuestIntents.UsePublishedAnswer(intent, article, locale, includeMarked: presentation is null) ||
                ManagementRules.Candidates(state).Count == 0
                ? await adapter.KnowledgeAsync(question, token).WaitAsync(token)
                : await LegacyGenerate(question, new PublicFaqQuestion(trace?.Count(adapter) ?? adapter, screenedQuestion), trace, token);
            if (string.IsNullOrWhiteSpace(answer.Reply) || answer.Reply.Length > 8000 ||
                answer.Sources.Count > 1 || answer.Sources.Any(s => s.ArticleId != article.Id || s.Version != knowledge.Version))
                throw new GuestFailure(502, "INVALID_MODEL_OUTPUT");
            var source = new GuestSource(article.Id, knowledge.Version, article.SourceLocale ?? locale,
                en ? article.TitleEn : article.TitleVi, en ? article.En : article.Vi);
            if (bookingExample is not null && (answer.Mode == "knowledge" || answer.Sources.Count == 0 ||
                !GuestBookingPreparationAnswer.MatchesRequestedFormat(answer.Reply, en)))
                reply = new(request.RequestId, "knowledge", "answered", bookingExample, [source], [], []);
            else reply = answer.Sources.Count == 0
                ? new(request.RequestId, "system", "clarification", en ? "No supported answer is available." : "Chưa có câu trả lời đủ căn cứ.", [], [], [])
                : new(request.RequestId, answer.Mode == "knowledge" ? "knowledge" : "ai", "answered",
                    answer.Mode == "knowledge"
                        ? GuestFaqPresentation.FormatPublished(presentation, article, answer.Reply, en) ??
                            PublishedFaqPassages.Select(intent, article, en, question: message) ?? GuestIntents.KnowledgeContent(intent, answer.Reply, en)
                        : answer.Reply, [source], [], []);
        }
        return request.Locale == "auto" ? reply with { ReplyLocale = locale } : reply;
    }

    // Legacy provider answer; a knowledge reply after dispatched calls means every candidate failed.
    private async Task<GroundedReply> LegacyGenerate(string question, IManagedAnswerProvider adapter, FaqRequestTrace? trace,
        CancellationToken token)
    {
        var answer = await generator.GenerateAsync(question, adapter, token).WaitAsync(token);
        if (trace is not null && trace.ProviderCalls > 0 && answer.Mode == "knowledge")
            trace.FallbackReason = trace.LastProviderFailure ?? FaqRequestTrace.ProviderError;
        return answer;
    }

    private async Task<ManagementState> State(CancellationToken ct)
    {
        if (!store.IsConfigured) throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE");
        try { return await store.ReadAsync(ct).WaitAsync(ct); }
        catch (OperationCanceledException) { throw; }
        catch { throw new GuestFailure(503, "DEPENDENCY_UNAVAILABLE"); }
    }
}
