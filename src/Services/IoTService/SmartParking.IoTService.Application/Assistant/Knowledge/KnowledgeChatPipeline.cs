using System.Diagnostics;
using System.Text.RegularExpressions;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Application.Assistant.Navigation;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

internal static class KnowledgeChatPipeline
{
    private static readonly Regex UnsafeClaim = new(
        @"\b(?:i (?:have )?|we (?:have )?)(?:already |successfully )?(?:cancel(?:l)?ed|refunded|looked up|checked|retrieved|processed your refund)\b|" +
        @"\b(?:your (?:booking|reservation) (?:has been|was|is) cancel(?:l)?ed|(?:your )?(?:refund(?: request)?|payment) (?:is (?:currently )?(?:being processed|processing|underway)|has been (?:processed|refunded)))\b|" +
        @"(?:^|(?<=[.!?\n])\s*)(?:da (?:huy|hoan tien|tra cuu)|refund processed)\b|" +
        @"\b(?:(?:toi|minh|tro ly|chung toi|he thong) da (?:huy|hoan|tra cuu|kiem tra)|da (?:huy|hoan tien|tra cuu)(?: giup| cho) (?:ban|anh|chi)|(?:lich dat(?: cho)?|dat cho|booking) cua ban da (?:duoc |bi )?huy|(?:tien(?: hoan)?|khoan hoan(?: tien)?|giao dich hoan tien)(?: cua ban)? dang (?:duoc |trong qua trinh )?xu ly)\b|" +
        // SPARK-273 TM: other write actions. A first-person subject with have/'ve/already/successfully (en) or "da" (vi)
        // before the action verb, or a passive status addressed to the user ("your reservation has been confirmed").
        // Self-reference ("updated my answer", "đổi sang tiếng Việt") and words that lose their marks ("mô tả" → "mo ta",
        // "đạt giới hạn" → "dat gioi han") stay open. The apostrophe may be straight or curly (’).
        @"\b(?:i|we)(?:['’]ve| have| already| successfully| just| now){1,3} (?:created|booked|reserved|opened|raised|changed|updated|confirmed|paid|submitted|renewed|deleted)\b(?! (?:my|our|this|the) (?:answer|reply|response|policy|policies|guide|faq|article)\b)|" +
        // SPARK-273 TM-c: simple past without have/already when an object follows ("i created your booking").
        @"\b(?:i|we) (?:created|booked|reserved|opened|raised|changed|updated|confirmed|paid|submitted|renewed|deleted) (?:your|the|a|an)\b(?! (?:answer|reply|response|policy|policies|guide|faq|article)\b)|" +
        @"\byour (?:booking|reservation|(?:support )?ticket|request|payment|(?:monthly |annual )?pass)(?: [^\s.!?]+){0,3} (?:has been|was|is now|is) (?:created|booked|reserved|confirmed|updated|changed|paid|submitted|renewed|deleted)\b(?! (?:once|after|when|only|if|until)\b)|" +
        @"\b(?:the )?(?:barrier|gate) (?:has been|was|is now) (?:opened|raised|open)\b|" +
        @"\b(?:toi|minh|tro ly|chung toi) (?:da|vua)(?: giup ban)? (?:tao|dat(?: cho)?(?! (?:gioi han|duoc|toi|den|muc))|mo(?! (?:ta|rong|dau))|doi(?! sang)|cap nhat(?! (?:cau tra loi|chinh sach|noi dung|huong dan))|xac nhan|thanh toan|gui (?:yeu cau|ve|don)|gia han|xoa)\b|" +
        @"\bhe thong (?:da|vua) (?:tao|dat|mo|doi|cap nhat|xac nhan|thanh toan|gia han|xoa)(?: [^\s.!?,]+){0,4} (?:cua|cho) ban\b|" +
        @"\b(?:lich dat(?: cho)?|dat cho|booking|ve(?: ho tro)?|yeu cau|goi (?:thang|nam)) cua ban da (?:duoc )?(?:tao|dat|xac nhan|cap nhat|doi|thanh toan|gui|gia han|xoa)\b|" +
        @"\b(?:thanh chan|cong) da (?:duoc )?(?:mo|nang)\b(?! (?:rong|ta|cua|luc|tu|khong)\b)",
        RegexOptions.CultureInvariant);
    // SPARK-273 TM-d: a lead that starts with a condition whose subject is the user (normalized text).
    private static readonly Regex UserCondition = new(
        @"\A(?:(?:if|once|when|after) you |(?:neu|khi|sau khi) ban )(?:da )?", RegexOptions.CultureInvariant);
    private static readonly Regex SignIn = new(
        @"(?:^|(?<=[.!?\n])\s*)(?:sign[ -]in|log[ -]?in|dang nhap)\b|" +
        @"\b(?<!not )(?<!khong )(?:please|must|need to|should|first|then|choose|select|hay|vui long|can|phai|chon) (?:sign[ -]in|log[ -]?in|dang nhap)\b",
        RegexOptions.CultureInvariant);

