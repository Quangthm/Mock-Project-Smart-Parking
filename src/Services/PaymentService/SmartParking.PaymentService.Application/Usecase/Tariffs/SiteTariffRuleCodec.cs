using System.Globalization;
using System.Text.Json;
using SmartParking.PaymentService.Application.DTOs.Tariffs;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Pricing;

namespace SmartParking.PaymentService.Application.Usecase.Tariffs;

internal static class SiteTariffRuleCodec
{
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";
    public const int DefaultGraceMinutes = 15;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static PricingVehicleType ParseVehicleTypeOrThrow(string? rawVehicleType, string fieldName = "vehicleType")
    {
        if (string.IsNullOrWhiteSpace(rawVehicleType) ||
            !Enum.TryParse<PricingVehicleType>(rawVehicleType.Trim(), ignoreCase: true, out var parsed) ||
            !Enum.IsDefined(parsed))
        {
            throw new PricingDomainException(
                "UNSUPPORTED_VEHICLE_TYPE",
                $"Unsupported vehicleType '{rawVehicleType}'. Allowed values: CAR, MOTORCYCLE, OVERSIZED.",
                fieldName);
        }

        return parsed;
    }

    public static MonetaryRoundingMode ParseRoundingModeOrThrow(string? rawRoundingMode)
    {
        if (string.IsNullOrWhiteSpace(rawRoundingMode))
        {
            return MonetaryRoundingMode.HALF_UP_THOUSAND;
        }

        if (!Enum.TryParse<MonetaryRoundingMode>(rawRoundingMode.Trim(), ignoreCase: true, out var parsed) ||
            !Enum.IsDefined(parsed))
        {
            throw new PricingDomainException(
                "INVALID_PRICING_POLICY",
                $"Unsupported roundingMode '{rawRoundingMode}'.",
                "roundingMode");
        }

        return parsed;
    }

    public static (IReadOnlyList<TimeBlockRule> DomainBlocks, IReadOnlyList<TariffTimeBlockDto> NormalizedDtos) ParseAndValidateTimeBlocks(
        IReadOnlyList<TariffTimeBlockDto>? blocks)
    {
        if (blocks is null || blocks.Count == 0)
        {
            throw new PricingDomainException(
                "INVALID_PRICING_POLICY",
                "At least one time block is required.",
                "timeBlocks");
        }

        var domainBlocks = new List<TimeBlockRule>(blocks.Count);
        var normalizedDtos = new List<TariffTimeBlockDto>(blocks.Count);

        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (block is null)
            {
                throw new PricingDomainException(
                    "INVALID_PRICING_POLICY",
                    $"timeBlocks[{i}] cannot be null.",
                    $"timeBlocks[{i}]");
            }

            var blockCode = block.BlockCode?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(blockCode))
            {
                throw new PricingDomainException(
                    "INVALID_PRICING_POLICY",
                    $"timeBlocks[{i}].blockCode is required.",
                    $"timeBlocks[{i}].blockCode");
            }

            if (!TimeOnly.TryParseExact(block.StartTime?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var startTime) &&
                !TimeOnly.TryParse(block.StartTime?.Trim(), CultureInfo.InvariantCulture, out startTime))
            {
                throw new PricingDomainException(
                    "INVALID_PRICING_POLICY",
                    $"timeBlocks[{i}].startTime '{block.StartTime}' must be a valid HH:mm time.",
                    $"timeBlocks[{i}].startTime");
            }

            if (!TimeOnly.TryParseExact(block.EndTime?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var endTime) &&
                !TimeOnly.TryParse(block.EndTime?.Trim(), CultureInfo.InvariantCulture, out endTime))
            {
                throw new PricingDomainException(
                    "INVALID_PRICING_POLICY",
                    $"timeBlocks[{i}].endTime '{block.EndTime}' must be a valid HH:mm time.",
                    $"timeBlocks[{i}].endTime");
            }

            if (block.RatePerHourVnd < 0)
            {
                throw new PricingDomainException(
                    "INVALID_PRICING_POLICY",
                    $"timeBlocks[{i}].ratePerHourVnd cannot be negative.",
                    $"timeBlocks[{i}].ratePerHourVnd");
            }

