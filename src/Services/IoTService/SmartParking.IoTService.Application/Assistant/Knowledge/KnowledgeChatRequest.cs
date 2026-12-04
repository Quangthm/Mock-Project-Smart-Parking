namespace SmartParking.IoTService.Application.Assistant.Knowledge;

public sealed record KnowledgeChatRequest(
    string Question,                              // câu hỏi gốc của người dùng (đã qua guard)
    string AnswerLanguage,                        // "vi" | "en"
    string Role,                                  // "guest" | "driver" | "owner" | "admin" | "operator"
    string Instructions,                          // nội dung faq-llm-instructions.md
    string Navigation,                            // mục [common] + mục của role trong role-navigation.md
    IReadOnlyList<GroundedSource> Articles,       // safe published selection after containment; Excerpt follows the selected language
    IReadOnlyList<KnowledgeTurn> History,         // Demo Q1: always empty at the provider boundary
    KnowledgeChatRevision? Revision = null,       // SPARK-273 TH: một lần viết lại sau khi kiểm màn hình/nguồn chặn câu trước
    IReadOnlyList<string>? ComputedFacts = null); // SPARK-273 TI: bậc hoàn tiền tính sẵn từ Knowledge cho từng mốc hủy; null khi không có