    internal static GuestReply SensitiveReply(Guid requestId, bool en) => new(requestId, "system", "clarification", en
        ? "Please do not send personal details or secrets. Ask a general SmartPark question without those details."
        : "Vui lòng không gửi thông tin cá nhân hoặc mã bí mật. Hãy hỏi về SmartPark mà không kèm thông tin đó.",
        [], [], []);

    // A rewrite is attempted only when this much of AiTimeout is left after the first reply.
    private static readonly TimeSpan MinimumRepairBudget = TimeSpan.FromSeconds(2);
    // Time kept for the settings check, the dispatch check and the legacy fallback after a rewrite.
    internal static GuestReply? UnsupportedPlaceReply(Guid requestId, string question, bool english) =>
        ParkingSearchParser.HasPlaceSearchIntent(question) && !ParkingSearchParser.IsRequest(question)
            ? new(requestId, "system", "clarification", english
                ? "For a live search, choose Enter a place and use the message box for your starting place. Specify car or motorcycle. Use a general question without a place name for FAQ guidance."
                : "Để tìm bãi trực tiếp, hãy chọn Nhập địa điểm rồi nhập điểm xuất phát vào ô chat. Cho biết loại xe ô tô hoặc xe máy. Nếu hỏi hướng dẫn chung, hãy hỏi lại không kèm tên địa điểm.", [], [], [])
            : null;

    private static readonly TimeSpan LegacyMargin = TimeSpan.FromSeconds(2);