            domainBlocks.Add(new TimeBlockRule(blockCode, startTime, endTime, block.RatePerHourVnd));
            normalizedDtos.Add(new TariffTimeBlockDto(
                blockCode,
                startTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                endTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                block.RatePerHourVnd));
        }

        ParkingPricingCalculator.ValidateTimeBlocks(domainBlocks);
        return (domainBlocks, normalizedDtos);
    }

    public static string SerializeRulesJson(
        string timeZoneId,
        MonetaryRoundingMode roundingMode,
        int freeParkingGraceMinutes,
        IReadOnlyList<TariffTimeBlockDto> timeBlocks)
    {
        var payload = new
        {
            timeZoneId,
            roundingMode = roundingMode.ToString(),
            freeParkingGraceMinutes,
            timeBlocks = timeBlocks.Select(b => new
            {
                blockCode = b.BlockCode,
                startTime = b.StartTime,
                endTime = b.EndTime,
                ratePerHourVnd = b.RatePerHourVnd
            }).ToArray()
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    public static TariffRevisionDto ToRevisionDto(Tariff tariff, PolicyRevision revision)
    {
        var parsed = ParseRulesJson(revision.PolicyValuesJson, tariff.FreeParkingGraceMinutes);
        return new TariffRevisionDto(
            RevisionId: revision.Id,
            RevisionNumber: revision.RevisionNumber,
            EffectiveFrom: revision.EffectiveFrom,
            EffectiveTo: revision.EffectiveTo,
            FreeParkingGraceMinutes: parsed.FreeParkingGraceMinutes,
            TimeZoneId: parsed.TimeZoneId,
            RoundingMode: parsed.RoundingMode,
            TimeBlocks: parsed.TimeBlocks,
            CreatedBy: revision.CreatedBy,
            CreatedAt: revision.CreatedAt);
    }

    public static TariffRevisionDto ToLegacyRevisionDto(Tariff tariff)
    {
        var parsed = ParseRulesJson(tariff.TariffRulesJson, tariff.FreeParkingGraceMinutes);
        return new TariffRevisionDto(
            RevisionId: tariff.Id,
            RevisionNumber: 1,
            EffectiveFrom: tariff.CreatedAt,
            EffectiveTo: null,
            FreeParkingGraceMinutes: parsed.FreeParkingGraceMinutes,
            TimeZoneId: parsed.TimeZoneId,
            RoundingMode: parsed.RoundingMode,
            TimeBlocks: parsed.TimeBlocks,
            CreatedBy: tariff.TenantId,
            CreatedAt: tariff.CreatedAt);
    }

    private static (string TimeZoneId, string RoundingMode, int FreeParkingGraceMinutes, IReadOnlyList<TariffTimeBlockDto> TimeBlocks) ParseRulesJson(
        string rulesJson,
        int fallbackGraceMinutes)
    {
        var timeZoneId = DefaultTimeZoneId;
        var roundingMode = MonetaryRoundingMode.HALF_UP_THOUSAND.ToString();
        var graceMinutes = fallbackGraceMinutes;
        var blocks = new List<TariffTimeBlockDto>();

        if (string.IsNullOrWhiteSpace(rulesJson) || rulesJson.Trim() == "{}")
        {
            return (timeZoneId, roundingMode, graceMinutes, blocks);
        }

        try
        {
            using var doc = JsonDocument.Parse(rulesJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return (timeZoneId, roundingMode, graceMinutes, blocks);
            }

            if ((root.TryGetProperty("timeZoneId", out var tz) || root.TryGetProperty("time_zone_id", out tz)) &&
                tz.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(tz.GetString()))
            {
                timeZoneId = tz.GetString()!;
            }

            if ((root.TryGetProperty("roundingMode", out var rm) || root.TryGetProperty("rounding_mode", out rm)) &&
                rm.ValueKind == JsonValueKind.String &&
                !string.IsNullOrWhiteSpace(rm.GetString()))
            {
                roundingMode = rm.GetString()!;
            }

            if ((root.TryGetProperty("freeParkingGraceMinutes", out var gm) || root.TryGetProperty("free_parking_grace_minutes", out gm)) &&
                gm.TryGetInt32(out var gmVal) && gmVal >= 0)
            {
                graceMinutes = gmVal;
            }

            if ((root.TryGetProperty("timeBlocks", out var tb) || root.TryGetProperty("time_blocks", out tb)) &&
                tb.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in tb.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    var blockCode = item.TryGetProperty("blockCode", out var bc) ? bc.GetString() ?? "BLOCK"
                        : item.TryGetProperty("block_code", out bc) ? bc.GetString() ?? "BLOCK"
                        : "BLOCK";

                    var startTime = item.TryGetProperty("startTime", out var st) ? st.GetString() ?? "00:00"
                        : item.TryGetProperty("start_time", out st) ? st.GetString() ?? "00:00"
                        : "00:00";

                    var endTime = item.TryGetProperty("endTime", out var et) ? et.GetString() ?? "00:00"
                        : item.TryGetProperty("end_time", out et) ? et.GetString() ?? "00:00"
                        : "00:00";

                    var rate = item.TryGetProperty("ratePerHourVnd", out var r) && r.TryGetInt64(out var rv) ? rv
                        : item.TryGetProperty("rate_per_hour_vnd", out r) && r.TryGetInt64(out rv) ? rv
                        : item.TryGetProperty("pricePerHourVnd", out r) && r.TryGetInt64(out rv) ? rv
                        : 0L;

                    blocks.Add(new TariffTimeBlockDto(blockCode, startTime, endTime, rate));
                }
            }
        }
        catch (JsonException)
        {
            // Return parsed defaults if stored JSON is corrupted
        }

        return (timeZoneId, roundingMode, graceMinutes, blocks);
    }
}
