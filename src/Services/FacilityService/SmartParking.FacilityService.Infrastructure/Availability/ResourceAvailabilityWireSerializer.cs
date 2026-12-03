using System.Globalization;
using System.Text;
using System.Text.Json;
using SmartParking.FacilityService.Application.Availability;

namespace SmartParking.FacilityService.Infrastructure.Availability;

/// <summary>
/// Strict serializer/validator for the published .3b resource availability wire format (<c>9b309ef7</c>).
/// </summary>
internal static class ResourceAvailabilityWireSerializer
{
    public const int MaxUnionIds = 2048;
    public const int MaxRequestBytes = 1_048_576;
    public const int MaxResponseBytes = 786_432;
    public const int MaxRevisionLength = 128;

    private static readonly string[] ExpectedTopLevelResponseKeys = ["success", "traceId", "data"];
    private static readonly string[] ExpectedDataKeys =
    [
        "binding", "pointComplete", "stayComplete", "visibleComplete",
        "g", "w", "b", "resources", "outcome", "reason"
    ];
    private static readonly string[] ExpectedBindingKeys =
    [
        "tenantId", "siteId", "configurationVersion",
        "modelAssetRevision", "registeredMappingRevision", "category", "evaluation"
    ];
    private static readonly string[] ExpectedMeasureKeys = ["quality", "exact", "minimum"];
    private static readonly string[] ExpectedSlotKeys =
    [
        "slotId", "actuallyOccupied", "occupiedAtTarget", "calculation"
    ];
    private static readonly string[] ExpectedCalculationKeys =
    [
        "commercialCommitment",
        "unpaidCommitment",
        "advanceProtection",
        "effectiveAllocation",
        "fixedBackup",
        "eligibleAtPoint",
        "overlay",
        "generallyAvailable",
        "intervalCompatible"
    ];
    private static readonly HashSet<string> ForbiddenResponseKeys = new(StringComparer.Ordinal)
    {
        "structuralObservedAt",
        "evaluatedAt",
        "eligibilityValidFrom",
        "eligibilityValidUntil",
        "exactValue",
        "minimumValue",
        "reasonCodes",
        "requiresReconciliation",
        "requestId",
        "schemaVersion"
    };

    public static (byte[]? Payload, ResourceAvailabilityReadResult? Failure) SerializeRequest(
        ResourceAvailabilityReadRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationFailure = ValidateRequest(request);
        if (validationFailure is not null)
            return (null, validationFailure);

        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();

            writer.WritePropertyName("binding");
            WriteBinding(writer, request.Binding);

            writer.WriteString("structuralObservedAt", FormatUtc(request.StructuralObservedAt));

            writer.WritePropertyName("registered");
            writer.WriteStartObject();
            writer.WriteBoolean("pointComplete", request.Registered.PointComplete);
            writer.WriteBoolean("stayComplete", request.Registered.StayComplete);
            writer.WritePropertyName("resources");
            writer.WriteStartArray();
            foreach (var item in request.Registered.Resources)
            {
                writer.WriteStartObject();
                writer.WriteString("slotId", item.SlotId.ToString("D"));
                WriteNullableBoolean(writer, "eligibleAtPoint", item.EligibleAtPoint);
                WriteNullableBoolean(writer, "eligibleThroughoutStay", item.EligibleThroughoutStay);
                WriteNullableBoolean(writer, "fixedBackup", item.FixedBackup);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WritePropertyName("visible");
            writer.WriteStartObject();
            writer.WriteBoolean("complete", request.Visible.Complete);
            writer.WritePropertyName("resources");
            writer.WriteStartArray();
            foreach (var item in request.Visible.Resources)
            {
                writer.WriteStartObject();
                writer.WriteString("slotId", item.SlotId.ToString("D"));
                if (item.VehicleType is null)
                    writer.WriteNull("vehicleType");
                else
                    writer.WriteString("vehicleType", item.VehicleType);
                WriteNullableBoolean(writer, "eligible", item.Eligible);
                WriteNullableBoolean(writer, "fixedBackup", item.FixedBackup);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();

            writer.WriteEndObject();
        }

        var payload = buffer.ToArray();
        if (payload.Length > MaxRequestBytes)
        {
            return (null, ResourceAvailabilityReadResult.Failure(
                413,
                ResourceAvailabilityErrorCode.RequestTooLarge,
                "Resource availability request exceeds the 1 MiB body limit."));
        }

        return (payload, null);
    }

    public static ResourceAvailabilityReadResult ParseSuccessResponse(
        ReadOnlyMemory<byte> utf8Bytes,
        ResourceAvailabilityBinding expectedBinding,
        IReadOnlySet<Guid> sentVisibleSlotIds)
    {
        if (utf8Bytes.Length == 0 || utf8Bytes.Length > MaxResponseBytes)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Resource availability response size is invalid.");
        }

        if (HasDuplicateKeysOrExcessiveDepth(utf8Bytes.Span))
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Resource availability response contains duplicate keys or invalid nesting.");
        }

