namespace SmartParking.IoTService.Application.Assistant.Knowledge;

// SPARK-273 TM: extracted from KnowledgeChatPolicyFacts (was the nested record Fact; TM-b rename); one refund tier fact per lead time.
internal sealed record RefundTierFact(int Minutes, int Rate, string Text);