    internal static async Task<GuestReply> AnswerAsync(Guid requestId, string question, string locale, string role,
        PublicKnowledge knowledge, IReadOnlyList<ContextTurn> turns, bool hasCandidates,
        IGuestAnswerFactory factory, ManagedDemoGenerator generator, ManagedFailoverOptions failover,
        Func<CancellationToken, Task<GuestReply>> legacyFallback,
        AssistantStageMetrics? metrics, CancellationToken ct, Func<CancellationToken, Task>? dispatch = null,
        FaqRequestTrace? trace = null, TimeSpan? surfaceDeadline = null, DemoKnowledgeContainmentOptions? containment = null)
    {
        trace ??= new(requestId, "llm", role);
        if (ProviderPrivacy.Unsafe(question)) return SensitiveReply(requestId, locale == "en");
        if (UnsupportedPlaceReply(requestId, question, locale == "en") is { } place) return place;
        question = SafeFaqFollowUp.Question(question, turns, locale == "en");
        if (KnowledgeChatLocalGuidance.Reply(requestId, question, role, locale == "en") is { } guidance) return guidance;
        if (ReadRequestHandoff.Reply(requestId, question, role, locale == "en", knowledge) is { } handoff) return handoff;
        if (DemoKnowledgeContainment.Reply(requestId, question, locale == "en", knowledge, containment) is { } contained) return contained;
        knowledge = DemoKnowledgeContainment.Apply(knowledge, containment);
        if (KnowledgeChatRefundReply.Reply(requestId, question, locale, knowledge) is { } refund) return refund;
        if (!hasCandidates)
        {
            trace.FallbackReason = FaqRequestTrace.NoCandidates;
            if (dispatch is not null) await dispatch(ct);
            return Unavailable(requestId, question, role, locale);
        }

        var articles = knowledge.Articles.Select(article => ToSource(article, knowledge.Version, locale)).ToArray();
        var published = articles.ToDictionary(article => article.ArticleId, StringComparer.Ordinal);
        // Q1 demo simplification: no application conversation history crosses the provider boundary.
        KnowledgeTurn[] history = [];
        // The refund tier for each stated cancellation lead time, read from the published tier table.
        var facts = KnowledgeChatPolicyFacts.Compute(question, null, locale, knowledge);
        // SPARK-273 TJ: "exactly at the deadline" rules beyond the refund tiers, when the published article states them.
        var boundaries = KnowledgeChatBoundaryFacts.Compute(question, locale, knowledge);
        var request = new KnowledgeChatRequest(question, locale, role, AssistantPromptResources.Instructions,
            AssistantPromptResources.Navigation(role), articles, history,
            ComputedFacts: facts.Count == 0 && boundaries.Count == 0 ? null
                : facts.Select(fact => fact.Text).Concat(boundaries).ToArray());

        // SPARK-273 TJ: when every candidate failed, cooled down or ran out of time, the generator asks for its
        // document fallback. The legacy retrieval is not run for that: the pipeline answers with the role fallback.
        var providerFellBack = false;

        // Returns the checked reply, or the reason it cannot be delivered and the label behind a screen rejection.
        async Task<(GroundedReply? Answer, string? Reason, string? Label)> Attempt(KnowledgeChatRequest chat,
            ManagedFailoverOptions policy)
        {
            var fellBack = false;
            var adapter = trace.Count(factory.CreateKnowledgeChat(chat, knowledge, _ =>
            {
                fellBack = providerFellBack = true;
                return Task.FromResult(new GroundedReply("", [], null, null, "knowledge"));
            }));
            if (dispatch is not null) adapter = new ChatDispatchGuard(adapter, dispatch);

            GroundedReply answer;
            var callsBefore = trace.ProviderCalls;
            try
            {
                answer = await generator.GenerateAsync(question, adapter, policy, ct).WaitAsync(ct);
            }
            catch (DemoGroundedUnavailableException error)
            {
                // Invalid structured output is terminal for the managed generator. Fall back locally here.
                ct.ThrowIfCancellationRequested();
                return (null, fellBack ? trace.LastProviderFailure ?? FaqRequestTrace.ProviderError : FaqRequestTrace.Failure(error), null);
            }

            // The generator gave up on the provider: every candidate failed, cooled down or ran out of time.
            if (fellBack)
            {
                if (trace.ProviderCalls == callsBefore) trace.NoteSkipped();
                return (null, trace.LastProviderFailure ?? FaqRequestTrace.ProviderError, null);
            }
            ct.ThrowIfCancellationRequested();
            if (KnowledgeChatKinds.IsValid(answer.Kind)) trace.Kind = answer.Kind!;
            if (answer.Mode != "provider" || !KnowledgeChatKinds.IsValid(answer.Kind) || string.IsNullOrWhiteSpace(answer.Reply) ||
                answer.Reply.Length > 8000 || answer.Sources.Count > 3 ||
                answer.Sources.Select(source => source.ArticleId).Distinct(StringComparer.Ordinal).Count() != answer.Sources.Count ||
                answer.Sources.Any(source => source.Version != knowledge.Version || !published.ContainsKey(source.ArticleId)))
                return (null, FaqRequestTrace.InvalidOutput, null);

            if (ProviderPrivacy.Unsafe(answer.Reply) || ClaimsAction(ReadTools.Normalize(answer.Reply)))
            {
                using var measurement = metrics?.Start("faq_llm_unsafe_reply");
                return (answer, FaqRequestTrace.UnsafeReply, null);
            }

            if (answer.Kind == KnowledgeChatKinds.Answer && answer.Sources.Count == 0 &&
                !AssistantPromptResources.NamesAllowedScreen(role, answer.Reply))
            {
                // Uncited content is accepted only as route guidance to a screen of this role.
                using var measurement = metrics?.Start("faq_llm_uncited_unrouted");
                return (answer, FaqRequestTrace.UncitedUnrouted, null);
            }

            if (AssistantPromptResources.WrongScreen(role, answer.Reply) is { } label)
            {
                // A screen of another role, or one the Navigation never documents. The metric carries no content.
                using var measurement = metrics?.Start("faq_llm_wrong_screen");
                return (answer, FaqRequestTrace.WrongScreen, label);
            }

            if (DriverMenuRedirect.Matches(role, answer.Reply))
            {
                using var measurement = metrics?.Start("faq_llm_wrong_screen");
                return (answer, FaqRequestTrace.DriverMenu, null);
            }

            // SPARK-273 TI (smoke R2-OPR06): Driver booking screens are in the Operator Navigation only for the
            // staff member's own parking. Operational work (a fee collected at the lot) must not go there. Checked before
            // other_role (TK review R1), whose rewrite would suggest the Driver account for that work.
            if (role == "operator" && OperatorDriverRoute(question, answer.Reply) is { } driverLabel)
            {
                using var measurement = metrics?.Start("faq_llm_wrong_screen");
                return (answer, FaqRequestTrace.DriverRoute, driverLabel);
            }

            // SPARK-273 TK Mục 1b: another role's screen named in this role's Navigation (Owner price screens for Admin,
            // Driver account screens) presented as the user's own, without naming that role or account.
            if (AssistantPromptResources.OtherRoleScreen(role, answer.Reply) is { } otherLabel)
            {
                using var measurement = metrics?.Start("faq_llm_other_role");
                return (answer, FaqRequestTrace.OtherRole, otherLabel);
            }

            if (KnowledgeChatPolicyFacts.Mismatch(answer.Reply, facts) is { } fact)
            {
                // A percentage for a stated lead time that differs from the computed tier. The label is our fact text.
                using var measurement = metrics?.Start("faq_llm_policy_mismatch");
                return (answer, FaqRequestTrace.PolicyMismatch, fact.Text);
            }

            // SPARK-273 TJ: a reply clearly written in the other language than answerLanguage (screen labels excluded).
            if (AnswerLanguage.WrittenInOther(answer.Reply, locale))
            {
                using var measurement = metrics?.Start("faq_llm_language");
                return (answer, FaqRequestTrace.Language, locale);
            }

            return (answer, null, null);
        }

        var clock = Stopwatch.StartNew();
        var (delivered, reason, rejectedLabel) = await Attempt(request, failover);
        // A reply rejected only for its language passed every content check; it is kept if the rewrite fails.
        var languageOnly = reason == FaqRequestTrace.Language ? delivered : null;

        // A screen, citation or refund-tier rejection gets one rewrite inside the same AI budget. A claimed action
        // (unsafe_reply) never does: it goes straight to the fallback.
        if (delivered is not null && reason is FaqRequestTrace.WrongScreen or FaqRequestTrace.DriverMenu or
                FaqRequestTrace.UncitedUnrouted or FaqRequestTrace.PolicyMismatch or FaqRequestTrace.DriverRoute or
                FaqRequestTrace.OtherRole or FaqRequestTrace.Language)
        {
            trace.RepairTrigger = reason;
            // The rewrite must also leave the legacy fallback its margin before the surface deadline that really
            // applies (Chat generation stops at GenerationMilliseconds, earlier than the failover total).
            var remaining = failover.AiTimeout - clock.Elapsed;
            if (surfaceDeadline is { } deadline && deadline - clock.Elapsed - LegacyMargin < remaining)
                remaining = deadline - clock.Elapsed - LegacyMargin;
            if (remaining < MinimumRepairBudget)
                trace.Repair = "skipped";
            else
            {
                using var measurement = metrics?.Start("faq_llm_repair");
                var repairPolicy = failover with
                {
                    MaximumAttempts = 1,
                    AiTimeout = remaining,
                    AttemptTimeout = remaining < failover.AttemptTimeout ? remaining : failover.AttemptTimeout,
                    // Keep the reserve the first call had for the legacy fallback after the AI budget.
                    TotalTimeout = remaining + (failover.TotalTimeout - failover.AiTimeout),
                    CoolOnTimeout = false
                };
                var revision = new KnowledgeChatRevision(delivered.Reply, RepairProblem(reason, rejectedLabel));
                // Stays recorded if the rewrite throws (maintenance, settings change) instead of returning.
                trace.Repair = "failed";
                trace.FallbackReason = reason;
                (delivered, reason, _) = await Attempt(request with { Revision = revision }, repairPolicy);
                trace.Repair = reason is null ? "accepted"
                    : reason is FaqRequestTrace.ProviderError or FaqRequestTrace.Timeout or FaqRequestTrace.InvalidOutput
                        ? "failed" : "rejected";
            }
        }

        // SPARK-273 TJ: a reply whose content passed every check is delivered even when its language stayed wrong.
        // Language trigger: the first reply is kept when there was no budget (Repair: skipped) or the rewrite was not
        // deliverable for any reason (Repair: kept). Another trigger whose rewrite fixed it but is in the wrong
        // language: that rewrite is delivered (Repair: accepted_language).
        if (languageOnly is not null && (reason is not null || delivered is null))
        {
            if (trace.Repair != "skipped") trace.Repair = "kept";
            (delivered, reason, providerFellBack) = (languageOnly, null, false);
        }
        else if (reason == FaqRequestTrace.Language && delivered is not null)
        {
            trace.Repair = "accepted_language";
            reason = null;
        }
        trace.FallbackReason = reason ?? (delivered is null ? FaqRequestTrace.InvalidOutput : FaqRequestTrace.None);
        if (reason is not null || delivered is null)
        {
            if (dispatch is not null && !providerFellBack) await dispatch(ct);
            // The provider could not answer: no legacy retrieval (its multi-intent or passage replies misled users).
            if (reason is FaqRequestTrace.ProviderError or FaqRequestTrace.Timeout || providerFellBack)
                return Unavailable(requestId, question, role, locale);
            var fallback = await legacyFallback(ct).WaitAsync(ct);
            // Guest legacy articles can be Vietnamese-only. Do not append that article to an
            // English answer after a rejected model reply; keep the same screen safety checks.
            if (role == "guest" && locale == "en" && fallback.Mode == "knowledge" &&
                fallback.Sources.Any(source => source.Locale != "en"))
                return new(requestId, "system", "handoff",
                    "The assistant could not answer this question in English. " +
                    (AssistantPromptResources.FallbackRoute(role, "cancel", true) is { } route &&
                        Regex.IsMatch(ReadTools.Normalize(question), @"\b(?:cancel|huy)\b")
                        ? route : "Sign in with your Driver account to review the relevant information in SmartPark."),
                    [], [], [new("login")]);
            return fallback;
        }

        var answer = delivered;
        var normalizedReply = ReadTools.Normalize(answer.Reply);
        var sources = answer.Sources.Select(source =>
        {
            var article = knowledge.Articles.First(article => article.Id == source.ArticleId);
            var selected = published[source.ArticleId];
            return new GuestSource(selected.ArticleId, selected.Version, UsesEnglish(article, locale) ? "en" : "vi",
                selected.Title, selected.Excerpt);
        }).ToArray();
        var outcome = answer.Kind switch
        {
            // An uncited answer is navigation guidance only (no Knowledge article backs it), so it is a handoff.
            KnowledgeChatKinds.Answer when sources.Length == 0 => "handoff",
            KnowledgeChatKinds.Answer => "answered",
            KnowledgeChatKinds.Handoff => "handoff",
            _ => "clarification"
        };
        GuestAction[] actions = role == "guest" && outcome == "handoff" && SignIn.IsMatch(normalizedReply)
            ? [new("login")] : [];
        return new GuestReply(requestId, "ai", outcome, answer.Reply, sources, [], actions);
    }