        try
        {
            using var doc = JsonDocument.Parse(utf8Bytes);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !HasExactKeys(root, ExpectedTopLevelResponseKeys))
                return InvalidResponse("Top-level response envelope does not match the .3b contract.");

            if (root.GetProperty("success").ValueKind != JsonValueKind.True)
                return InvalidResponse("Response success flag must be true.");

            var traceId = root.GetProperty("traceId").ValueKind == JsonValueKind.String
                ? root.GetProperty("traceId").GetString()
                : null;
            if (string.IsNullOrWhiteSpace(traceId))
                return InvalidResponse("Response traceId is missing.");

            var dataEl = root.GetProperty("data");
            if (dataEl.ValueKind != JsonValueKind.Object || !HasExactKeys(dataEl, ExpectedDataKeys))
                return InvalidResponse("Response data object does not match the .3b contract.");

            if (!TryParseAndVerifyBinding(dataEl.GetProperty("binding"), expectedBinding, out var echoedBinding))
                return InvalidResponse("Response echoed binding does not match request binding.");

            if (!TryGetBoolean(dataEl, "pointComplete", out var pointComplete) ||
                !TryGetBoolean(dataEl, "stayComplete", out var stayComplete) ||
                !TryGetBoolean(dataEl, "visibleComplete", out var visibleComplete))
                return InvalidResponse("Completeness flags must be booleans.");

            if (!TryParseMeasure(dataEl.GetProperty("g"), allowNegative: false, out var g) ||
                !TryParseMeasure(dataEl.GetProperty("w"), allowNegative: true, out var w) ||
                !TryParseMeasure(dataEl.GetProperty("b"), allowNegative: false, out var b))
                return InvalidResponse("Response measures do not match the .3b contract.");

            if (!ValidateMeasureModeApplicability(expectedBinding.Evaluation.Mode, g!, w!, b!))
                return InvalidResponse("Measure applicability does not match evaluation mode.");

            var resourcesEl = dataEl.GetProperty("resources");
            if (resourcesEl.ValueKind != JsonValueKind.Array)
                return InvalidResponse("Response resources must be an array.");

            var resources = new List<ResourceAvailabilitySlotResult>(resourcesEl.GetArrayLength());
            var seenSlotIds = new HashSet<Guid>();
            foreach (var item in resourcesEl.EnumerateArray())
            {
                if (!TryParseSlotResult(item, sentVisibleSlotIds, seenSlotIds, out var slotResult))
                    return InvalidResponse("Response slot entry does not match the .3b contract.");
                resources.Add(slotResult!);
            }

            if (dataEl.GetProperty("outcome").ValueKind != JsonValueKind.String)
                return InvalidResponse("Response outcome must be a string.");

            var outcome = dataEl.GetProperty("outcome").GetString()!;
            var reasonEl = dataEl.GetProperty("reason");
            string? reason = null;
            if (reasonEl.ValueKind == JsonValueKind.String)
                reason = reasonEl.GetString();
            else if (reasonEl.ValueKind != JsonValueKind.Null)
                return InvalidResponse("Response reason must be string or null.");

