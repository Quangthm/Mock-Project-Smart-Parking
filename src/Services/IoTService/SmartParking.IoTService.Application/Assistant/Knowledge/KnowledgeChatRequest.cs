namespace SmartParking.IoTService.Application.Assistant.Knowledge;

public sealed record KnowledgeChatRequest(
    string Question,                              // câu hỏi gốc của người dùng (đã qua guard)
    string AnswerLanguage,                        // "vi" | "en"
    string Role,                                  // "guest" | "driver" | "owner" | "admin" | "operator"
    string Instructions,                          // nội dung faq-llm-instructions.md
    string Navigation,                            // mục [common] + mục của role trong role-navigation.md
    IReadOnlyList<GroundedSource> Articles,       // toàn bộ bài đã publish; Excerpt = nội dung theo ngôn ngữ, có bản Việt nếu thiếu bản Anh
    IReadOnlyList<KnowledgeTurn> History,         // ≤6 lượt hoàn tất, ≤12.000 ký tự, cũ → mới
    KnowledgeChatRevision? Revision = null,       // SPARK-273 TH: một lần viết lại sau khi kiểm màn hình/nguồn chặn câu trước
    IReadOnlyList<string>? ComputedFacts = null); // SPARK-273 TI: bậc hoàn tiền tính sẵn từ Knowledge cho từng mốc hủy; null khi không có