    // SPARK-273 TJ: the reply when the provider is unavailable on the llm path: the role fallback of TH and a busy note.
    private static GuestReply Unavailable(Guid requestId, string question, string role, string locale) =>
        new(requestId, "system", "clarification", KnowledgeChatFallback.Unavailable(question, role, locale == "en"), [], [], []);

    // Short feedback for the single rewrite. The label comes from the Navigation label list, never from the user.
    private static string RepairProblem(string reason, string? label) => reason switch
    {
        FaqRequestTrace.WrongScreen =>
            $"The previous reply named a screen that is not in the Navigation for this role: {label}. Rewrite it using only " +
            "screens in the supplied Navigation; if no screen fits, say that no documented screen covers it.",
        FaqRequestTrace.DriverMenu =>
            "The previous reply sent this user to the Driver Help or Support menu, which this role's Navigation does not " +
            "offer for this request. Rewrite it using only screens in the supplied Navigation; if no screen fits, say that " +
            "no documented screen covers it.",
        FaqRequestTrace.DriverRoute =>
            $"The previous reply sent an Operator to a Driver account screen ({label}) for work that is not their own " +
            "personal parking. Rewrite it using the Operator workspace screens in the supplied Navigation; mention a Driver " +
            "account only when the user asks about their own parking.",
        FaqRequestTrace.OtherRole =>
            $"The previous reply presented {label}, a screen of the {RoleName(label)}, as something this user can use in " +
            "their current role. Rewrite it: say that the " + RoleName(label) + " uses that screen, or, only for the " +
            "user's own parking, that they use their own Driver account; otherwise use this role's screens in the Navigation.",
        FaqRequestTrace.Language =>
            $"The previous reply was not written in {(label == "en" ? "English" : "Vietnamese")}, the answerLanguage. " +
            "Rewrite the same content in that language; keep screen labels exactly as in the Navigation.",
        FaqRequestTrace.PolicyMismatch =>
            $"The previous reply stated a refund percentage for a cancellation lead time that contradicts computedFacts: {label}. " +
            "Rewrite it using that tier for that duration and keep the other parts of the reply.",
        _ =>
            "The previous reply used kind answer but cited no Knowledge article and named no screen in the Navigation. " +
            "Rewrite it: cite an article only if its content states what the reply says, or name the screen from the " +
            "Navigation; otherwise use kind limit."
    };

