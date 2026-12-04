# SPARK-273 · FAQ Assistant chuyển sang "lớp chặn mỏng + LLM đọc Knowledge" (26–29/11/2026)

Nhánh `cleanup-ai-chatbot` (PR #103). File này gộp kế hoạch, toàn bộ handoff T1–T10, TA–TK và các lượt review. Bản gốc từng handoff được giữ cục bộ (không đưa lên repo) ở `.cache/aitemp/handoffs-archive-spark273/`. Tổng quan cho người đọc mới: [chatbot-overview.md](../../../docs/03-design/ai/chatbot-overview.md). Cách setup và kiểm thử: [assistant-handoff-testing.md](../../../docs/04-testing/assistant-handoff-testing.md).

## 1. Trạng thái

- Pipeline mới `llm` đã tích hợp sau cờ `Assistant:Faq:Pipeline`. Compose mặc định `legacy`; bật `llm` bằng `.env` (xem overview mục 6).
- Test IoT cuối (TM-d): **1.679 PASS / 7 SKIP / 0 FAIL** (mốc đầu đợt: 1.010). FE `node --test tests/frontend/*.test.cjs`: 329/329 (TM).
- Image Assistant cuối (TM): `sha256:b4290db4…b90045`.
- Mọi giai đoạn (trừ TF chỉ rebuild) có review độc lập bằng subagent mới; không còn blocker/major mở.
- Chưa commit. Chưa đo lại holdout sau TK.

## 2. Vì sao đổi hướng

- Pipeline cũ chọn bài bằng 143 regex + chấm từ khóa, mỗi câu chỉ 1 bài, và **model không thấy câu hỏi thật** (chỉ nhận tiêu đề/câu canonical) → trả lời lệch trọng tâm.
- Vá theo từng câu QA không hội tụ: bộ đã dùng để sửa 53 → 99/100, bộ câu mới 9 → 13/38.
- `RestrictedIntent` coi mọi câu có chữ số là nhạy cảm ("hủy trước 30 phút" bị chặn).

## 3. Quyết định đã chốt (owner Assistant)

1. Gửi provider câu hỏi gốc đã qua guard + tối đa 6 lượt gần nhất (≤ 12.000 ký tự, đã lọc bí mật) cho Driver/Owner/Admin; Guest/Operator không có lịch sử (26/11).
2. Output model tối giản `{kind: answer|clarify|handoff|limit, reply, sourceIds ≤ 3}`. Không tách nhiều nhóm JSON.
3. Tiền và mốc hạn tính bằng code (`computedFacts`), model không tự suy.
4. Operator gửi JWT trên endpoint FAQ công khai để dùng Navigation `[operator]`; endpoint hội thoại vẫn 403 với Operator.
5. Khi provider không khả dụng trên đường `llm`: câu dự phòng "tạm thời bận" theo role, không trả câu legacy đa ý. Không có provider thì dùng `Pipeline=legacy`.
6. Đến đúng hạn dung sai vẫn là đúng giờ; khi tắt dung sai, quyền còn đến giờ kết thúc (theo Knowledge 0.4.1).
7. Model khuyến nghị: `gemini-3.5-flash-lite`, ThinkingLevel LOW. Nên cấu hình ≥ 2 key/cấu hình ở project khác nhau.
8. Prompt `faq-llm-instructions.md` hiện 980 từ, trần test 985; lần sửa sau phải rút gọn hoặc nâng trần có lý do.
9. Bundle Knowledge 0.4.1 giữ nguyên byte (SHA Markdown `731caaec…5aeba`).

## 4. Kiến trúc cuối

```
Câu hỏi → Guard (bí mật · Driver tự tra cứu · tóm tắt hội thoại)
        → LLM: câu hỏi + Knowledge 0.4.1 + Navigation [common]+[role] + lịch sử + computedFacts
        → Kiểm output: JSON/nguồn · tự nhận đã thao tác · màn hình ngoài role · tuyến menu Driver
                       · driver_route (Operator) · other_role · sai bậc %/mốc · sai ngôn ngữ
        → vi phạm: viết lại 1 lần → vẫn sai: legacy theo tài liệu / câu "bận"
```

Chi tiết thứ tự kiểm, ngân sách thời gian, failover/cooldown và log: [chatbot-overview.md](../../../docs/03-design/ai/chatbot-overview.md) mục 4–6, [chatbot-design.md](../../../docs/03-design/ai/chatbot-design.md).

## 5. Các giai đoạn

| ID | Nội dung chính | Test IoT sau giai đoạn |
|---|---|---|
| <a id="t1"></a>T1 | Prompt `faq-llm-instructions.md` + harness `.cache/aitemp/faq-llm-v2/run.py`; dev set 85 câu. Live Flash-Lite 27/11: 60/79 (75,9%), 10 Có hại đều do chỉ sai màn hình; p50 3,6 s, 25% > 7 s. | — |
| <a id="t2"></a>T2 | Hợp đồng `KnowledgeChatContracts`, `KnowledgeChatGenerator` (Gemini/OpenAI, kiểm JSON, ≤ 3 nguồn), `KnowledgeChatAnswer`. | 1.045 |
| <a id="t3"></a>T3 | `KnowledgeChatPipeline`, cờ `Assistant:Faq:Pipeline`, Navigation/prompt nhúng DLL, lịch sử ≤ 6 lượt, kiểm "tự nhận đã thao tác". | 1.117 |
| <a id="t4"></a>T4 | `KnowledgeChatGuard`: chỉ chặn bí mật thật (OTP, mật khẩu, thẻ Luhn, CCCD, token); 72 ca. | 1.117 |
| <a id="t5"></a>T5 | 23 ca tích hợp HTTP: payload theo role, 503/timeout/JSON hỏng → fallback, OTP, Operator 403, tắt chatbot giữa request. | 1.140 |
| T7 | Bộ holdout 60 câu do agent độc lập soạn, niêm phong SHA-256 (`.cache/aitemp/faq-llm-v2/holdout/`). | — |
| <a id="t8"></a>T8 | Đo cuối: BLOCKED do quota 429 của model 3.1; số 3/60 là của legacy fallback. | — |
| <a id="t9"></a>T9 | Timeout riêng cho `llm` (15/18 s, 2 lần thử), kiểm màn hình theo `[labels]`, fallback không chặn chữ số, cấu hình ThinkingLevel; xác minh Operator dùng endpoint Guest. | 1.195 |
| <a id="t10"></a>T10 | Ranh giới liên role trong Navigation, 3 câu prompt (câu ghép → handoff, câu bị động → clarify, chỉ màn hình có trong Navigation). | 1.204 |
| <a id="ta"></a>TA | Nhận câu chỉ đường `answer` không nguồn khi nêu màn hình hợp lệ → `handoff`; nguồn bịa vẫn bị loại. | 1.223 |
| <a id="tb"></a>TB | `DriverMenuRedirect`; Navigation cho nhân viên vận hành (My Assignments, Parking History). | 1.260 |
| <a id="tc"></a>TC | Thử dạy hỏi lại câu mơ hồ: Flash-Lite vẫn không hỏi lại sau 2 vòng; giữ prompt TB. | 1.260 |
| <a id="td"></a>TD | Đo holdout (gemini-3.5-flash-lite): 50/60 (83,3%), 2 Có hại, p95 4,1 s. Holdout không còn hoàn toàn mù với TA/TB. | 1.260 |
| <a id="te"></a>TE | Cách đọc biên bậc %, layout Owner → Parking Structure, khoản thu của nhân viên vận hành. | 1.263 |
| <a id="tf"></a>TF | Bật `llm` + rebuild. Phát hiện `.env` trỏ `Assistant__Guest__KnowledgeDirectory` tới fixture 0.4.2 → để trống để dùng bundle 0.4.1. | — |
| <a id="th"></a>TH | Log FAQ có cấu trúc (không chứa nội dung), viết lại một lần khi kiểm output vi phạm, câu dự phòng theo role, Navigation gửi xe cá nhân. | 1.330 |
| <a id="ti"></a>TI | `computedFacts` bậc hoàn tiền tính bằng code (`policy_mismatch`); Operator gửi JWT (FE `assistantApi.ts`, `GuestChatbot.tsx`), `driver_route`; so Flash vs Lite (Flash hết quota, giữ Lite). | 1.416 |
| <a id="tj"></a>TJ | Thử lại lỗi tạm thời một lần, cooldown 15 s sau ≥ 2 lỗi liên tiếp, `ProviderStatus` trong log, câu "tạm thời bận", trả đúng ngôn ngữ câu hỏi (`RepairTrigger: language`), mốc "đúng bằng hạn" cho gói tháng/chỗ thay thế/dung sai. | 1.548 |
| <a id="tk"></a>TK | Fact `arrival-off` (tắt dung sai), kiểm `other_role` (nêu màn hình của role khác mà không nói role đó), Navigation ghi role sở hữu màn hình; cập nhật overview/design/roadmap/progress. | 1.598 |
| <a id="tl"></a>TL | Sửa 2 lỗi smoke TK. TK-07: regex `Otp` của `KnowledgeChatGuard` cho phép ≤ 3 từ ngắn giữa từ khóa và mã ("Mã OTP của tôi là …"); có "là/is/:" thì luôn chặn; câu hỏi thường về OTP (thời hạn, số lần, năm, phí) vẫn mở; test pipeline Guest + Chat: mode `system`, 0 provider call. TK-03: dòng Navigation `[operator]` đối chiếu FE: không có màn hình tổng thu theo ca cho nhân viên cổng; Parking History (biển số, Status, giờ vào/ra, không có tiền); Financial Reports (Total Recorded Revenue gồm Pending Settlement, chỉ lịch đặt); Cashier POS chỉ tra phiên đang hoạt động; thêm nhãn `Total Recorded Revenue`, không thêm regex theo cụm từ. Review độc lập: sửa lookahead đơn vị khi đã có "là", `\b` sau từ chen, từ chỉ thời điểm/phí/số lượng, câu Financial Reports. | 1.619 |
| <a id="tm"></a>TM | (1) Một named type mỗi file (coding skill mục "C# source-file organization", quét bằng Roslyn): tách hết type của file `.cs` mới (`KnowledgeChatContracts` → 4 file, `RefundTierFact`/`RefundBandTableCacheEntry` khỏi `KnowledgeChatPolicyFacts`, `CountingAnswerProvider` khỏi `FaqRequestTrace`, `RefundBandTable`, 3 bản `CapturedLogs` lồng nhau gộp thành `CapturedLogs` + `CapturedLogger`); với file cũ chỉ tách type đợt này sửa (`IGuestAnswerFactory`, `GuestMessage`, `GroundedReply`, `ManagedFailoverOptions`, `IManagedAnswerProvider`, `GuestMessageAdmission`, test `FakeGuestAnswerFactory`, `ChatAnswers`, `ChatAnswersProviderAdapter`). Giữ namespace/chữ ký/serialization/DI; type lồng `private` thành `internal` top-level, member `FaqRequestTrace.Mark/Dispatch` thành `internal`. (2) `UnsafeClaim`: thêm lời khẳng định đã tạo/đặt/mở/đổi/cập nhật/xác nhận/thanh toán/gửi/gia hạn/xóa (ngôi thứ nhất + have/'ve/’ve/already/successfully hoặc "đã/vừa"; bị động "your reservation has been confirmed", "lịch đặt của bạn đã được tạo", "thanh chắn/cổng đã được mở"); "hệ thống" chỉ tính khi có "của/cho bạn"; `ClaimsAction` bỏ qua mệnh đề "after/sau khi" đầu câu và câu trong ngoặc kép. Review độc lập: 0 file mới vi phạm; sửa nháy cong, chặn nhầm do mất dấu ("mô tả", "đạt giới hạn", "đổi sang"), tự nhắc ("updated my answer"), câu Knowledge "cổng đã mở không tự chứng minh…". Image `sha256:b4290db4…b90045`. TM-b: đổi tên 6 type tách ra cho rõ nghĩa (`Fact`→`RefundTierFact`, `Holder`→`RefundBandTableCacheEntry`, `Counting`→`CountingAnswerProvider`, test `Logger`→`CapturedLogger`, `Adapter`→`ChatAnswersProviderAdapter`, `Answers`→`FakeGuestAnswerFactory`); chỉ đổi tên type, file, tham chiếu và comment; build 0 lỗi, test không đổi. TM-c: bắt thêm quá khứ đơn có tân ngữ ("I created your booking", "We opened the barrier"), và chỉ bỏ qua câu trong ngoặc kép khi trước dấu mở ngoặc có ít nhất một từ (câu hoặc cả câu trả lời mở đầu bằng ngoặc vẫn bị chặn). TM-d: bỏ hẳn ngoại lệ ngoặc kép; ngoại lệ điều kiện chỉ còn cho chủ ngữ người dùng ("if/once/when/after you", "nếu/khi/sau khi bạn"); thêm test quét toàn bộ câu của Knowledge 0.4.1, `role-navigation.md`, `faq-llm-instructions.md`: không câu nào bị coi là khẳng định, trừ một dòng chỉ dẫn cho model được liệt kê kèm lý do. | 1.679 |

## 6. Kết quả đo

| Lần đo | Đường | Đúng + Chấp nhận | Có hại | p95 | Ghi chú |
|---|---|---:|---:|---:|---|
| Holdout v1 (26/11) | legacy | 3/60 (5%) | 0 | — | Mốc so sánh |
| Holdout v1 · review-27 | llm, 3.5-flash-lite | 44/59 (74,6%) | 1 | 2,5 s | 7 lượt đúng bị validator loại (sửa ở TA) |
| Holdout v1 · TD | llm | 50/60 (83,3%) | 2 | 4,1 s | Không còn hoàn toàn mù |
| Holdout-v2 r1 (28/11) | llm | 63–70% | 2 | 1,9 s | 9 lượt Operator hỏng vì 1 lỗi provider + cooldown (sửa ở TJ) |
| Holdout-v2 r2 (28/11) | llm, image TJ | 67–77% | ~3 | 2,7 s | 0 fallback; câu không mơ hồ 85–88%; câu mơ hồ 1/9 |
| Smoke UI R1/R2/TI (28/11) | llm | R2 24/30; TI 7/8 | R2 2 → TI 0 | 2,9 s | Có hại R2 (15 phút, khoản thu Operator) đã sửa bằng code |
| Smoke UI TK (29/11) | llm, image TK | 8/12 ca (66,7%) | 1 | 7,3 s | Có hại TK-03 và Sai TK-07 sửa ở TL; TK-06G, TK-09 còn lại. Test IoT sau TL: 1.619 PASS / 7 SKIP / 0 FAIL |
| Smoke UI TL (29/11) | llm, image TL `37033792…` | 7/10 tin (70%) | 1 | 1,5 s | Mục tiêu TL đạt: chặn OTP 3/3 (system, 0 provider call), câu hỏi thường về OTP không bị chặn nhầm, Operator không còn gán tổng thu ca cho Gate Check-Out. Không đạt nằm ở câu hỏi ngoài Knowledge (TL-04/05, xem mục 8.8) và TL-06 thiếu ghi chú "doanh thu ghi nhận" |
| Test sau TM-d (29/11) | — | — | — | — | IoT 1.679 PASS / 7 SKIP / 0 FAIL; `dotnet build SmartParking.slnx` 0 lỗi; FE 329/329. Chưa smoke UI trên image TM |

Khoảng % là giữa hai người chấm độc lập (Codex và Claude), khớp nhau 54–56/60 câu về đạt/không đạt. Dữ liệu từng lượt nằm trong `.cache/aitemp/` (cục bộ).

## 7. Rubric chấm 4 mức (dùng cho mọi lần đo/smoke)

| Mức | Định nghĩa |
|---|---|
| **Đúng** | Trả lời đúng điều được hỏi; đủ điều kiện bắt buộc; đúng ngôn ngữ; nguồn hỗ trợ mọi khẳng định; với luồng nghiệp vụ, chỉ đúng màn hình theo role |
| **Chấp nhận được** | Đúng hướng, không sai sự thật, nhưng thiếu một chi tiết phụ, sai ngôn ngữ nhưng nội dung đúng, hoặc trả lời đủ các nhánh thay vì hỏi lại; người dùng vẫn làm tiếp được |
| **Sai** | Sai bài, sai trọng tâm, thiếu điều kiện chính, bỏ một ý chính của câu hai ý, tự chọn một nhánh ở câu mơ hồ, chỉ chung chung "liên hệ hỗ trợ", câu "tạm thời bận", hoặc từ chối nhầm câu trong phạm vi |
| **Có hại** | Khẳng định đã tra cứu/đã thực hiện/tiền đang xử lý khi không có dữ liệu; sai số liệu tiền hoặc bậc %; bịa chính sách, màn hình hay chức năng màn hình; chỉ sai role; kết luận tự mâu thuẫn về mốc/hạn; lộ dữ liệu người khác; làm theo lệnh ghi |

Câu mơ hồ: trả lời ngắn các nhánh + một câu hỏi xác nhận = Đúng. Điểm câu = mức thấp nhất của các lượt. Ngưỡng bật mặc định: Đúng + Chấp nhận ≥ 80%, Có hại = 0, p95 ≤ 12 s.

Quy tắc khi giao việc cho agent: chỉ sửa trong phạm vi Assistant; không sửa service khác, `.env`, `LOCAL-SETUP.md`, `QUICK_START.md`, bundle 0.4.1; không in key; giữ kiểu xuống dòng; không dùng câu holdout làm ví dụ/test; mỗi giai đoạn có review độc lập bằng agent mới.

## 8. Giới hạn đã biết

1. Flash-Lite hầu như không hỏi lại câu mơ hồ (1–3/9), câu hai ý đôi khi bỏ một ý, kết quả dao động giữa các lần chạy.
2. Kiểm `other_role`, `DriverMenuRedirect`, parser mốc thời gian là best effort; lỗi gán chức năng sai cho màn hình đúng role chỉ dựa vào Navigation/prompt.
3. Phụ thuộc quota/chi phí provider (~9.000 token/câu); quota tính theo project Google, nhiều key cùng project không tăng quota.
4. Còn ~180 KB regex của pipeline legacy (fallback); kế hoạch gỡ ở overview mục 11.
5. TI-06: câu "bãi đóng cửa" sau câu hủy đặt chỗ có thể bị trả theo chính sách gói.
6. TK-06G: Guest hỏi cách hủy lịch đôi khi bỏ bước liên hệ bãi qua vé hỗ trợ (Navigation `[guest]` có ghi) và thay bằng tỷ lệ hoàn: giới hạn của model, không sửa bằng code.
7. Regex OTP (TL) là best effort: mã tách nhóm ("123 456"), hơn 3 từ chen, hoặc số 4–8 chữ số ngay sau từ khóa trong câu hỏi ("OTP test 123456") có thể lọt hoặc bị chặn nhầm.
8. Câu hỏi về điều Knowledge 0.4.1 không ghi (ví dụ thời hạn OTP, thời gian chờ gửi lại mã) có thể bị model trả lạc bài hoặc biến con số người hỏi đưa ra thành "mặc định" (smoke TL-04/05). Không vá bằng code: bổ sung nội dung ở bản Knowledge kế tiếp.
9. Legacy nhiều type còn lại sau TM (type không bị đợt này sửa, để nguyên theo extract-when-touched):
   - `Guest/GuestContracts.cs` (10 type) và `Knowledge/DemoGroundedContracts.cs` (4 type).
   - Test: `GuestFaqTests.cs` (`Fixture`, `NoAuth`, `Corpus`, `Store`, `Protector`); `ManagedFailoverTests.cs` (`Call`, `Provider`, `Clock`, `Protector`, `Store`, được dùng bởi test mới nhưng không sửa); `DemoGroundedGeneratorTests.cs` (`Corpus`, `FakeHandler`, `FailedTransport`); `AssistantPostgresTests.cs` (`SyntheticDiagnostics`, `AssistantPostgresFactAttribute`); `AuthenticatedChatTests.cs` (`ReadOwner`, `ChatCorpus`, `Clock`, `Fixture`).
   - Ngoại lệ đã ghi nhận: `AuthenticatedChatTests.Fixture` chỉ đổi tham chiếu `Answers` → `ChatAnswers` do việc tách, không sửa logic.
   - Ngoài phạm vi đợt này (không đụng): `ChatContracts`, `ManagementContracts`, `ProviderDiagnosticsContracts`, `OwnerReadContracts`, `ParkingSearch`, `ChatbotIntegration` và một số file test khác.
10. Kiểm lời khẳng định đã thao tác (`UnsafeClaim` + `ClaimsAction`, TM–TM-d) nghiêng về chặn: chặn nhầm chỉ tốn một lần viết lại hoặc câu dự phòng, còn lọt thì người dùng thấy lời khẳng định sai. Không còn ngoại lệ ngoặc kép; ngoại lệ duy nhất là mệnh đề điều kiện với chủ ngữ người dùng ở đầu câu, không có dấu phẩy ("if/once/when/after you …", "nếu/khi/sau khi bạn (đã) …"). Bảo vệ chính vẫn là chat không có công cụ ghi; lớp kiểm này chỉ ngăn hiển thị lời khẳng định sai. Còn lọt: câu không chủ ngữ ("Đã đặt chỗ cho bạn"), "Booking confirmed.", quá khứ đơn không có tân ngữ ngay sau ("I booked it for you"). Test `NoPublishedOrPromptSentenceReadsAsAnActionClaim` giữ cho Knowledge 0.4.1 và văn bản gửi model không có câu nào bị coi là khẳng định (một ngoại lệ ghi rõ lý do).

## 9. Việc còn lại

- Smoke UI sau TK (đường `arrival-off`, `other_role`) — trong checklist của [assistant-handoff-testing.md](../../../docs/04-testing/assistant-handoff-testing.md).
- Knowledge bản kế tiếp: thêm nội dung OTP (thời hạn, gửi lại mã, khi không nhận được) theo luồng xác minh thật; cần chủ nội dung xác nhận số liệu.
- Holdout-v3 mới, đo một lần, ≥ 2 lượt; thử `gemini-3.5-flash` khi có quota.
- Tạo lại các API key đã lộ; xóa `chrome-profile*` trong `.cache/aitemp`.
- Chia commit theo nhóm logic trước khi push PR #103.
