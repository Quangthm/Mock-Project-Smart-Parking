# AIChatbot — Thiết kế và vận hành

Cập nhật tổ chức tài liệu ngày **17/11/2026**; đường `llm` cập nhật **29/11/2026** (SPARK-273 TA–TK). Tài liệu mô tả triển khai đang có trong checkout và ranh giới chức năng. Phạm vi nghiệm thu từng môi trường nằm trong [hướng dẫn tester](../../04-testing/assistant-handoff-testing.md), công việc còn mở nằm trong [roadmap](chatbot-roadmap.md).

## 1. Thành phần và quyền sở hữu

```mermaid
flowchart TD
    FE[React widgets và Admin Settings] --> API[IoT Assistant API]
    API --> App[Application handlers]
    App --> DB[Persistence PostgreSQL IoT]
    App --> Public[Infrastructure knowledge và provider]
    Public --> Corpus[Markdown và publication manifest]
    Public --> AI[Gemini hoặc OpenAI]
    App --> Reads[HTTPS owner read adapters]
    Reads --> User[UserService vehicles]
    Reads --> Ops[Operations reservations và search]
    Ops --> Facility[Facility public catalogue]
    Ops --> Payment[Payment discovery pricing]
```

Assistant có bốn assembly trong `src/Services/IoTService`: API, Application, Infrastructure và Persistence. API chịu trách nhiệm host/DI/JWT/route, Application điều phối MediatR và vòng đời yêu cầu, Infrastructure thực hiện HTTP/knowledge/mã hóa, Persistence dùng Npgsql cho transaction và ledger. Python LPR/camera là runtime riêng, không tham gia trả lời FAQ.

UserService sở hữu Account và xe. Facility sở hữu bãi, cấu trúc và catalogue công bố. Operations sở hữu reservation/allocation/session và điều phối tìm bãi. Payment sở hữu bảng giá, tính phí và payment order. Assistant giữ cấu hình AI, credential mã hóa, receipt quản trị/test connection, conversation, message, request và tool-run ledger trong IoT DB.