            if (outcome == "evaluated")
            {
                if (reason is not null)
                    return InvalidResponse("Evaluated response must have null reason.");
            }
            else if (outcome == "degraded")
            {
                if (reason is not ("TARGET_ELAPSED" or "CALCULATION_UNKNOWN" or "REGISTERED_INCOMPLETE" or "VISIBLE_INCOMPLETE" or "PARTIAL_EVIDENCE"))
                    return InvalidResponse("Degraded response contains an unrecognized reason.");
            }
            else
            {
                return InvalidResponse("Response outcome must be 'evaluated' or 'degraded'.");
            }

            var data = new ResourceAvailabilityData(
                echoedBinding!,
                pointComplete,
                stayComplete,
                visibleComplete,
                g!,
                w!,
                b!,
                resources,
                outcome,
                reason);

            return ResourceAvailabilityReadResult.Success(data, traceId!);
        }
        catch (JsonException)
        {
            return InvalidResponse("Resource availability response is not valid JSON.");
        }
    }

    public static ResourceAvailabilityReadResult ParseErrorResponse(int statusCode, ReadOnlyMemory<byte> utf8Bytes)
    {
        if (utf8Bytes.Length == 0 || utf8Bytes.Length > MaxResponseBytes)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Resource availability dependency returned an unusable error payload.");
        }

        try
        {
            using var doc = JsonDocument.Parse(utf8Bytes);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("success", out var successEl) ||
                successEl.ValueKind != JsonValueKind.False ||
                !root.TryGetProperty("code", out var codeEl) ||
                codeEl.ValueKind != JsonValueKind.String)
            {
                return ResourceAvailabilityReadResult.Failure(
                    503,
                    ResourceAvailabilityErrorCode.DependencyUnavailable,
                    "Resource availability dependency returned a malformed error envelope.");
            }

            var code = codeEl.GetString();
            if (!ResourceAvailabilityErrorCode.IsCanonical(statusCode, code))
            {
                return ResourceAvailabilityReadResult.Failure(
                    503,
                    ResourceAvailabilityErrorCode.DependencyUnavailable,
                    "Resource availability dependency returned a non-canonical error code.");
            }

            var message = root.TryGetProperty("message", out var msgEl) && msgEl.ValueKind == JsonValueKind.String
                ? msgEl.GetString() ?? "Resource availability request failed."
                : "Resource availability request failed.";

            var traceId = root.TryGetProperty("traceId", out var traceEl) && traceEl.ValueKind == JsonValueKind.String
                ? traceEl.GetString()
                : null;

            return ResourceAvailabilityReadResult.Failure(statusCode, code!, message, traceId);
        }
        catch (JsonException)
        {
            return ResourceAvailabilityReadResult.Failure(
                503,
                ResourceAvailabilityErrorCode.DependencyUnavailable,
                "Resource availability dependency returned invalid error JSON.");
        }
    }

    private static ResourceAvailabilityReadResult? ValidateRequest(ResourceAvailabilityReadRequest request)
    {
        var binding = request.Binding;
        if (binding.TenantId == Guid.Empty ||
            binding.SiteId == Guid.Empty ||
            binding.ConfigurationVersion == Guid.Empty ||
            string.IsNullOrWhiteSpace(binding.ModelAssetRevision) ||
            binding.ModelAssetRevision.Length > MaxRevisionLength ||
            string.IsNullOrWhiteSpace(binding.RegisteredMappingRevision) ||
            binding.RegisteredMappingRevision.Length > MaxRevisionLength ||
            !string.Equals(binding.Category, "CAR", StringComparison.Ordinal))
        {
            return ValidationFailure("Binding fields do not satisfy the .3b contract.");
        }

        var eval = binding.Evaluation;
        switch (eval.Mode)
        {
            case ResourceAvailabilityEvaluationMode.Current:
                if (eval.TargetAt is not null || eval.StartAt is not null || eval.EndAt is not null)
                    return ValidationFailure("Current evaluation must not specify timestamps.");
                break;
            case ResourceAvailabilityEvaluationMode.FuturePoint:
                if (eval.TargetAt is null || eval.StartAt is not null || eval.EndAt is not null)
                    return ValidationFailure("FuturePoint evaluation requires targetAt only.");
                break;
            case ResourceAvailabilityEvaluationMode.Interval:
                if (eval.TargetAt is not null || eval.StartAt is null || eval.EndAt is null || eval.EndAt <= eval.StartAt)
                    return ValidationFailure("Interval evaluation requires startAt < endAt.");
                break;
            default:
                return ValidationFailure("Unsupported evaluation mode.");
        }

        var isInterval = eval.Mode == ResourceAvailabilityEvaluationMode.Interval;
        if (!isInterval && request.Registered.StayComplete)
            return ValidationFailure("stayComplete must be false outside interval mode.");

        var union = new HashSet<Guid>();
        var registeredIds = new HashSet<Guid>();
        foreach (var item in request.Registered.Resources)
        {
            if (item.SlotId == Guid.Empty || !registeredIds.Add(item.SlotId))
                return ValidationFailure("Registered resources contain empty or duplicate slotId.");

            if (!isInterval && item.EligibleThroughoutStay is not null)
                return ValidationFailure("eligibleThroughoutStay must be null outside interval mode.");

            if (item.EligibleThroughoutStay == true && item.EligibleAtPoint == false)
                return ValidationFailure("eligibleThroughoutStay cannot be true when eligibleAtPoint is false.");

            union.Add(item.SlotId);
        }

        var visibleIds = new HashSet<Guid>();
        foreach (var item in request.Visible.Resources)
        {
            if (item.SlotId == Guid.Empty || !visibleIds.Add(item.SlotId))
                return ValidationFailure("Visible resources contain empty or duplicate slotId.");

            if (item.VehicleType is not (null or "CAR" or "MOTORCYCLE"))
                return ValidationFailure("Visible vehicleType must be CAR, MOTORCYCLE, or null.");

            if (item.VehicleType == "CAR" &&
                (request.Registered.PointComplete || request.Registered.StayComplete) &&
                !registeredIds.Contains(item.SlotId))
            {
                return ValidationFailure("Known CAR visible slot cannot be absent from complete registered population.");
            }

            union.Add(item.SlotId);
        }

        if (union.Count > MaxUnionIds)
        {
            return ResourceAvailabilityReadResult.Failure(
                413,
                ResourceAvailabilityErrorCode.RequestTooLarge,
                $"Distinct registered/visible union exceeds {MaxUnionIds} slot IDs.");
        }

        return null;
    }

    private static ResourceAvailabilityReadResult ValidationFailure(string message) =>
        ResourceAvailabilityReadResult.Failure(400, ResourceAvailabilityErrorCode.ValidationFailed, message);

    private static ResourceAvailabilityReadResult InvalidResponse(string message) =>
        ResourceAvailabilityReadResult.Failure(503, ResourceAvailabilityErrorCode.DependencyUnavailable, message);

    private static void WriteBinding(Utf8JsonWriter writer, ResourceAvailabilityBinding binding)
    {
        writer.WriteStartObject();
        writer.WriteString("tenantId", binding.TenantId.ToString("D"));
        writer.WriteString("siteId", binding.SiteId.ToString("D"));
        writer.WriteString("configurationVersion", binding.ConfigurationVersion.ToString("D"));
        writer.WriteString("modelAssetRevision", binding.ModelAssetRevision);
        writer.WriteString("registeredMappingRevision", binding.RegisteredMappingRevision);
        writer.WriteString("category", binding.Category);

        writer.WritePropertyName("evaluation");
        writer.WriteStartObject();
        switch (binding.Evaluation.Mode)
        {
            case ResourceAvailabilityEvaluationMode.Current:
                writer.WriteString("mode", "current");
                break;
            case ResourceAvailabilityEvaluationMode.FuturePoint:
                writer.WriteString("mode", "futurePoint");
                writer.WriteString("targetAt", FormatUtc(binding.Evaluation.TargetAt!.Value));
                break;
            case ResourceAvailabilityEvaluationMode.Interval:
                writer.WriteString("mode", "interval");
                writer.WriteString("startAt", FormatUtc(binding.Evaluation.StartAt!.Value));
                writer.WriteString("endAt", FormatUtc(binding.Evaluation.EndAt!.Value));
                break;
        }
        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    private static bool TryParseAndVerifyBinding(
        JsonElement el,
        ResourceAvailabilityBinding expected,
        out ResourceAvailabilityBinding? parsed)
    {
        parsed = null;
        if (el.ValueKind != JsonValueKind.Object || !HasExactKeys(el, ExpectedBindingKeys))
            return false;

        if (!TryGetGuid(el, "tenantId", out var tenantId) ||
            !TryGetGuid(el, "siteId", out var siteId) ||
            !TryGetGuid(el, "configurationVersion", out var configurationVersion))
            return false;

        var modelRev = el.GetProperty("modelAssetRevision").GetString();
        var mapRev = el.GetProperty("registeredMappingRevision").GetString();
        var category = el.GetProperty("category").GetString();
        var evalEl = el.GetProperty("evaluation");

        if (tenantId != expected.TenantId ||
            siteId != expected.SiteId ||
            configurationVersion != expected.ConfigurationVersion ||
            !string.Equals(modelRev, expected.ModelAssetRevision, StringComparison.Ordinal) ||
            !string.Equals(mapRev, expected.RegisteredMappingRevision, StringComparison.Ordinal) ||
            !string.Equals(category, expected.Category, StringComparison.Ordinal) ||
            evalEl.ValueKind != JsonValueKind.Object ||
            !evalEl.TryGetProperty("mode", out var modeEl) ||
            modeEl.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var modeText = modeEl.GetString();
        ResourceAvailabilityEvaluation parsedEval;
        switch (expected.Evaluation.Mode)
        {
            case ResourceAvailabilityEvaluationMode.Current:
                if (modeText != "current" || !HasExactKeys(evalEl, ["mode"]))
                    return false;
                parsedEval = ResourceAvailabilityEvaluation.Current();
                break;
            case ResourceAvailabilityEvaluationMode.FuturePoint:
                if (modeText != "futurePoint" ||
                    !HasExactKeys(evalEl, ["mode", "targetAt"]) ||
                    !TryGetUtcTimestamp(evalEl, "targetAt", out var targetAt) ||
                    targetAt != expected.Evaluation.TargetAt!.Value.ToUniversalTime())
                    return false;
                parsedEval = ResourceAvailabilityEvaluation.FuturePoint(targetAt);
                break;
            case ResourceAvailabilityEvaluationMode.Interval:
                if (modeText != "interval" ||
                    !HasExactKeys(evalEl, ["mode", "startAt", "endAt"]) ||
                    !TryGetUtcTimestamp(evalEl, "startAt", out var startAt) ||
                    !TryGetUtcTimestamp(evalEl, "endAt", out var endAt) ||
                    startAt != expected.Evaluation.StartAt!.Value.ToUniversalTime() ||
                    endAt != expected.Evaluation.EndAt!.Value.ToUniversalTime())
                    return false;
                parsedEval = ResourceAvailabilityEvaluation.Interval(startAt, endAt);
                break;
            default:
                return false;
        }

        parsed = new ResourceAvailabilityBinding(
            tenantId,
            siteId,
            configurationVersion,
            modelRev!,
            mapRev!,
            category!,
            parsedEval);
        return true;
    }

    private static bool TryParseMeasure(JsonElement el, bool allowNegative, out ResourceAvailabilityMeasure? measure)
    {
        measure = null;
        if (el.ValueKind != JsonValueKind.Object || !HasExactKeys(el, ExpectedMeasureKeys))
            return false;

        var qualityEl = el.GetProperty("quality");
        if (qualityEl.ValueKind != JsonValueKind.String)
            return false;

        var quality = qualityEl.GetString()!;
        if (!TryGetNullableInt32(el.GetProperty("exact"), out var exact) ||
            !TryGetNullableInt32(el.GetProperty("minimum"), out var minimum))
            return false;

        switch (quality)
        {
            case "exact":
                if (exact is null || minimum is null || exact != minimum)
                    return false;
                if (!allowNegative && exact < 0)
                    return false;
                break;
            case "lowerBound":
                if (exact is not null || minimum is null)
                    return false;
                if (!allowNegative && minimum < 0)
                    return false;
                break;
            case "unknown":
            case "inapplicable":
                if (exact is not null || minimum is not null)
                    return false;
                break;
            default:
                return false;
        }

        measure = new ResourceAvailabilityMeasure(quality, exact, minimum);
        return true;
    }

    private static bool ValidateMeasureModeApplicability(
        ResourceAvailabilityEvaluationMode mode,
        ResourceAvailabilityMeasure g,
        ResourceAvailabilityMeasure w,
        ResourceAvailabilityMeasure b) => mode switch
    {
        ResourceAvailabilityEvaluationMode.Current =>
            g.Quality != "inapplicable" &&
            w.Quality != "inapplicable" &&
            b.Quality == "inapplicable",
        ResourceAvailabilityEvaluationMode.FuturePoint =>
            g.Quality != "inapplicable" &&
            w.Quality is "unknown" or "exact" or "lowerBound" &&
            b.Quality == "inapplicable",
        ResourceAvailabilityEvaluationMode.Interval =>
            g.Quality != "inapplicable" &&
            w.Quality == "inapplicable" &&
            b.Quality != "inapplicable",
        _ => false
    };

    private static bool TryParseSlotResult(
        JsonElement el,
        IReadOnlySet<Guid> sentVisibleSlotIds,
        HashSet<Guid> seenSlotIds,
        out ResourceAvailabilitySlotResult? result)
    {
        result = null;
        if (el.ValueKind != JsonValueKind.Object || !HasExactKeys(el, ExpectedSlotKeys))
            return false;

        if (!TryGetGuid(el, "slotId", out var slotId) ||
            slotId == Guid.Empty ||
            !sentVisibleSlotIds.Contains(slotId) ||
            !seenSlotIds.Add(slotId))
            return false;

        if (!TryGetNullableBoolean(el.GetProperty("actuallyOccupied"), out var actuallyOccupied) ||
            !TryGetNullableBoolean(el.GetProperty("occupiedAtTarget"), out var occupiedAtTarget))
            return false;

        var calcEl = el.GetProperty("calculation");
        ResourceAvailabilityCalculation? calculation = null;
        if (calcEl.ValueKind == JsonValueKind.Object)
        {
            if (!HasExactKeys(calcEl, ExpectedCalculationKeys))
                return false;

            if (!TryGetNullableBoolean(calcEl.GetProperty("commercialCommitment"), out var commercialCommitment) ||
                !TryGetNullableBoolean(calcEl.GetProperty("unpaidCommitment"), out var unpaidCommitment) ||
                !TryGetNullableBoolean(calcEl.GetProperty("advanceProtection"), out var advanceProtection) ||
                !TryGetNullableBoolean(calcEl.GetProperty("effectiveAllocation"), out var effectiveAllocation) ||
                !TryGetNullableBoolean(calcEl.GetProperty("fixedBackup"), out var fixedBackup) ||
                !TryGetNullableBoolean(calcEl.GetProperty("eligibleAtPoint"), out var eligibleAtPoint) ||
                !TryGetNullableBoolean(calcEl.GetProperty("generallyAvailable"), out var generallyAvailable) ||
                !TryGetNullableBoolean(calcEl.GetProperty("intervalCompatible"), out var intervalCompatible))
            {
                return false;
            }

            var overlayEl = calcEl.GetProperty("overlay");
            string? overlay;
            if (overlayEl.ValueKind == JsonValueKind.Null)
                overlay = null;
            else if (overlayEl.ValueKind == JsonValueKind.String)
                overlay = overlayEl.GetString();
            else
                return false;

            if (overlay is not (null or "BACKUP" or "RESERVED" or "PROTECTED" or "UNRESERVED"))
                return false;

            calculation = new ResourceAvailabilityCalculation(
                commercialCommitment,
                unpaidCommitment,
                advanceProtection,
                effectiveAllocation,
                fixedBackup,
                eligibleAtPoint,
                overlay,
                generallyAvailable,
                intervalCompatible);
        }
        else if (calcEl.ValueKind != JsonValueKind.Null)
        {
            return false;
        }

        result = new ResourceAvailabilitySlotResult(slotId, actuallyOccupied, occupiedAtTarget, calculation);
        return true;
    }

    private static bool HasExactKeys(JsonElement obj, string[] expectedKeys)
    {
        var count = 0;
        foreach (var prop in obj.EnumerateObject())
        {
            if (ForbiddenResponseKeys.Contains(prop.Name))
                return false;
            count++;
        }

        if (count != expectedKeys.Length)
            return false;

        foreach (var key in expectedKeys)
        {
            if (!obj.TryGetProperty(key, out _))
                return false;
        }

        return true;
    }

    private static bool HasDuplicateKeysOrExcessiveDepth(ReadOnlySpan<byte> utf8Bytes)
    {
        var reader = new Utf8JsonReader(utf8Bytes, new JsonReaderOptions { MaxDepth = 16 });
        var scopes = new Stack<HashSet<string>>();
        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        scopes.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.EndObject:
                        if (scopes.Count > 0)
                            scopes.Pop();
                        break;
                    case JsonTokenType.PropertyName:
                        var name = reader.GetString() ?? string.Empty;
                        if (ForbiddenResponseKeys.Contains(name))
                            return true;
                        if (scopes.Count > 0 && !scopes.Peek().Add(name))
                            return true;
                        break;
                }
            }

            return false;
        }
        catch (JsonException)
        {
            return true;
        }
    }

    private static bool TryGetGuid(JsonElement obj, string name, out Guid value)
    {
        value = Guid.Empty;
        var el = obj.GetProperty(name);
        return el.ValueKind == JsonValueKind.String && Guid.TryParseExact(el.GetString(), "D", out value);
    }

    private static bool TryGetBoolean(JsonElement obj, string name, out bool value)
    {
        var el = obj.GetProperty(name);
        if (el.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }
        if (el.ValueKind == JsonValueKind.False)
        {
            value = false;
            return true;
        }
        value = false;
        return false;
    }

    private static bool TryGetNullableBoolean(JsonElement el, out bool? value)
    {
        if (el.ValueKind == JsonValueKind.Null)
        {
            value = null;
            return true;
        }
        if (el.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }
        if (el.ValueKind == JsonValueKind.False)
        {
            value = false;
            return true;
        }
        value = null;
        return false;
    }

    private static bool TryGetNullableInt32(JsonElement el, out int? value)
    {
        if (el.ValueKind == JsonValueKind.Null)
        {
            value = null;
            return true;
        }
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var parsed))
        {
            value = parsed;
            return true;
        }
        value = null;
        return false;
    }

    private static bool TryGetUtcTimestamp(JsonElement obj, string name, out DateTimeOffset utcValue)
    {
        utcValue = default;
        var el = obj.GetProperty(name);
        if (el.ValueKind != JsonValueKind.String)
            return false;

        var raw = el.GetString();
        if (string.IsNullOrWhiteSpace(raw) ||
            !DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            return false;

        utcValue = parsed.ToUniversalTime();
        return true;
    }

    private static void WriteNullableBoolean(Utf8JsonWriter writer, string propertyName, bool? value)
    {
        if (value is { } booleanValue)
            writer.WriteBoolean(propertyName, booleanValue);
        else
            writer.WriteNull(propertyName);
    }

    private static string FormatUtc(DateTimeOffset instant) =>
        instant.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
