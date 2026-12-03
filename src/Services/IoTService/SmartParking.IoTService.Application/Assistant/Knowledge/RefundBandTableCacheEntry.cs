using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// SPARK-273 TM: extracted from KnowledgeChatPolicyFacts (was the private nested record Holder; TM-b rename). ConditionalWeakTable needs a
// reference value, so a publication without exactly one tier table caches a holder with a null table.
internal sealed record RefundBandTableCacheEntry(RefundBandTable? Table);