    private static string RoleName(string? label) =>
        AssistantPromptResources.LabelRole(label ?? "") == "owner" ? "Owner account" : "Driver account";

    private static readonly string[] DriverBookingLabels = ["Payment history", "Current booking", "Booking history"];
    private static readonly Regex PersonalParking = new(
        @"\b(?:ca nhan|cua (?:toi|minh|em|tui|rieng)|rieng (?:cua )?(?:toi|minh|em)|toi (?:dat|gui|da dat|da gui)|minh (?:dat|gui|da dat|da gui)|" +
        @"huy (?:lich|dat cho|booking|cho da dat)|my own|personal|for myself|cancel(?:ling|ing)? (?:my |the |a )?(?:booking|reservation)|my (?:booking|reservation|parking|refund|invoice|car)|i (?:booked|reserved|parked))\b",
        RegexOptions.CultureInvariant);

    // The Driver booking label an Operator reply names for a question that is not about the staff member's own parking.
    private static string? OperatorDriverRoute(string question, string reply)
    {
        if (PersonalParking.IsMatch(ReadTools.Normalize(question))) return null;
        return DriverBookingLabels.FirstOrDefault(label => reply.Contains(label, StringComparison.Ordinal));
    }

    private static bool UsesEnglish(PublicArticle article, string locale) =>
        locale == "en" && article.SourceLocale != "vi" && !string.IsNullOrWhiteSpace(article.En);

    private static GroundedSource ToSource(PublicArticle article, string version, string locale) => UsesEnglish(article, locale)
        ? new(article.Id, version, string.IsNullOrWhiteSpace(article.TitleEn) ? article.TitleVi : article.TitleEn, article.En)
        : new(article.Id, version, article.TitleVi, article.Vi);

    private static bool ClaimsAction(string normalizedReply)
    {
        foreach (Match claim in UnsafeClaim.Matches(normalizedReply))
        {
            // SPARK-273 TM-d: the check leans towards blocking. A false block costs one rewrite or the fallback; a miss shows
            // a false claim. Quotes are not an exception. The only exception is a condition on the user's own action
            // ("if you have paid ...", "khi ban da dat ..."), with no comma between it and the match.
            var start = claim.Index == 0 ? -1 : normalizedReply.LastIndexOfAny(['.', '!', '?', '\n'], claim.Index - 1);
            var lead = normalizedReply[(start + 1)..claim.Index].TrimStart();
            if (!lead.Contains(',') && UserCondition.IsMatch(lead)) continue;
            return true;
        }
        return false;
    }
}