Khóa Data Protection, PFX và mật khẩu phải được giữ cùng DB để đọc lại credential/cursor sau restart hoặc restore. Quy trình setup và các đường dẫn root-relative thuộc [handoff tester](../../04-testing/assistant-handoff-testing.md#2-chuẩn-bị-môi-trường).

## 2. Vai trò, xác thực và dữ liệu gửi provider

| Vai trò | Chức năng hiện có | Quyền dữ liệu |
| --- | --- | --- |
| Guest | FAQ công khai, hướng dẫn đăng nhập khi cần dữ liệu riêng | Không có lịch sử bền vững hoặc tool Account |
| Driver | FAQ, chat hiện tại, history/reset/recovery, read tool theo capability, bản nháp trong widget | Xe và lịch đặt của chính Account |
| Admin | FAQ và chat riêng, Admin Settings quản trị provider | Chat không có read tool Driver |
| Business/Owner | FAQ, chat riêng, history/reset | Chat chưa đọc doanh thu hay dữ liệu kinh doanh |
| Operator | Widget FAQ công khai khi khả dụng | API hội thoại bảo vệ trả 403 |

JWT RS256 được xác minh bằng public key tin cậy, issuer, audience, lifetime và claim bắt buộc. Account lấy từ `account_id`, role lấy từ token đã kiểm. Resource khác Account trả 404. TOKEN freshness giữ giới hạn stale-claim đã duyệt tới khi token hết hạn. Luồng owner có yêu cầu admission/freshness riêng theo [ADR authorization](../../02-architecture/architecture-decisions/authorization-freshness-and-current-access.md) và [operation classification](../../01-requirements/srs/authorization-operation-classification.md).

Ngày **26/11/2026**, owner Assistant quyết định cho nhánh `llm` gửi câu hỏi gốc đã qua guard tới provider. Payload gồm role, ngôn ngữ trả lời, Navigation theo role, toàn bộ bài Knowledge đã công bố và tối đa sáu lượt hoàn tất gần nhất với tổng tối đa 12.000 ký tự cho Driver, Owner và Admin. Mỗi lượt chỉ có văn bản câu hỏi và câu trả lời, theo thứ tự cũ đến mới. Guard loại khỏi history các lượt có bí mật nhận diện được ở một trong hai phía.

Guest xử lý từng request độc lập và gửi history rỗng. Sau đăng nhập, widget chỉ chuyển ý định vào ô soạn để người dùng tự gửi. Payload FAQ không có trường JWT, ID Account/User do backend cấp, card hay payload trả về từ owner read. Với `legacy`, provider vẫn nhận bài public đã chọn và câu hỏi giới hạn theo quy tắc trước đây.

<a id="knowledge-and-faq"></a>

## 3. Knowledge và xử lý FAQ

Nguồn biên tập duy nhất là [smartpark-knowledge.md](p1/knowledge/smartpark-knowledge.md). Bản nháp 0.4.2 có mục lục đánh số và các mục FAQ Việt–Anh theo mã ý định. Các giá trị mặc định khai báo chung được điền vào bản phát hành trước khi băm. Bundle local/QA 0.4.1 có nội dung tiếng Anh cho `vehicle-guide` và `booking-guide`.

Docker local/QA mặc định dùng nguyên cặp `smartpark-knowledge.md` và [`publication.json`](smartparkdocker/knowledge/0.4.1/publication.json) trong `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/`. Docker mount thư mục ở chế độ chỉ đọc. `Assistant__Guest__KnowledgeDirectory` có thể chọn một cặp được duyệt cho môi trường khác. Đường dẫn bundle mặc định tính từ root repo, đường dẫn tương đối do môi trường tự cấu hình tính từ thư mục chứa `.env`. Khóa, chứng chỉ và keyring local nằm dưới `.cache/assistant-docker`.

Docker Demo cũng dùng bản Knowledge đã công bố để nội dung mẫu chưa được điền giá trị trong tệp biên tập không xuất hiện trong câu trả lời.

Ngày 2026-11-20, người yêu cầu dự án duyệt đưa nguyên cặp publication 0.4.1 lên repo để team QA kiểm thử. Phạm vi chia sẻ là kiểm thử local/QA. Dùng nguyên bytes của hai tệp để giữ SHA-256 và dấu vết phê duyệt ban đầu.

Mở [nguồn biên tập](p1/knowledge/smartpark-knowledge.md) khi cần theo các liên kết đối chiếu nghiệp vụ. Các liên kết tương đối trong bản phát hành được giữ nguyên cùng nội dung đã duyệt để bảo toàn hash.

Khi phát hành bản mới, Admin duyệt phiên bản từ nguồn biên tập. Deployment operator dùng `scripts/setup-assistant-docker.ps1 -PublishKnowledge` với thông tin phê duyệt thực để tạo hai file trong thư mục xuất riêng. Với bản local/QA dùng chung, lưu nguyên cặp dưới `smartparkdocker/knowledge/<version>/` và cập nhật mặc định sau khi kiểm SHA-256. Git giữ nguyên byte của hai file phát hành. Bộ mặc định phục vụ setup local/QA theo phạm vi đã duyệt. [Hướng dẫn setup và bàn giao](../../04-testing/assistant-handoff-testing.md)

Loader kiểm SHA-256 của bytes thực tế, version, `publication_state=published`, `review_status=approved`, audience có `public`, người duyệt, `role=admin`, thời gian công bố/hiệu lực và giới hạn cấu trúc. Manifest phải khớp version/hash/thời gian Markdown, không có timestamp tương lai hoặc hết hạn. `role` chỉ ghi metadata, quyền ghi thư mục triển khai cần được kiểm soát. Bộ file thiếu, draft, sai hash hoặc malformed làm nguồn unavailable. Việc sửa draft không tự cập nhật publication runtime.

Generation và citation lấy nội dung tiếng Việt dưới `### Nội dung` hoặc bản tiếng Anh dưới `### English: <title>` của cùng bài, tùy ngôn ngữ yêu cầu và bản đã xuất bản. Aliases, metadata và mục đối chiếu nội bộ phục vụ retrieval/review. Giới hạn loader gồm 256 KiB, 1–30 article có ID duy nhất, title tối đa 200 và nội dung tối đa 6.000 ký tự. Cache theo hash vẫn kiểm bytes, manifest và hiệu lực mỗi lượt đọc.

Chọn pipeline bằng `Assistant:Faq:Pipeline` (`Assistant__Faq__Pipeline` trong môi trường). Mặc định là `legacy`. Nhánh này dùng lexical retrieval và quy tắc hiện có để chọn một bài, sau đó diễn đạt qua provider hoặc trả hướng dẫn từ publication.

Với `llm`, sau kiểm quyền và snapshot, guard xử lý tại chỗ ba trường hợp: nội dung nhạy cảm, tóm tắt hội thoại và Driver tra cứu dữ liệu của chính mình khi được phép. Với câu còn lại, model nhận Knowledge đã duyệt, Navigation và history trong phạm vi mục 2. Guest dùng FAQ công khai với history rỗng ở mọi request. Operator dùng luồng Guest và endpoint hội thoại vẫn từ chối role Operator.

LLM trả JSON `kind`, `reply` và tối đa ba `sourceIds` có trong snapshot. Kết quả được kiểm lại theo Settings và publication trước khi giao. Chi tiết đường `llm` sau TA–TK:

- **Ngôn ngữ trả lời**: chỉ thị rõ trong tin nhắn → ngôn ngữ viết thật của câu hỏi (`AnswerLanguage.DetectWritten`, bỏ qua nhãn màn hình, tên riêng và đoạn trong ngoặc kép) → locale request/hội thoại. Đường `legacy` không đổi.
- **`computedFacts`**: backend tính bằng code rồi gửi kèm request. `KnowledgeChatPolicyFacts` cho bậc hoàn theo thời lượng hủy. `KnowledgeChatBoundaryFacts` cho mốc "đúng bằng hạn" (gói tháng, chỗ thay thế, đến trễ) và cho đến trễ khi tắt dung sai (quyền đặt chỗ còn đến giờ kết thúc, không yêu cầu đến trước giờ bắt đầu). Fact chỉ được tạo khi bài đã publish vẫn chứa đúng câu luật; bài đổi thì fact tự tắt.
- **Kiểm output**: nguồn lạ hoặc JSON sai; tự nhận đã thao tác (dự phòng ngay); `answer` không nguồn mà không nêu màn hình hợp lệ; nhãn ngoài Navigation của role; chỉ sang menu Help/Support của Driver; Operator bị chỉ sang màn Driver cho việc vận hành; màn hình của role khác có trong Navigation nhưng câu trả lời không nêu role/tài khoản đó (`other_role`, ví dụ nói Admin sửa được giá ở Policy Settings); phần trăm hoàn sai với `computedFacts`; sai ngôn ngữ. JSON sai, nguồn lạ hoặc tự nhận đã thao tác → bài Knowledge của legacy ngay. Các kiểm còn lại cho model viết lại một lần trong cùng ngân sách. Bản viết lại vẫn lỗi, hoặc còn dưới 2 giây nên bỏ viết lại → bài Knowledge của legacy; provider lỗi ngay ở lần viết lại → câu "bận"; riêng lỗi ngôn ngữ thì giao câu đầu.
- **Vai trò sở hữu màn hình**: `[labels]` ghi hậu tố `(driver)` / `(owner)`. Với Owner, Operator và Admin, nhãn của role khác chỉ hợp lệ khi câu trả lời nêu tên role hoặc tài khoản đó, nên tuyến gửi xe cá nhân "dùng tài khoản Driver riêng → Booking → Payment history" vẫn đi qua.
- **Provider không khả dụng**: mọi candidate lỗi, timeout, đang cooldown hoặc hết ngân sách → câu "Trợ lý đang tạm thời bận…" (mode `system`), kèm lời từ chối và route theo role nếu là yêu cầu thao tác. Không chạy legacy cho trường hợp này.
- **Log**: một dòng `Assistant FAQ request` mỗi tin nhắn với `FallbackReason`, `RepairTrigger`, `Repair`, `ProviderCalls`, `ProviderStatus`, `LatencyMs`; không có nội dung câu hỏi hay câu trả lời.

Hợp đồng tên màn hình dùng trong prompt nằm trong `role-navigation.md`. Mỗi request chỉ dùng mục `[common]` và mục role của endpoint. Khi FE đổi nhãn hoặc đường dẫn màn hình, cập nhật mục tương ứng trong cùng thay đổi, giữ nguyên nhãn tiếng Anh như giao diện và chạy lại ca điều hướng theo role. [Hợp đồng Navigation](../../../src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Navigation/role-navigation.md)

`mode=ai` cho biết model đã diễn đạt theo nguồn. `mode=knowledge` trả hướng dẫn có nhãn từ publication. Các câu hỏi vị trí bắt đầu đặt chỗ mở đầu bằng chỉ dẫn **Dashboard → Search Parking**, kèm bài đặt chỗ đã duyệt. Hệ thống cũng dùng nội dung publication khi thiếu candidate hoặc khi gặp lỗi có thể fallback. Cấu trúc và citation hợp lệ vẫn cần QA ngữ nghĩa. Nếu bài có bản tiếng Anh trong publication, cả nội dung fallback và citation dùng bản đó khi người dùng yêu cầu tiếng Anh. Bài chỉ có tiếng Việt vẫn ghi rõ giới hạn ngôn ngữ. Các câu sai nguồn hoặc chưa nhận diện được nằm trong handoff mục 4.7.

**Phần A QA — 17/11/2026:** Chỉ thị trả lời Việt/Anh độc lập ở đầu/cuối tin nhắn được nhận trước retrieval, hỗ trợ Unicode NFC và cách nói lịch sự. Chỉ thị rõ ưu tiên hơn locale; nếu không có chỉ thị, Guest giữ contract locale `vi`/`en`/`auto`, chat đăng nhập nhận diện ngôn ngữ câu hỏi rồi dùng locale hội thoại khi không xác định. Không tự đổi locale bền vững. `replyLocale` của Guest vẫn chỉ có với `locale=auto` theo contract.

Trong `legacy`, các câu hỏi công khai về loại xe và cách đặt chỗ được nhận bằng grammar toàn câu Việt–Anh, chọn nguồn `vehicle-guide`/`booking-guide` và câu hỏi canonical do backend tạo. Yêu cầu đặt chỗ theo bước, kể cả `Cách đặt chỗ?`, yêu cầu model đánh số các bước có trong nguồn. Fallback knowledge định dạng lại đoạn chuẩn bị đặt chỗ tiếng Việt của corpus 0.4.0 thành các bước, giữ nguyên các đoạn điều kiện còn lại và excerpt trích dẫn. Không thêm quy tắc hoặc bản dịch hardcode. Nếu nội dung đã công bố thay đổi cấu trúc đoạn chuẩn bị, cần retest định dạng; formatter trả nguyên nguồn khi không nhận cấu trúc, không tự suy ra bước mới. Provider không khả dụng và chưa có nguồn tiếng Anh thì tiếp tục ghi rõ giới hạn tiếng Việt.

Câu hỏi vị trí màn hình xe, như `Tôi có thể xem những xe đã đăng ký của mình ở đâu?`, dùng hướng dẫn menu tài khoản → **My Vehicles**. Câu `Xe của tôi` đi qua tool đọc xe theo quyền và capability của Driver. Tóm tắt hội thoại được xử lý tại chỗ như mục 4. Tìm bãi gần đây phụ thuộc kết nối tra cứu backend.

### Provider và quản trị

Admin lưu cấu hình ở trạng thái disabled, discover model bằng key, Test connection, bật configuration, provider rồi System chatbot. Test connection có receipt riêng và không yêu cầu knowledge, nên có thể kiểm Gemini trước khi hoàn tất publication. Bật một provider chưa tự bật configuration bên trong. Handoff mục 2.5–2.7 hướng dẫn thao tác và xử lý lỗi.

Routing chọn configuration đã bật/chưa revoke theo thứ tự provider và key priority. Đường `legacy`: tối đa ba candidate, 7 giây mỗi attempt, AI-chain 18 giây trong tổng 20 giây, cooldown 60 giây sau một lỗi. Đường `llm` dùng `Assistant:Faq:Llm:*`: tối đa `MaximumAttempts` (mặc định 2) candidate, 15 giây mỗi attempt, AI-chain 18 giây, tổng 20 giây (Guest) / 25 giây (Chat). Lỗi tạm thời (429/5xx/mạng) được thử lại cùng candidate một lần sau 1 giây nếu ngân sách còn. Cooldown 15 giây sau 2 lỗi liên tiếp, tính theo key với 401/403/429 và theo model (mọi key của model đó) với 5xx/mạng/timeout; lần thử lại cũng tính vào chuỗi lỗi. Lỗi theo model bỏ qua các key khác cùng model trong request; lỗi 400/404 dừng failover ngay. Nhiều key cho cùng model chỉ tăng quota khi thuộc project khác nhau. Cách bật và bảng biến: [tổng quan mục 6](chatbot-overview.md#6-cách-chạy). Lỗi upstream/network recoverable có thể chuyển candidate, output sai cấu trúc không retry mù. Kết quả hợp lệ kể cả no-answer kết thúc failover. HTTP client được tái sử dụng, credential gắn theo request, redirect/cookie mặc định tắt. Browser gọi Assistant, không giữ key provider.

Adapter trong checkout dùng OpenAI Responses với `store=false`, `stream=false` và Gemini `generateContent`, kiểm JSON, response size và nguồn được phép. Nhánh `llm` yêu cầu thêm `kind` trong output. Tắt hệ thống hoặc đổi publication/revision giữa request có thể ngăn giao câu trả lời. Request đã dispatch vẫn có thể phát sinh phí. Chi tiết mutation, receipts và lỗi nằm trong [contract S01](../api/assistant-s01-end-to-end-api-design.md).

<a id="conversation-and-recovery"></a>

## 4. Hội thoại, idempotency và recovery

Mỗi Account và role Driver/Admin/Owner có một chat hiện tại, giữ đến khi người dùng xác nhận reset. Reset ẩn chat ngay, hủy yêu cầu đang chạy và đặt hạn xóa sau bảy ngày, có ngoại lệ hold đã duyệt. Message đầu tiếp theo tạo chat thay thế. Legacy chat giữ expiry/hold ban đầu theo [migration current-chat](../../../scripts/database/migrations/20261110_iot_assistant_current_chat.sql).

FAQ loại xe trả nội dung đã xuất bản khi có bản đúng ngôn ngữ yêu cầu, giữ nguyên mức độ xác nhận hỗ trợ và citation. Bản legacy chỉ có tiếng Việt vẫn có thể dùng model dịch khi hỏi tiếng Anh.

Yêu cầu tóm tắt hội thoại đã đăng nhập được xử lý cục bộ theo Account, role và conversation hiện hành, liệt kê chủ đề từ tối đa sáu lượt hoàn tất trong ngân sách 12.000 ký tự. Trả tiếng Việt/Anh theo chỉ thị. Bản tóm tắt không gửi transcript ra provider, lược bỏ chi tiết nhạy cảm và ghi rõ phạm vi các lượt gần đây. Hội thoại mới chưa có lượt hoàn tất trả thông báo trống. Guest nhận giải thích cần bắt đầu hội thoại đăng nhập.

Context continuation FAQ giới hạn sáu lượt hoàn tất và 12.000 ký tự UTF-16, cùng version nguồn. Đây là context cục bộ chọn nguồn, chưa là booking draft nhiều lượt. Chat input tối đa 4.000, output tối đa 8.000 ký tự. Driver overall budget 25 giây, generation tối đa 20 giây. Recovery kiểm mỗi giây, generation kiểm cancel và Settings mỗi 100 ms.

FE lấy current conversation/history trước khi gửi. Admission ghi user message và request ledger trong transaction với `clientMessageId`, fingerprint và `expectedRevision`. Replay cùng yêu cầu tra lại kết quả, payload khác hoặc revision stale trả lỗi theo contract. POST có thể trả terminal 200 hoặc running 202. Mất kết nối sau admission cần lookup request, không tự tạo ID mới để gửi lại cùng thao tác. Cancel/finish cạnh tranh được transaction xử lý và lịch sử giữ kết quả thực tế.

Global off chặn nhận câu mới nhưng history và request recovery còn dùng được khi quyền hợp lệ. FE dùng Account generation guard để tránh hiển thị response cũ sau đổi tài khoản. Rate limits theo process gồm Driver hai generation đồng thời và 10 message/phút/Account, protected read/recovery 60/phút/Account. Guest hai POST đồng thời và 10 POST/phút/socket IP, status 60/phút/IP. Triển khai nhiều replica cần đánh giá quota/proxy riêng.

Các migration IoT cần backup/restore cùng keyring/PFX. Với DB cũ, dừng version cũ và review migration trước rollout. Rollback về app cũ sử dụng backup trước upgrade. Các scenario concurrency, kill/restart, replay, reset/retention và backup/restore có harness riêng, kết quả mỗi môi trường ghi vào handoff. Hướng dẫn SQL/rollout gốc ở [lịch sử thiết kế](archive/design-history.md#legacy-guide).

<a id="business-data-integration"></a>

## 5. Read tool và ranh giới nghiệp vụ

Read capability phụ thuộc cấu hình, publication/readiness, HTTPS trust và nguồn owner. Driver private reads chuyển Bearer tới endpoint cố định theo allowlist. Search là public read, không chuyển Driver Bearer vào search. Lỗi nguồn được biểu diễn unavailable, không biến thành danh sách rỗng hoặc lấy dữ liệu fixture thay thế.

| Nguồn | API owner | Kết quả hiện có |
| --- | --- | --- |
| User | `/api/vehicles` | Xe của Driver hiện tại |
| Operations | `/api/me/reservations`, `/{id}` | Lịch đặt và chi tiết theo scope Account |
| Operations search | `/api/parking-search` | Catalogue/giá công khai qua Facility và Payment khi đủ cấu hình |

Assistant chuyển private results trực tiếp thành thẻ/phản hồi có cấu trúc. Tool đọc không cho model truy cập DB hoặc chọn URL tùy ý. Capabilities=true chỉ báo nhánh được mở, cần test câu hỏi thật và đối chiếu UI owner. Search không chứng minh positive capacity hoặc giữ chỗ được suốt khoảng thời gian. Site chưa được owner publish không là fixture tìm bãi hợp lệ. [Read integration](../api/assistant-s06-read-integration.md) và [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) và [public parking-search specification](../api/SPARK-272-parking-search.md) quy định cách đọc availability: demo PR #122 chỉ dùng exact/v2, còn exact/minimum/v3 cần phối hợp chuyển đổi. Chatbot chỉ dùng aggregate công khai.

<a id="booking-prerequisites"></a>

## 6. Draft và thao tác ghi

Widget Driver hiện parse bản nháp trong phiên gồm loại xe, site và giờ, có thể hỏi phần thiếu. Bản này chưa nối sang form xác nhận và chưa tạo reservation/payment. `prepareReservation=false` tiếp tục đúng. AI không tự đổi xe, hủy booking, đánh dấu thanh toán hoặc thực hiện thao tác quản trị bằng câu chat.

Đích mở rộng cần owner-authoritative capacity/policy, quote có hạn, snapshot giá được chấp nhận, xác nhận của người dùng, REQUEST admission và idempotency/result lookup của writer. Ghi reservation và thanh toán thuộc service owner. Các blocker A01–A06/G04–G07, owner và tiêu chí nghiệm thu được giữ trong [roadmap](chatbot-roadmap.md).

<a id="assistant-s01-api-matrix"></a>

## 7. API và nguồn tham chiếu

| Nhóm | Entry point dưới `/api/assistant` |
| --- | --- |
| Guest | `GET /status`, `POST /guest/messages` |
| Chat Driver/Admin/Owner | `GET /capabilities`, `GET/POST /conversations`, `GET /conversations/{id}`, `GET/POST /conversations/{id}/messages` |
| Recovery/reset | `GET /conversations/{id}/requests/{clientMessageId}`, `POST` cùng route thêm `/cancel`, `POST /conversations/{id}/reset` |
| Admin | `/admin/settings`, `/admin/mutations`, `/admin/models/discover`, `/admin/configurations/{id}/test` theo verb contract |

Route/DTO/error, status replay và admission chi tiết thuộc [contract S01](../api/assistant-s01-end-to-end-api-design.md), đọc cùng [P0 auth contract](../api/iot-assistant-p0-api-design.md) và ADR hiện hành. Các khảo sát từng ghi missing/demo-only là bằng chứng tại ngày khảo sát, được giữ trong [archive](archive/design-history.md#legacy-guide).

<a id="chatbot-scaffold"></a>

## 8. Demo và setup phát triển

Docker normal dùng `AssistantGuestHost` và API `/api/assistant`. Chỉ environment `Demo` với flag riêng chọn `AssistantDemoHost` và `/api/demo/assistant`, dữ liệu demo luôn có nhãn. Các lớp mang tên `ManagedDemoGenerator` vẫn được normal host tái sử dụng. FE demo là entrypoint phát triển có guard, không thay widget dashboard.

Setup máy mới/add-on, .env, JWT cũ, knowledge, provider, seed, Postman và test case theo role nằm trong [handoff tester](../../04-testing/assistant-handoff-testing.md). Các lệnh demo độc lập và chi tiết khảo sát cũ được giữ trong [archive hướng dẫn](archive/design-history.md#legacy-guide). Chỉ dùng các lệnh của đúng environment và scope được bàn giao.
