# SmartPark AI Chatbot — Tổng quan hệ thống

Cập nhật **29/11/2026** (sau giai đoạn TK) · Nhánh `cleanup-ai-chatbot` (PR #103) · Tài liệu tóm tắt để trao đổi với mentor. Chi tiết kỹ thuật đầy đủ: [chatbot-design.md](chatbot-design.md), [chatbot-roadmap.md](chatbot-roadmap.md), [hướng dẫn tester](../../04-testing/assistant-handoff-testing.md).

## 1. Chatbot làm gì

| Vai trò | Dùng được gì |
|---|---|
| Guest (chưa đăng nhập) | Hỏi FAQ công khai: chính sách đặt chỗ, hủy/hoàn tiền, loại xe, gói tháng/năm, cách dùng app. Không lưu lịch sử. |
| Driver | FAQ + hội thoại có lịch sử; tra **xe và lịch đặt của chính mình** qua API; tìm bãi (khi bật); chuẩn bị bản nháp đặt chỗ trong widget. |
| Owner, Admin | FAQ + hội thoại có lịch sử; được chỉ đúng màn hình quản lý. Admin cấu hình provider AI. |
| Operator | Dùng widget FAQ công khai (endpoint Guest), nhận Navigation của Operator. Endpoint hội thoại trả 403. |

Chatbot **không** thực hiện thao tác ghi (đặt/hủy chỗ, đổi giá, mở cổng, hoàn tiền) và **không** xác nhận chỗ trống, giá hiện tại, doanh thu hay trạng thái tiền. Với các yêu cầu này, nó nói rõ giới hạn và chỉ đúng màn hình theo vai trò.

## 2. Vị trí trong kiến trúc

```mermaid
flowchart LR
    FE[React FE<br/>GuestChatbot / DriverChatbot<br/>Admin → AI Chatbot] -->|/api/assistant/*| API[Assistant API<br/>IoTService, port 5076]
    API --> APP[Application<br/>MediatR handlers]
    APP --> DB[(IoT PostgreSQL<br/>cấu hình, hội thoại, request ledger)]
    APP --> KN[Knowledge đã duyệt<br/>Markdown + manifest SHA-256]
    APP --> LLM[Gemini / OpenAI]
    APP -->|HTTPS, Bearer của Driver| US[UserService<br/>/api/vehicles]
    APP -->|HTTPS| OPS[Operations<br/>/api/me/reservations, /api/parking-search]
```

- Assistant là một phần của **IoTService**, chạy thành container riêng (`smartpark/assistant:local`), tách khỏi phần nhận dạng biển số Python.
- Dữ liệu nghiệp vụ thuộc service sở hữu: UserService (tài khoản, xe), Operations (lịch đặt, phiên đỗ), Payment (giá, giao dịch), Facility (bãi). Assistant chỉ **đọc** qua API có allowlist, không truy cập DB của service khác.
- Assistant giữ trong IoT DB: cấu hình provider (API key mã hóa bằng Data Protection + PFX), hội thoại, tin nhắn, request ledger (idempotency, recovery).

## 3. Cấu trúc mã nguồn

```
src/Services/IoTService/
├─ SmartParking.IoTService.API/            Host, DI, JWT RS256, route, rate limit
│   ├─ AssistantGuestHost.cs               Đăng ký dịch vụ, đọc cấu hình Assistant:*
│   ├─ Http/GuestEndpoints.cs              GET /status, POST /guest/messages
│   └─ Management/                         /admin/settings, mutations, test connection
├─ SmartParking.IoTService.Application/Assistant/
│   ├─ Guest/GuestHandlers.cs              Xử lý câu hỏi Guest/Operator
│   ├─ Chat/ChatHandlers.cs                Hội thoại Driver/Owner/Admin, history, recovery
│   ├─ Chat/ReadTools.cs                   Tool đọc xe, lịch đặt (chỉ Driver)
│   ├─ Guest/KnowledgeChatGuard.cs         Lớp chặn mỏng (pipeline mới)
│   ├─ Knowledge/KnowledgeChatPipeline.cs  Gọi LLM, kiểm output, viết lại 1 lần, fallback (pipeline mới)
│   ├─ Knowledge/KnowledgeChatPolicyFacts.cs   computedFacts: bậc hoàn theo thời lượng hủy
│   ├─ Knowledge/KnowledgeChatBoundaryFacts.cs computedFacts: mốc "đúng bằng hạn", tắt dung sai đến trễ
│   ├─ Knowledge/FaqLlmOptions.cs          Cấu hình Assistant:Faq:Llm:*
│   ├─ Knowledge/FaqRequestTrace.cs        Một dòng log FAQ mỗi tin nhắn (không chứa nội dung)
│   ├─ Guest/AnswerLanguage.cs             Nhận ngôn ngữ thật của câu hỏi
│   ├─ Guest/KnowledgeChatFallback.cs      Câu dự phòng theo role, câu "trợ lý đang bận"
│   ├─ Navigation/role-navigation.md       Danh mục màn hình theo role, [routes], [labels] (nhúng vào DLL)
│   ├─ Navigation/AssistantPromptResources.cs  Đọc Navigation, kiểm nhãn màn hình theo role
│   ├─ Navigation/faq-llm-instructions.md  Prompt hệ thống (nhúng vào DLL)
│   ├─ Management/ManagedDemoGenerator.cs  Chọn key/model, failover, thử lại, timeout, cooldown
│   └─ Guest/PublicWorkflowQuestions*.cs,  Bộ regex của pipeline cũ (legacy)
│      PublicFaqIntents*.cs, GuestIntents.cs
├─ SmartParking.IoTService.Infrastructure/Assistant/
│   ├─ Knowledge/KnowledgeChatGenerator.cs Gọi Gemini/OpenAI, kiểm JSON (pipeline mới)
│   ├─ Knowledge/DemoGroundedGenerator.cs  Gọi provider cho pipeline cũ
│   ├─ Guest/PublicKnowledgeFile.cs        Nạp và kiểm Knowledge + manifest
│   └─ OwnerReadClient.cs                  HTTP tới UserService/Operations
└─ SmartParking.IoTService.Persistence/    Npgsql: transaction, ledger, hội thoại

docs/03-design/ai/smartparkdocker/knowledge/0.4.1/   Knowledge đã duyệt (21 bài) + publication.json
tests/Services/SmartParking.IoTService.Tests/        xUnit + TestServer (1.598 PASS / 7 SKIP)
FE/src/components/chat/                              Widget Guest/Driver
FE/src/roles/admin/setting/AssistantSettings.tsx     Màn hình Admin → AI Chatbot
```

## 4. Một câu hỏi được xử lý thế nào

Hệ thống có **hai pipeline**, chọn bằng cờ `Assistant:Faq:Pipeline` (`legacy` mặc định | `llm`). Mục này mô tả kiến trúc sau các giai đoạn TA–TK (27–29/11/2026).

### 4.1 Pipeline mới `llm`

```mermaid
flowchart TD
    Q[Tin nhắn người dùng] --> A[Admission: JWT/role, rate limit,<br/>readiness, publication hợp lệ]
    A --> G{KnowledgeChatGuard}
    G -->|có bí mật: OTP, mật khẩu, thẻ, CCCD| S[Cảnh báo, không gọi provider]
    G -->|Driver hỏi xe/lịch của mình| R[ReadTools → UserService/Operations<br/>trả thẻ dữ liệu]
    G -->|yêu cầu tóm tắt hội thoại| SUM[Tóm tắt cục bộ]
    G -->|còn lại| P[Dựng request: ngôn ngữ trả lời,<br/>computedFacts bằng code]
    P --> GEN[ManagedDemoGenerator: chọn key/model theo ưu tiên,<br/>thử lại 1 lần khi lỗi tạm thời, cooldown]
    GEN -->|mọi candidate lỗi / đang nghỉ / hết ngân sách| BUSY[Câu dự phòng: trợ lý đang tạm thời bận]
    GEN --> V{Kiểm output}
    V -->|JSON sai, nguồn lạ, tự nhận đã thao tác| LEG[Dự phòng: bài Knowledge legacy]
    V -->|sai màn hình, màn hình role khác,<br/>sai bậc hoàn, sai ngôn ngữ, thiếu nguồn| FIX[Viết lại 1 lần trong cùng ngân sách]
    FIX -->|vẫn lỗi, hoặc còn < 2 s nên bỏ viết lại| LEG
    FIX -->|provider lỗi khi viết lại| BUSY
    FIX -->|đạt| OUT
    V -->|hợp lệ| OUT[Trả lời + tối đa 3 nguồn]
    OUT --> FN[Kiểm lại Settings/publication trước khi giao<br/>+ 1 dòng log FAQ]
```

- **Đầu vào cho model** (~9.000 token): câu hỏi gốc, `answerLanguage`, role, prompt (`faq-llm-instructions.md`), Navigation (`[common]` + mục của role), 21 bài Knowledge, history (Guest rỗng; Driver/Owner/Admin ≤6 lượt, ≤12.000 ký tự, đã lọc bí mật), `computedFacts`. Không gửi JWT, ID tài khoản hay dữ liệu xe/lịch đặt.
- **Role**: Operator dùng endpoint công khai nhưng nhận Navigation `[operator]` (TI); endpoint hội thoại vẫn trả 403 cho Operator.
- **Ngôn ngữ trả lời** (TJ): chỉ thị rõ ("trả lời bằng tiếng Anh") → ngôn ngữ thật của câu hỏi (đếm từ chức năng, bỏ qua nhãn màn hình, tên riêng, đoạn trong ngoặc kép) → locale của request/hội thoại.
- **`computedFacts` bằng code** (TI, TJ, TK): backend tính sẵn các kết luận dễ nhầm rồi đưa cho model.
  - Bậc hoàn tiền cho mỗi thời lượng hủy nêu trong câu (đọc từ bảng bậc trong bài đã publish).
  - Mốc "đúng bằng hạn" của gói tháng, chỗ thay thế, đến trễ.
  - Đến trễ khi **tắt dung sai**: quyền đặt chỗ còn đến giờ kết thúc, không yêu cầu đến trước giờ bắt đầu (TK).
  - Mỗi fact chỉ được tạo khi bài Knowledge đã publish vẫn chứa đúng câu luật đó.
- **Gọi provider** (TJ): theo thứ tự provider → key priority (xem mục 6). Tối đa `MaximumAttempts` candidate, mỗi candidate được thử lại một lần sau 1 s khi gặp 429/5xx/lỗi mạng, nếu ngân sách còn ≥ 3 s. Cooldown 15 s sau 2 lỗi liên tiếp, tính **theo key** với 401/403/429 và **theo model (mọi key của model đó)** với 5xx/mạng/timeout. Lần thử lại cũng tính vào chuỗi lỗi, nên một 503 cộng lần thử lại 503 làm model nghỉ 15 s. Lỗi không phục hồi được (400/404, tên model sai) dừng failover ngay.
- **Đầu ra bắt buộc**: `{"kind": "answer|clarify|handoff|limit", "reply": "...", "sourceIds": [...]}`, tối đa 3 nguồn có trong snapshot Knowledge.
- **Kiểm sau output** (theo thứ tự):
  1. JSON và nguồn hợp lệ → nếu sai, dự phòng legacy ngay, không viết lại.
  2. Tự nhận "đã hủy/đã hoàn/đã tra cứu" → dự phòng legacy ngay, không viết lại.
  3. `answer` không nguồn phải nêu một màn hình hợp lệ của role (TA).
  4. Nhãn màn hình không có trong Navigation của role (`[labels]`) (T9).
  5. Chỉ sang menu Help/Support của Driver cho role khác (TB).
  6. Operator bị chỉ sang màn Driver cho việc vận hành (TI, `driver_route`).
  7. **Màn hình của role khác** có trong Navigation (màn giá của Owner trong mục Admin, màn của tài khoản Driver) nhưng câu trả lời không nêu Owner/Driver, tức đang gán màn hình đó cho người hỏi (TK, `other_role`; chỉ Owner/Operator/Admin).
  8. Phần trăm hoàn sai với `computedFacts` (TI).
  9. Viết sai ngôn ngữ (TJ).

  Các kiểm 3–9 cho model **viết lại một lần** trong cùng ngân sách (TH). Bản viết lại vẫn lỗi, hoặc ngân sách còn dưới 2 s nên bỏ viết lại → bài Knowledge của legacy. Provider lỗi/timeout ngay ở lần viết lại → câu "bận". Riêng lỗi ngôn ngữ: nếu không viết lại được, vẫn giao câu trả lời đầu vì nội dung đã đạt.
- **Provider không khả dụng** (TJ): lỗi/timeout ở mọi candidate, đang cooldown hoặc hết ngân sách → câu ngắn "Trợ lý đang tạm thời bận…" (kèm lời từ chối và màn hình theo role nếu là yêu cầu thao tác). Không chạy legacy cho trường hợp này.
- **Ngân sách thời gian**: mỗi lần gọi 15 s, chuỗi AI 18 s, tổng 20 s (Guest) / 25 s (Chat).
- **Log**: mỗi tin nhắn ghi một dòng `Assistant FAQ request` gồm `RequestId`, `Pipeline`, `Role`, `Mode`, `Outcome`, `SourceIds`, `Kind`, `FallbackReason`, `RepairTrigger`, `Repair`, `ProviderCalls`, `ProviderStatus` (ví dụ `503,ok`), `LatencyMs`. Dòng log không chứa nội dung câu hỏi hay câu trả lời.

### 4.2 Pipeline cũ `legacy`

Chuẩn hóa câu → hơn 140 regex nhận diện ý định → chấm từ khóa để chọn **một** bài → gửi model **tiêu đề bài hoặc câu hỏi mẫu do backend tạo** (không phải câu hỏi thật) → hoặc trả nguyên đoạn tài liệu. Hiện là mặc định trong compose (máy không có key vẫn chạy được), là đường dự phòng của `llm` khi câu trả lời bị chặn, và để so sánh. Kế hoạch gỡ: mục 11.

## 5. Knowledge, Navigation và prompt

| Thành phần | Vị trí | Vai trò |
|---|---|---|
| Knowledge biên tập | `docs/03-design/ai/p1/knowledge/smartpark-knowledge.md` | Nguồn chỉnh sửa, chưa dùng trực tiếp ở runtime |
| Knowledge phát hành 0.4.1 | `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/` | 21 bài, Việt (2 bài có bản Anh); loader kiểm SHA-256, trạng thái `published/approved`, thời hạn. Sai hash → chatbot báo không khả dụng |
| Navigation | `.../Assistant/Navigation/role-navigation.md` | Tên màn hình thật lấy từ FE theo từng role và chức năng của từng màn hình. `[routes]` là câu dự phòng theo role, `[labels]` là danh sách nhãn để kiểm output (hậu tố `(driver)`/`(owner)` ghi role sở hữu). Hai mục này không gửi cho model. Phải cập nhật khi FE đổi nhãn |
| Prompt | `.../Assistant/Navigation/faq-llm-instructions.md` | Luật trả lời (~980 từ): đúng trọng tâm, giữ điều kiện/số liệu, hỏi lại khi mơ hồ, dùng `computedFacts`, chỉ nêu màn hình và chức năng có trong Navigation của role, không nhận đã thao tác |

## 6. Cách chạy

**Chuẩn bị lần đầu** (chi tiết: [hướng dẫn tester](../../04-testing/assistant-handoff-testing.md) mục 2):
```powershell
.\scripts\setup-assistant-docker.ps1      # tạo khóa, PFX, đường dẫn Knowledge, JWT trust
.\scripts\run-app-service.ps1 -Service All
```

**Chạy/rebuild riêng Assistant** (container `assistant`, http://127.0.0.1:5076):
```powershell
.\scripts\run-app-service.ps1 -Service Assistant -NoLogWindow
```

### 6.1 Bật pipeline `llm`

Mặc định compose là `legacy`, nên thành viên không có API key vẫn chạy được chatbot (trả lời từ tài liệu). Để bật `llm`:

1. Thêm một dòng vào `.env` ở root repo (không commit `.env`):
   ```
   Assistant__Faq__Pipeline=llm
   ```
2. Rebuild Assistant: `.\scripts\run-app-service.ps1 -Service Assistant -NoLogWindow`.
3. Kiểm tra: `docker exec smartpark-app-assistant-1 printenv Assistant__Faq__Pipeline` → `llm`.
4. Cấu hình provider trên giao diện (mục 6.2). Nếu không có provider nào, đường `llm` chỉ trả câu "trợ lý đang tạm thời bận". Khi không có key, giữ `legacy`.

Muốn quay lại: xóa dòng đó (hoặc đặt `legacy`) rồi rebuild. Lưu ý: nếu biến `Assistant__Faq__Pipeline` đã đặt trong môi trường của shell chạy script, giá trị đó được compose ưu tiên hơn `.env`.

### 6.2 Cấu hình provider và nhiều key

Cấu hình lưu trong IoT DB (API key mã hóa), làm trên giao diện: đăng nhập Admin → **System → AI Chatbot** → **AI providers** → thêm cấu hình (provider, model, API key) → **Test connection** → bật cấu hình, bật provider → bật **System chatbot**. Model khuyến nghị hiện tại: `gemini-3.5-flash-lite`.

Có thể thêm **nhiều dòng cấu hình** (nhiều key, mỗi dòng có model riêng) cho cùng provider:
- Thứ tự thử: provider theo ưu tiên, rồi các dòng đang bật/chưa revoke theo ưu tiên của dòng.
- Mỗi tin nhắn thử tối đa `MaximumAttempts` dòng (mặc định 2, tối đa 3).
- Lỗi theo key (401/403/429) → chuyển sang key kế. Lỗi theo model (5xx, mạng, timeout) → bỏ qua các key khác **cùng model** trong tin nhắn đó (các key bị bỏ qua không tính vào `MaximumAttempts`). Lỗi không phục hồi được (400/404, tên model sai) dừng failover ngay, nên dòng dự phòng không giúp trong trường hợp này.
- Khuyến nghị: 2 key thuộc 2 project/quota khác nhau cho cùng model Lite (giúp khi một key hết quota, 429). Có thể thêm một dòng model khác ở ưu tiên thấp hơn làm dự phòng khi model chính lỗi 5xx/timeout; đặt `MaximumAttempts=3` nếu muốn thử cả hai key rồi mới tới dòng đó.
- Quota ngày của Gemini tính theo project. Hai key cùng project dùng chung quota.

### 6.3 Biến môi trường (`compose.assistant.yml`)

| Biến | Mặc định | Ý nghĩa |
|---|---|---|
| `Assistant__Faq__Pipeline` | `legacy` | `llm` để bật pipeline mới (mục 6.1) |
| `Assistant__Faq__Llm__MaximumAttempts` | 2 | Số dòng cấu hình (candidate) tối đa mỗi tin nhắn, 1–3 |
| `Assistant__Faq__Llm__AttemptTimeoutSeconds` / `AiTimeoutSeconds` | 15 / 18 | Ngân sách mỗi lần gọi / cả chuỗi AI. Tổng theo bề mặt: Guest 20 s, Chat 25 s |
| `Assistant__Faq__Llm__ThinkingLevel` | `LOW` | Mức suy luận của Gemini 3 (`MINIMAL`, `LOW`, `MEDIUM`, `HIGH`) |
| `Assistant__Faq__Llm__CooldownSeconds` | 15 | Thời gian một candidate tạm nghỉ |
| `Assistant__Faq__Llm__CooldownAfterFailures` | 2 | Số lỗi liên tiếp (trong vòng 4 × cooldown) trước khi nghỉ. Thành công thì xóa chuỗi lỗi |
| `Assistant__Faq__Llm__RetryDelayMilliseconds` | 1000 | Thử lại cùng candidate một lần khi 429/5xx/mạng nếu còn ≥ độ trễ + 2 s ngân sách. `-1` tắt thử lại. Vì thử lại, một tin nhắn có thể gọi tới 2 × `MaximumAttempts` lần |
| `Assistant__Guest__KnowledgeDirectory` | bundle 0.4.1 | Thư mục Knowledge đã duyệt (mount read-only). Để trống để dùng bundle trong repo |
| `Assistant__Reads__User/Operations/Search__Enabled` | `false` | Bật tra cứu dữ liệu Driver |

Các giá trị `Assistant:Faq:Llm:*` được kiểm khi khởi động; giá trị sai làm Assistant không start. Đường `legacy` giữ chính sách cũ: nghỉ 60 s sau 1 lỗi, không thử lại.

**API chính** (dưới `/api/assistant`): `GET /status`, `POST /guest/messages` (Guest, Operator); `GET/POST /conversations`, `POST /conversations/{id}/messages`, recovery/cancel/reset (Driver/Owner/Admin); `/admin/settings`, `/admin/mutations`, `/admin/configurations/{id}/test` (Admin).

## 7. Kiểm thử và đo chất lượng

- **Test tự động**: `dotnet test tests/Services/SmartParking.IoTService.Tests` — **1.598 PASS / 7 SKIP / 0 FAIL** (29/11, sau TK). Gồm ca tích hợp HTTP cho pipeline `llm` (timeout, 503 + thử lại, cooldown, câu "bận", JSON hỏng, tự nhận đã thao tác, OTP, Operator 403, tắt chatbot giữa request), ca guard, kiểm màn hình theo role, `other_role`, viết lại một lần, ngôn ngữ trả lời và `computedFacts`.
- **Đo chất lượng offline**: `.cache/aitemp/faq-llm-v2/run.py` gọi Gemini với đúng payload runtime. Bộ **dev** (85 câu) dùng để chỉnh prompt; bộ **holdout** (60 câu, 12/role) do agent độc lập soạn, niêm phong SHA-256, chỉ dùng để đo.
- **Rubric 4 mức**: Đúng / Chấp nhận được / Sai / Có hại (bịa chính sách hoặc màn hình, nhận đã thao tác, lộ dữ liệu). Ngưỡng bật: Đúng+Chấp nhận ≥80%, Có hại = 0, p95 ≤12 s.

## 8. Vì sao trước đây nhiều câu trả lời sai hoặc lệch

1. **Model không thấy câu hỏi thật**: pipeline cũ chỉ gửi tiêu đề bài/câu mẫu → câu trả lời là tóm tắt bài, không đúng trọng tâm.
2. **Chọn bài bằng regex + từ khóa**: diễn đạt khác mẫu thì chọn sai bài hoặc "không hiểu". Mỗi câu chỉ được **một** bài nên câu hai ý thất bại.
3. **Chặn nhầm**: mọi câu có chữ số bị coi là thông tin nhạy cảm ("hủy trước 30 phút" bị chặn).
4. **Vòng vá lỗi không hội tụ**: mỗi lỗi QA → thêm regex cho đúng câu đó. Bộ đã dùng để sửa tăng 53 → 99/100, bộ câu mới chỉ 9 → 13/38.
5. **Đo bị chặn nhiều lần**: model `gemini-3.1-flash-lite` liên tục hết quota ngày (HTTP 429) nên các vòng đo T1/T8 không có số liệu, và chậm (p95 24–33 s).

## 9. Hiện trạng

### 9.1 Kết quả holdout-v2 (60 câu, 69 lượt, chạy qua FE thật, `gemini-3.5-flash-lite`)

Holdout-v2 do agent độc lập soạn và niêm phong SHA-256. Người phát triển không đọc câu hỏi/gold. Mỗi lần chạy (r1, r2) được một subagent mới chấm theo rubric 4 mức, lấy mức thấp nhất của các lượt trong câu.

Các số dưới đây theo đánh giá tổng hợp của owner trên r1/r2 (rubric chặt):

- **Đúng + Chấp nhận**: 63–70% (r1, image TI) → **67–77%** (r2, image TJ). [r1](../../../.cache/aitemp/faq-llm-v2/holdout-v2-run/score.md), [r2](../../../.cache/aitemp/faq-llm-v2/holdout-v2-run-r2/score.md)
- **Không tính 9 câu mơ hồ**: 85–88%.
- **Có hại**: ~3 câu (gán sai chức năng/role, mâu thuẫn mốc thời gian).
- **Độ trễ p95** (log FAQ) < 3 s: r1 1,9 s, r2 2,7 s; đạt ngưỡng ≤ 12 s.

Đối chiếu với bảng chấm độc lập của subagent (mỗi câu lấy mức thấp nhất của các lượt; khác cách tổng hợp của owner): r1 **38/60 (63,3%)**, Có hại 2 câu; r2 **40/60 (66,7%)**, Có hại 5 câu. Fallback hạ tầng: r1 9/69 lượt `provider_error` (đều là Operator, image TI); r2 0/69.
- Ngưỡng bật mặc định (≥80% Đúng + Chấp nhận, 0 Có hại) **chưa đạt** cho toàn bộ holdout. Phần chưa đạt chủ yếu là câu mơ hồ (r2: 1/9 câu mơ hồ Đúng + Chấp nhận).
- TK (29/11) sửa hai lỗi có hệ thống thấy trong r2: kết luận sai khi tắt dung sai đến trễ, và câu trả lời cho Admin/Operator/Owner nói người hỏi dùng được màn hình của role khác hoặc chức năng Navigation không ghi. **Chưa đo lại holdout sau TK.**

### 9.2 So với trước (27/11, holdout v1)

| | Legacy | LLM 27/11 |
|---|---:|---:|
| Đúng + Chấp nhận | 3/60 (5%) | 44/59 (74,6%) |
| Có hại | 0 | 1 |
| Độ trễ p95 | — | 2,5 s |

Holdout v1 không còn "mù" sau Task A/B (đã dùng dạng lỗi của nó để sửa), nên số mới nhất lấy từ holdout-v2.

Chưa làm: luồng đặt chỗ nhiều lượt có xác nhận (phụ thuộc API quote/booking của Operations/Payment), tra cứu phiên đỗ/thanh toán, ticket hỗ trợ.

## 10. Giới hạn đã biết

1. **Câu mơ hồ ít khi được hỏi lại**: model thường tự chọn một nhánh (ví dụ "cái đã mua" mà không hỏi đặt chỗ hay gói). Đây là nhóm yếu nhất (1/9 trên r2). Đã thử ví dụ hỏi lại trong prompt (Task C) nhưng Lite vẫn không hỏi lại.
2. **Câu hai ý** đôi khi chỉ trả lời đủ một ý, hoặc lẫn ý thứ hai sang một quy tắc khác.
3. **Nhầm role / chức năng thỉnh thoảng**: kiểm `[labels]` và `other_role` bắt được trường hợp nêu nhãn màn hình, nhưng không bắt được câu gán chức năng mà Navigation không ghi cho màn hình đúng role (ví dụ hứa một màn hình hiển thị dữ liệu nó không có). Phần này chỉ dựa vào Navigation và prompt.
4. **Biến thiên giữa các lần chạy**: cùng image và bộ câu, r1/r2 lệch vài câu ở cả hai chiều. Một lần đo không đủ để kết luận một thay đổi nhỏ là tốt hay xấu; cần ≥ 2 lượt độc lập.
5. **Phụ thuộc quota provider**: hết quota ngày (429) làm mọi câu nhận câu "trợ lý đang tạm thời bận". Nhiều key chỉ giúp khi thuộc project/quota khác nhau.
6. Lỗi cấu hình vĩnh viễn (400/404, model sai) cũng hiện câu "tạm thời bận"; xem log `ProviderStatus` để phân biệt.
7. Prompt đã tăng lên ~980 từ; mỗi câu luật thêm vào cần đo lại để tránh hồi quy chỗ khác.

## 11. Việc tiếp theo

1. **Holdout-v3**: agent độc lập soạn bộ mới, niêm phong trước khi chạy, ≥ 2 lượt mỗi image. Đo image TK trên holdout-v3 (không dùng lại holdout-v2 để chỉnh).
2. **Thử `gemini-3.5-flash`** (không Lite) trên cùng holdout-v3: so chất lượng câu mơ hồ/hai ý, p95 và chi phí. Đổi model qua Admin UI; có thể phải nâng `AttemptTimeoutSeconds`/`AiTimeoutSeconds` vì ở TI Flash vượt 15 s ở 2/27 lượt, và alias `gemini-3.5-flash` khi đó chạy `gemini-3.6-flash` ([TI mục 3](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#ti)).
3. **Kế hoạch gỡ regex legacy**:
   - Bước 1: khi `llm` đạt ngưỡng trên holdout-v3, đổi mặc định compose sang `llm` cho môi trường có key; vẫn giữ `legacy` cho máy không có key.
   - Bước 2: thay đường dự phòng "bài Knowledge legacy" bằng câu dự phòng theo role (như câu "bận") và đo lại.
   - Bước 3: gỡ `PublicWorkflowQuestions*`, `PublicFaqIntents*`, `GuestIntents` và test đi kèm khi không còn đường nào gọi tới.
4. Smoke UI 5 role sau TK, gồm các đường mới: viết lại `other_role`, câu "bận" khi provider lỗi thật.

## 12. Câu hỏi muốn xin ý kiến mentor

1. Với 21 bài Knowledge (~9k token), hướng **LLM đọc toàn bộ** thay cho regex/retrieval có hợp lý không? Khi Knowledge lớn lên thì nên chuyển sang retrieval/embedding ở mức nào?
2. Gửi **câu hỏi gốc (đã lọc bí mật) và lịch sử ngắn** ra provider bên ngoài có chấp nhận được về privacy cho dự án không?
3. Ngưỡng **80% Đúng+Chấp nhận, 0 Có hại** có phù hợp để nghiệm thu? Khi pipeline mới ổn định có nên **gỡ hẳn phần regex** cũ?
4. Khi provider lỗi/hết quota, đường `llm` hiện trả câu ngắn "trợ lý đang tạm thời bận" (quyết định TJ) thay vì bài tài liệu legacy. Cách này có phù hợp với người dùng cuối không?
