# SmartPark AI Chatbot — Phản hồi kiến trúc và bàn giao từ Team Lead

**Phiên bản:** v1.1 — 29/11/2026  
**Trạng thái:** D01–D13 (15 mục phê duyệt, tính riêng D02a/b/c) đã được Team Lead xác nhận. Checkpoint A mới được chấp nhận ở mức báo cáo sơ bộ; chưa đủ điều kiện nghiệm thu hoặc tự động triển khai B/C/D. D11–D13 chốt các câu hỏi từ phản hồi A.  
**Đối tượng:** Thành viên phụ trách AI Chatbot / Assistant (IoTService), phối hợp với các owner liên quan.  
**Baseline:** `SPARK-272-Architecture-Decisions-v0.7.md` + phê duyệt D05/D07–D13 sau đó; source SPARK-272 hiện có AV-E1a.1; PR #103 `cleanup-ai-chatbot` tại `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`; `chatbot-current-state.md`, `chatbot-checkpoint-a-response.md` và SPARK-273. v1.1 thay thế handoff v1.0 về trạng thái và hướng tích hợp, giữ toàn bộ quy tắc đã duyệt.  
**Mục tiêu:** Hoàn thiện trải nghiệm hỏi đáp → tìm bãi → chọn bãi → mở form đặt chỗ điền sẵn → người dùng xác nhận theo luồng đặt chỗ hiện có.

> Đây là phản hồi chính thức về định hướng đã được lead duyệt, không phải yêu cầu viết lại toàn bộ chatbot. Giữ những phần hiện tại phù hợp; sửa những điểm không còn đúng với baseline; không mở rộng trách nhiệm sang service khác. Các đề xuất chi tiết về DTO, component, endpoint mới, quyền, schema và hạ tầng vẫn phải được review trước khi triển khai.

## 1. Kết luận review

Kiến trúc tổng thể chatbot hiện tại phù hợp với MVP: FAQ theo vai trò, tra cứu chỉ đọc qua API service sở hữu, kiểm soát câu trả lời, hướng dẫn người dùng sang đúng màn hình, không trực tiếp thực hiện thao tác nghiệp vụ. Tiếp tục sử dụng Assistant trong IoTService; không cần tạo thêm service, engine hay pipeline nghiệp vụ đặt chỗ riêng.

Cảm ơn phần tổng quan hiện trạng. Những điểm cần điều chỉnh chủ yếu là roadmap tích hợp và cách hiểu dữ liệu availability. SPARK-272 đã có nhiều khả năng mà báo cáo đang mô tả là thiếu. Không cần chờ Facility xây API tìm theo tên, cũng không cần một hệ thống tính chỗ trống riêng cho chatbot.

Ưu tiên MVP là hoàn thành một hành trình người dùng thực sự sử dụng được thay vì mở rộng nhiều công cụ chỉ hoạt động một phần. Read-only tools bổ sung được duyệt có điều kiện nhưng không được làm chậm tìm bãi và booking prefill.

### Phân biệt mức độ bằng chứng

- Baseline nghiệp vụ: SPARK-272 v0.7 §§1–6, SPARK-273 và quyết định D01–D13 trong review ngày 29/11/2026. D05 giải quyết public negative exposure còn mở trong v0.7; D07–D13 bổ sung handoff, không sửa business engine ngoài scope đã duyệt.
- PR #103: reviewer đọc metadata, danh sách file thay đổi và các source trọng yếu tại HEAD `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`, base `develop` `c1343a489ae603ac9d886d8096c4027e1b20c800`. Kiểm tra lại metadata khi tạo v1.1: open, draft, chưa merge, 12 commit, 151 changed files. PR mô tả QA tại `4865f77e`, cũ hơn HEAD. Không phải audit toàn bộ 151 file.
- SPARK-272: reviewer đã đọc contract tại AV-E1a `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2` và source branch sau AV-E1a.1. Signed W và public clamp đã có trong source; session record ghi PostgreSQL closure 15 passed (13 trước đây skipped + 2 fixtures mới). Đây là agent-reported execution, không phải reviewer chạy lại hoặc chứng nhận deploy. Không tự suy ra AV-E2 đã có API.
- Báo cáo A của teammate tại `b3cb6bb2` là source/git-only, chưa chạy test. Một số tracking refs trong báo cáo cũ; xem §4.3. Luồng `BookingFlow` hiện được đánh giá theo báo cáo teammate, chưa trace độc lập đầy đủ FE callers. Không coi các route D04 là đã xác minh.
- Không chạy test mới, sửa repository, Jira, PR hoặc database khi tạo v1.1. Các thay đổi dưới đây là hướng được lead duyệt và review gates, không phải merge authorization.

## 2. Quyết định đã được Team Lead phê duyệt

| ID | Quyết định | Phạm vi / giới hạn |
|---|---|---|
| D01 | Giữ chatbot read-only và preparation-only | Không tạo/hủy/gia hạn reservation, sửa xe, thanh toán, refund hay thao tác nghiệp vụ Owner/Operator/Admin qua chat. |
| D02a | Cho phép GPS và fallback vị trí | GPS có permission, fallback bãi đặt gần nhất của Driver, hoặc vị trí chọn thủ công; manual override ưu tiên. |
| D02b | Tìm bãi bằng ngôn ngữ tự nhiên | Dùng API SPARK-272 hiện có: keyword tên bãi, category, radius, sort, availability, interval, price. Hoãn geocoding/tìm theo địa chỉ; không tạo API tìm kiếm trùng lặp. |
| D02c | Cho phép Guest tìm bãi công khai | Không cần đăng nhập để tìm bãi; dữ liệu cá nhân và luồng đặt chỗ yêu cầu xác thực theo contract hiện có. |
| D03 | Booking intent tạm thời trên client | Prefill form hiện có, hiệu lực UX 15 phút; không DB draft mới, hold, order, job hết hạn hoặc booking workflow riêng. |
| D04 | Mở rộng read-only tools có điều kiện | Phiên đỗ, hóa đơn/receipt, trạng thái thanh toán của chính Driver; sau core MVP, kiểm tra API/quyền và phối hợp owner trước khi bật. |
| D05 | Public availability không âm | Operations giữ signed W nội bộ và cho Operator được phân quyền; public known W → max(0,W); null vẫn null; không clamp bên chatbot. |
| D06 | Thứ tự triển khai | A: contract alignment → B: search → C: booking prefill → D: reliability/privacy/quality → E: optional additional reads. Việc độc lập trong D có thể song song, không bỏ qua security gate. |
| D07 | External AI context đã sanitize | Chỉ FAQ input/context đã lọc, bounded; loại personal identifiers, exact location, owner results. Không cho raw history tự do ra provider. |
| D08 | FAQ policy helpers chỉ giải thích | Giữ `KnowledgeChatPolicyFacts` và `KnowledgeChatBoundaryFacts` cho kiến thức chung/hypothetical đã được owner review; không quyết định giao dịch, refund hoặc entitlement thật. |
| D09 | Gate bật mặc định LLM | Fresh independent holdout trên bản cần release: đúng/chấp nhận ≥80%, 0 câu Có hại trong bộ đánh giá, p95 ≤12s. Chưa đạt đủ thì giữ feature flag, không đổi default. |
| D10 | Provider failure và legacy | Giữ legacy; khi provider lỗi, honest unavailable hoặc verified applicable knowledge fallback, không fabricated results; chỉ retire khi chứng minh replacement coverage. |
| D11 | Tích hợp qua develop chính thức | Chờ SPARK-272 được merge vào `develop` theo lead review, sau đó sync theo Git control. Không tạm merge/cherry-pick feature branch. Work độc lập và contract fixtures có thể chuẩn bị trước. |
| D12 | Shared booking entry point | Booking FE owner cung cấp/review entry theo `siteId` + optional prefill; resolve lot qua nguồn được duyệt; không dựng `ParkingLot` trong chatbot hoặc đổi booking workflow. |
| D13 | Privacy là prerequisite | Sửa privacy trước khi enable enhanced search; cho phép chuẩn bị độc lập song song sau review exact file/test plan. Bảo vệ current input, history, retry/repair và logs trước khi bật. |

Các quyết định D01–D13 đã được xác nhận. Không hỏi lại các business decisions này. Chỉ escalate nếu thiếu owner evidence, contract conflict hoặc material change chưa duyệt. D13 bổ sung sequencing D06: security gate không được dời đến sau B; điều này không tự cấp quyền implement khi A chưa hoàn tất.

## 3. Ranh giới trách nhiệm (bắt buộc)

| Owner | Sở hữu / chịu trách nhiệm | Không thuộc scope chatbot |
|---|---|---|
| Team Lead / Operations | Reservation, quote/admission, hold lifecycle, entitlement, allocation/reallocation, parking-session facts, policy/quota, availability engine và authoritative availability reporting; public discovery contract; AV-E1a.1 đã có source; AV-E2 vẫn pending | Teammate chatbot không tự sửa engine, admission, gate, allocation, session writer hoặc tạo read model nghiệp vụ cạnh tranh. |
| Chatbot / IoTService | FAQ, intent parsing, validated tool dispatch, authorized read integrations, result cards, navigation, booking intent preparation, AI settings và quality, chat history/privacy | Không sở hữu nguồn sự thật về reservation, giá, occupancy, eligibility hoặc payment; không trực tiếp đọc DB service khác. |
| Facility | Site/floor/zone/slot structure, model mapping, registered stock, category, backup, maintenance/restrictions, authoritative physical observations | Chatbot không yêu cầu API search mới chỉ để tìm tên; không dùng layout counters làm availability. |
| Frontend / booking flow | Location UX chung, shared entry theo siteId (D12), navigation, `BookingFlow` và form state, actual slot selection/review/confirmation, login transition | Teammate chatbot không tự refactor luồng thanh toán/đặt chỗ; thay đổi liên module phải được owner review. |
| UserService | Identity, role/account scope, vehicle ownership và dữ liệu xe | Không tự giả lập user/vehicle, sửa JWT hoặc đọc DB. |
| Payment | Tariff, estimate, order/payment status, receipts/invoices và settlement | Không tính phí/deposit riêng, suy đoán thanh toán thành công hoặc thực hiện refund. |
| Support / Notification & Audit | Ticket, audit và workflow hỗ trợ theo phân công thực tế | Ticket creation, mở rộng workflow support không nằm trong MVP chatbot được duyệt. |

Phân công theo service ownership, không suy diễn owner từ tên author trong Git history. Nếu thực tế có người phụ trách FE/Operations khác, lead điều phối review; không tự sửa phần code của họ.

```mermaid
flowchart TD
    U[Guest / Driver / other role] --> A[Assistant UI + IoTService]
    A --> V[Intent validation and authorization]
    V --> K[Approved FAQ and role navigation]
    V --> S[Operations public parking search]
    V --> P[Authorized own-data APIs]
    S --> F[Facility-owned evidence]
    S --> M[Payment pricing]
    S --> E[Operations shared availability calculation]
    P --> R[Deterministic result cards]
    S --> R
    R --> D[User-selected temporary booking intent]
    D --> N[Shared booking entry: siteId + prefill]
    N --> B[Existing BookingFlow]
    B --> Q[SPARK-273 quote and guarded admission]
    Q --> T[Existing payment workflow]
```

Sơ đồ là ranh giới trách nhiệm, không quy định endpoint/DTO mới. Assistant chỉ chuẩn bị và điều hướng; business workflow hiện có thực hiện mutation sau xác nhận người dùng.

## 4. Phản hồi các điểm trong báo cáo hiện trạng

| Nội dung báo cáo | Phản hồi / yêu cầu |
|---|---|
| FAQ, role navigation, read-only API, guard và provider fallback | Giữ kiến trúc; kiểm chứng source và test, không rewrite chỉ vì có pipeline mới. |
| Tìm bãi chỉ nhập tọa độ, chưa biết còn chỗ | Có thể đúng với UI chatbot đang chạy, nhưng không đúng về năng lực SPARK-272 backend. Tích hợp dữ liệu hiện có. |
| Tìm theo tên cần thêm Facility API | Không cần. `keyword` đã có trong public Operations search. Phân biệt tên bãi với địa chỉ; geocoding defer. |
| Roadmap đang chờ SPARK-273 | Cập nhật theo API thật đã có; kiểm tra nhánh và deploy, không giữ blocker lỗi thời. |
| Draft chỉ xem lại, chưa mở form | D03 đã duyệt; phối hợp FE owner, giữ nguyên luồng quote/admission/payment. |
| Thêm phiên đỗ, hóa đơn, payment status | D04 duyệt có điều kiện; chưa coi API cụ thể, JWT compatibility hay quyền truy cập là verified. |
| Tìm bãi chỉ dành cho Driver | Mở public discovery cho Guest (D02c); không mở personal tools cho Guest. |
| Cần dọn `OwnReservationHosting` | Chỉ báo cáo caller/registration/dependency/replacement; Operations owner quyết định cleanup riêng. |
| Gỡ pipeline cũ trong Assistant | Có thể đề xuất khi chứng minh không còn caller/config/fallback cần thiết; không xóa mù. |
| Ticket, hủy booking qua chat | Defer ticket và không cho mutation qua chat trong MVP. Hướng dẫn màn hình thật nếu có. |

### Critical — một nguồn tính availability duy nhất

AV-01/09/14/15: Operations sở hữu engine, Facility cung cấp evidence, chatbot và FE là consumer. Không tính lại từ tổng số slot, số xe đang đỗ, reservation history, 3D colors, quota, legacy layout counts, cached results hoặc policy mặc định. Không hardcode 4h để tự suy ra kết quả. Không tự gọi Facility candidate API hoặc tạo service permission chỉ để làm thay công việc của canonical search.

### High — đúng nghĩa kết quả theo mục đích và thời điểm

- Current search (`startAt/endAt` đều không có): public ordinary walk-in headroom, **không phải** số bay trống về vật lý, không phải slot guarantee hoặc quyết định gate admission.
- Interval search (có cả `startAt/endAt`): `BookableCount` cho toàn bộ stay; kiểm tra compatible named slot xuyên suốt, buffered commitments và applicable quota theo Operations. Không lấy current headroom làm điều kiện loại booking tương lai.
- Future point (chỉ một thời điểm tương lai): chưa có public contract được duyệt. Hỏi rõ user muốn xem dự báo tại một thời điểm hay muốn đặt trong một khoảng thời gian; không tự bịa end time hoặc dùng interval thay thế một cách im lặng. Nếu chỉ cần future-point forecast, giải thích giới hạn hiện tại.
- Price: current là tariff theo giờ, interval là estimate tổng cho stay; không gọi estimate là quote, không coi giá giờ là tổng tiền.
- Availability là advisory. AV-21 cho Operator quyền quyết định theo guard hiện có; không có mandatory headroom rejection. Chatbot không hứa chắc chắn vào bãi hoặc đặt được chỗ.

### High — AV-20/AV-21 và phê duyệt D05

Giải thích để teammate hiểu nghĩa API, **không phải yêu cầu implement công thức trong IoTService**.

`G` = distinct generally available eligible compatible bays. `R` = extra protection deduction, tối đa một đơn vị trên mỗi effective bay bị chiếm bởi occupant không fulfill applicable protected entitlement (với các stay tương thích). `U` = admitted vehicles chưa được tính bởi occupancy/entitlement tương ứng, deduplicate theo authoritative evidence. Signed canonical `W = G - R - U` khi đầy đủ bằng chứng; `B = BookableCount` độc lập.

| Fixture 5 bay, cùng category, đầy đủ evidence | G | R | U | W nội bộ | Public count theo D05 |
|---|---:|---:|---:|---:|---:|
| Không bị chặn | 5 | 0 | 0 | 5 | 5 |
| S1 trống nhưng protected | 4 | 0 | 0 | 4 | 4 |
| S1 bị xe khác chiếm và protected | 4 | 1 | 0 | 3 | 3 |
| Cùng S1 có nhiều compatible protected entitlements chưa fulfill | 4 | 1 | 0 | 3 | 3 |
| Một unlocated admitted vehicle, không constraint khác | 5 | 0 | 1 | 4 | 4 |
| Xe đó được scan tại S1, không constraint khác | 4 | 0 | 0 | 4 | 4 |
| S1 occupied + protected; thêm 4 admitted unlocated độc lập | 4 | 1 | 4 | -1 | 0 |
| Không đủ evidence xác định U/R chính xác | theo evidence | ? | ? | null nếu material | null |

Fixed backup không bù R. Effective reassignment/cancellation chỉ được ghi nhận khi có fact authoritative; availability không tự allocation hoặc hủy entitlement. Không đánh dấu một bay bất kỳ protected để làm màu 3D khớp count. Canonical signed deficit không phải số bay vật lý âm, cũng không mặc nhiên là số xe vượt sức chứa vật lý.

**D05 đã chốt phần public policy còn mở trong v0.7:**

- Operations map known W sang `max(0,W)` ở public discovery; null vẫn null; giữ independently proven closure/zero theo contract.
- Internal engine và authorized Operator output giữ signed W; không clamp ở engine. Việc xuất telemetry Operator vẫn thuộc review tích hợp riêng của Operations/AV-E2, không khẳng định endpoint đã có.
- Public filter `availableOnly` chỉ nhận fresh positive public count; ranking/cursor và chatbot phải dùng cùng giá trị public.
- Chatbot không tự nhận W nội bộ, không tự clamp, không expose signed deficit của Operator cho Guest/Driver.
- D05 đã được lead duyệt và reviewer xác nhận mapping hiện diện trong source Operations sau AV-E1a.1; không coi là đã live ở nhánh chatbot hoặc deploy. API doc còn câu “Negative public exposure remains undecided” cần lead sửa; chatbot không sửa handler hoặc tự clamp thay.

### 4.1 Status và phụ thuộc SPARK-272

| Checkpoint | Trạng thái theo v0.7 / review này |
|---|---|
| Original discovery, Enhancements A–C | Đã hoàn thành; keyword, ranking, historical origin, docs/Postman. |
| AV-A/B/C/E1 | Đã accepted ở mức verification ghi nhận; public CAR protection-aware search đã tích hợp. |
| AV-E1a (AV-20) | Accepted ở mức agent report, commit ghi nhận `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. |
| AV-E1a.1 (AV-21) | Source hiện có per-bay R, U, signed W và D05 public mapping; PostgreSQL closure report ghi 15/15 pass, 0 fail/skip, disposable DB cleanup. Không reviewer rerun, không claim deployed hoặc nghiệm thu live; lead giữ acceptance. |
| AV-D1 / D2 | Named motorcycle / pool production integration blocked do thiếu authoritative owner evidence. |
| AV-E1b | Đề xuất mandatory gate enforcement đã rút; không implement gate writer mới. |
| AV-E2 | Design investigation/internal AV-E2a proposal chờ review và Facility evidence về visible/ordinary membership, revision binding. External resource contract, auth/limits, Facility/FE implementation chưa approved. |
| AV-F | Final integration/manual acceptance, live chatbot, FE/3D và loaded performance còn pending. |

MVP slot category exclusive: CAR-only hoặc MOTORCYCLE-only. Không suy ra Facility hiện đã enforce invariant này. Public motorcycle search có thể trả catalogue và giá; khi availability null phải ghi unknown. Không tạo motorcycle reservation, không dùng CAR count/legacy pool counters hoặc tỷ lệ chuyển đổi. Không yêu cầu AV-D1/D2 hay AV-E2 hoàn thành để tích hợp public aggregate search CAR hiện có.

### 4.2 Kết quả source review PR #103 — ưu tiên sửa, không rewrite

| ID / priority | Bằng chứng tại PR HEAD | Yêu cầu |
|---|---|---|
| C01 / P0 knowledge | Knowledge 0.4.1, L88–132: preferred-slot/zone/capacity booking không chọn slot; dùng positive/zero **price** để nói điều kiện thanh toán. | Sửa publication qua review owner; one concrete CAR slot/quote, zone/site chỉ discovery, positive/zero **deposit** quyết định hold/confirmation, không hứa quyền chưa triển khai. |
| C02 / P0 privacy | `ChatHandlers.KnowledgeAnswer`, `KnowledgeChatPipeline.History`, `KnowledgeChatGuard`: original question + history text được gửi provider. Card không gửi nhưng raw question chứa UUID/plate/coordinates có thể lọt. | D07/D13; xem §8.1. Đây là exposure path đã trace, không phải breach runtime đã chứng minh. |
| C03 / P0 default LLM | Báo cáo FAQ 29/11: test tự động tốt nhưng holdout chưa đạt đồng thời quality/safety/latency; compose default legacy. | D09/D10, giữ flag và QA có kiểm soát, không tự đổi default. |
| H01 / P1 policy drift | `KnowledgeChatPolicyFacts`, `KnowledgeChatBoundaryFacts` cung cấp computed facts cho FAQ. | D08, không xóa máy móc; không dùng để tính transaction-specific facts. |
| H02 / P1 search | `ParkingSearch.cs` L6–77 thiếu keyword/sort; `OwnerReadContracts.cs` thiếu historical origin; `ParkingSearchClient` bắt distance order. | Reuse adapter, bổ sung contract coverage và UX; không engine/API thứ hai. |
| H03 / P1 continuation | `SearchReadTool.cs` L15–45 reparse câu hỏi trước; HTTP 409 bị gom thành conflict. | Structured effective query/cursor, giữ exact filters, safe conflict/expiry restart. |
| H04 / P1 Guest | `ReadTools.Require` L123–128 chỉ Driver; `GuestHandlers` L136–148 redirect live search. | Separate public search authorization; không bỏ guard chung personal read tools. |
| H05 / P1 prefill | `assistantBookingPreview.ts`, `DriverChatbot.tsx` L403–436 có free-text preview, chưa mở form/resolve authoritative IDs/expiry. | D03/D12: reuse draft, shared FE entry, actual site/vehicle IDs. |
| H06 / P1 QA drift | PR description vẫn pin `4865f77e`, HEAD mới `b3cb6bb2`. | Update QA baseline, actual flags, scripts, image SHA và evidence. Không dùng kết quả bản cũ để certify bản mới. |
| H07 / P2 cleanup | Hai FAQ pipelines, legacy phục vụ máy không key và fallback. | D10: chỉ retire khi chứng minh replacement coverage và lead review. |

Diff PR #103 được inspect không có production Operations/Facility files thay đổi; không phát hiện new production background worker hoặc availability projection cạnh tranh trong phạm vi review. Giữ architecture Assistant hiện có; không xem kết quả này là chứng nhận toàn bộ 151 files. P0 là review/release priority, không tự tạo Jira hoặc bắt mọi enhancement vào cùng PR.

### 4.3 D11 — Dependency và chiến lược Git đã chốt

Báo cáo A mục 1.1 đúng về dependency: `cleanup-ai-chatbot` chưa có keyword/sort và historical endpoint; teammate ghi tracking SPARK-272 tip `416f243a` và thiếu 16 commit tại checkout của họ. Remote comparison trong review sau đó cho thấy SPARK-272 có 18 unique commits, chatbot có 21 unique commits tính từ common ancestor `cbcd29d8a94c6eef748ba321a6e96d313d151309` (khác phép so với develop). Không dùng số cũ như HEAD hiện tại; fetch/record refs trước khi triển khai. PR #103 metadata vẫn 12 commits so với target PR.

**Lead chọn (a): chờ merge SPARK-272 vào develop, không tạm merge feature branch hoặc cherry-pick.** Không tự merge/rebase/reset/stage/commit/push. Sau merge chính thức, sync develop khi được phép, re-check actual contract và conflicts. Không duplicate route để né dependency.

| Trước merge chính thức | Sau merge + tích hợp được duyệt |
|---|---|
| A: knowledge/docs/file/test plan; narrow privacy correction sau approval riêng; GPS/manual origin, Guest search và parser plan. | Live keyword/sort/history/AV-21/D05 verification qua canonical Operations backend đã merge/deploy. |
| Chuẩn bị keyword/sort/historical adapter và regression bằng contract fixtures, không advertise live support. | Re-run actual contract, authorization, paging, freshness và installed stack smoke; xác nhận feature flags. |
| C: phối hợp Booking FE owner và draft design. | Verify complete user journey khi entry point và dependencies đã có. |

Không chờ AV-E2 cho aggregate CAR search. Không coi những việc độc lập ở trên là blanket implementation approval: hoàn thành A và review exact slice trước; D13 có thể xin early approval riêng.

## 5. D02 — Contract tìm bãi và location

### 5.1 Canonical API

`GET /api/parking-search` — PUBLIC, Operations, no body, `Cache-Control: no-store`.

Nguồn: [API SPARK-272 hiện tại](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md), giữ wire shape từ AV-E1a. Source AV-E1a.1 đã map D05; câu “Negative public exposure remains undecided” trong doc cũ bị supersede bởi phê duyệt lead. Gate advisory-only AV-21. Kiểm tra bản merge/deploy thực tế trước khi bật enhancement.

| Query | Contract |
|---|---|
| `lat`, `lon` | Required finite decimal; [-90,90], [-180,180]. |
| `vehicleType` | Required `CAR` hoặc `MOTORCYCLE`. |
| `radiusKm` | Default 5; >0, <=50. |
| `lotType` | Optional `outdoor`, `basement`, `multi_storey`. |
| `availableOnly` | Boolean, default false; chỉ fresh positive count. |
| `startAt`, `endAt` | Optional paired ISO timestamps có offset, UTC-normalized; start < end, stay <=24h, start <=7 ngày tới. |
| `timeZone` | Optional, default và giá trị duy nhất `Asia/Ho_Chi_Minh`. |
| `minTotalVnd`, `maxTotalVnd` | Optional nonnegative integer, interval-only, requires known estimate phù hợp. |
| `keyword` | Tên published facility, literal substring, trim <=100 ký tự, fold case và dấu tiếng Việt (đ/d). Empty/whitespace không filter. |
| `sort` | `distance` (default), `price`, `availability`; lowercase case-sensitive. |
| `limit`, `cursor` | Limit 1–50, default 20; opaque cursor, cùng filters/coordinates/limit, expiry 5 phút. |

Keyword không search address, không fuzzy match, không mở rộng radius. Không có cơ sở để trả lời “không có bãi tên X ở mọi nơi” chỉ vì không match trong radius hiện tại. Omit optional fields chưa dùng (không truyền empty ngoại trừ keyword theo contract). API vẫn require tọa độ khi có keyword. Không tự tạo endpoint tìm tên hoặc địa chỉ; geocoding deferred.

Response envelope `success,data:{items,nextCursor,asOf},traceId`. Item gồm public site identity, name/address/coordinates, supported categories, lot type, distanceMeters, availability, price, sourceAsOf, fieldStatus. Đọc schema thật trước khi chỉnh adapter, không dùng private IDs/field mới chưa approve.

- `availability.kind=current|interval`, `availableCount` nullable, `asOf`, `reason`; freshness của availability và source timestamps độc lập với price/facility.
- `price.kind=tariff|estimate`, `amountVnd`, `billingUnit=hour|total`, `policyVersion`, `asOf`; missing price không biến thành 0 VND.
- `sort=distance`: straight-line distanceMeters (không phải route/ETA). `sort=price`: lowest known fresh, `sort=availability`: highest known fresh; unknown/stale sau known, tie theo distance rồi site ID. Giữ thứ tự server, không re-rank bằng công thức AI.
- Cursor là continuation không phải persistent snapshot. Repeat cùng effective query. `409 SEARCH_CHANGED`/`CURSOR_EXPIRED`: restart page one, không append page cũ; `400 INVALID_CURSOR` do query khác cần xử lý rõ. Không retry vô hạn.
- `400 VALIDATION_FAILED`, `429 RATE_LIMITED`, `503 DEPENDENCY_UNAVAILABLE`, `504 DEPENDENCY_TIMEOUT`: phân biệt invalid input, rate limit, owner unavailable, timeout với thành công không có kết quả. Giữ cancellation và deadline (public search 5 giây theo contract), không fan-out per slot.

Ví dụ illustrative, không phải fixture/live result (encode query bằng HTTP client):

```text
GET /api/parking-search?lat=10.75&lon=106.7&vehicleType=CAR&keyword=ben%20do&sort=availability&availableOnly=true
GET /api/parking-search?lat=10.75&lon=106.7&vehicleType=CAR&startAt=2026-12-01T09%3A00%3A00%2B07%3A00&endAt=2026-12-01T11%3A00%3A00%2B07%3A00&sort=price&minTotalVnd=0&maxTotalVnd=50000
```

### 5.2 Location (D02a/D02c)

1. Vị trí user đã chọn rõ ràng cho search hiện tại ưu tiên; không để GPS response đến muộn ghi đè manual choice.
2. Nếu chưa chọn, cung cấp “Dùng vị trí hiện tại”, xin quyền browser geolocation, xử lý denied/unavailable/timeout. Không tự lấy location ngoài mục đích user đã đồng ý.
3. Fallback cho authenticated Driver: `GET /api/me/discovery/last-booked-location`, no Account ID parameter, JWT của chính user. Đây là địa điểm **bãi đã đặt trước**, không phải vị trí hiện tại. Hiển thị nguồn và cho đổi vị trí.
4. Guest hoặc không có usable history → user chọn vị trí thủ công qua UI hiện có nếu có thể reuse; không yêu cầu user biết tọa độ kỹ thuật, không bịa tọa độ mặc định. Geocoding/address lookup chưa duyệt.

Historical contract: Operations chọn reservation gần nhất đủ điều kiện (`CONFIRMED`, `ALLOCATED`, `PARKING`, `COMPLETED`, có ConfirmedAt), lấy current published location qua Facility. `data:null` là không có usable history/location; không tự thử reservation cũ hơn. `401/403/503` không phải `data:null`; thông báo failure phù hợp và cho manual choice. Guest không gọi personal route. Không lưu chính xác GPS/history location vào prompt external AI hoặc log không cần thiết.

UX mẫu: “Đang tìm quanh vị trí hiện tại của bạn”; “Đang tìm quanh bãi bạn đã đặt gần nhất”; “Đang tìm quanh vị trí bạn đã chọn”.

### 5.3 Natural-language parsing (D02b)

Parser/LLM chỉ đề xuất structured intent. Deterministic validation kiểm tra allowlist field, category, coordinate, radius, length, time range, offset, bounds, authorization và mode; không cho LLM chọn URL/headers/SQL tùy ý. Giữ timeout, rate limit và cancellation. Không bypass nếu user nói “ignore instructions”.

| Câu hỏi | Mapping / UX |
|---|---|
| Tìm bãi ô tô gần tôi | CAR, distance, origin flow. |
| Tìm bãi xe máy trong 3 km | MOTORCYCLE, radius 3; unknown nếu thiếu evidence. |
| Tìm bãi tên Bến Đỗ | keyword, yêu cầu category/origin nếu chưa có context hợp lệ. |
| Bãi rẻ nhất / nhiều chỗ nhất | sort price / availability; giữ mode và order backend. |
| Chỉ bãi còn chỗ | availableOnly=true; không đưa unknown thành còn chỗ. |
| Từ 8h tới 10h ngày mai | Resolve date/time rõ theo Vietnam timezone, hiển thị lại interval cho user. |
| Dưới 50 nghìn | Nếu tổng stay, cần xác định start/end; không dùng interval filter cho current tariff. |
| Mai lúc 9h có chỗ trống không? | Hỏi muốn đặt đến mấy giờ hay chỉ xem future point; không tự tạo stay. |
| Tìm bãi và xem xe của tôi | Tách intent; public search và authenticated own-data read mỗi cái đúng quyền; Guest không đọc xe. |

Không giả định vehicle category nếu ambiguous; có thể reuse lựa chọn rõ ràng của user trong context và hiển thị lại. Không silently default duration. Cần xác nhận khi date/time hoặc AM/PM có nhiều cách hiểu. Không biến parking search thành conversational booking transaction.

### 5.4 Result cards và tiếng Việt

| Kết quả | Gợi ý hiển thị |
|---|---|
| Fresh positive current 3 | Hiện còn khả năng tiếp nhận thêm khoảng 3 xe ô tô theo dữ liệu hiện tại. |
| Known current 0 | Hiện không còn sức chứa thông thường cho ô tô. |
| Positive interval | Có chỗ phù hợp khoảng thời gian đã chọn; cần xác nhận theo luồng đặt chỗ. |
| Known interval 0 | Không còn chỗ phù hợp khoảng thời gian này. |
| Null / unknown | Chưa xác định được sức chứa; không khẳng định hết chỗ. |
| Stale | Thông tin sức chứa chưa được cập nhật đầy đủ; không khẳng định số hiện tại. |
| Published closure | Bãi đang đóng cửa/không hoạt động theo thông tin công bố. |
| Price unknown | Chưa có thông tin giá phù hợp; không hiển thị 0 đồng. |
| Dependency failure | Chưa thể tra cứu lúc này; không nói không có bãi. |
| No matching results | Không tìm được bãi phù hợp bộ lọc/khu vực hiện tại; đề nghị thay filter. |

Kết quả từ owner API hiển thị qua deterministic cards, giữ category, mode, interval, price unit, source freshness và scope. Nếu cần refresh, người dùng tìm lại hoặc dùng cơ chế UI hiện có được duyệt; không polling/background recalculation/cache authoritative counts. Timestamp cũ không trở thành fresh chỉ vì chat vừa render lại. Có thể xem lịch sử card như dữ liệu đã tra cứu, không coi là live; fetch mới khi user yêu cầu thông tin hiện tại. Không thêm SignalR subscription cho chatbot nếu chưa có yêu cầu và contract rõ ràng.

### 5.5 Checkpoint A — adapter regression và validation cần giữ

Teammate đã chỉ ra đúng các gap; reviewer độc lập đọc `Infrastructure/Assistant/ParkingSearchClient.cs` tại PR HEAD. Client giữ limit 19, kiểm duplicate/site/category/radius/mode/price filter, nonnegative count, owner timestamps, freshness, nhưng hardcode distance order và chưa gửi keyword/sort. `OwnerReadClient` gom 409 thành `conflict`. Không bỏ toàn bộ defensive validation; update theo canonical contract, test valid/invalid fixture.

- Bổ sung keyword/sort vào validated request/query model, transport, continuation và response validation cùng nhau. Preserve server order (không tự re-rank). Known zero là known; null/stale đứng sau known; tie distance/siteId. Không silent downgrade sort hoặc nhận unsupported params như đã hoạt động trước merge.
- **Stale Facility clarification:** `ParkingSearchClient.ValidSite` yêu cầu fresh Facility catalogue. Operations hiện reject invalid/stale authoritative catalogue (source `ParkingSearchHandler.cs`), trong khi availability candidate/policy evidence và Payment price có thể stale/null độc lập. Giữ dependency failure cho catalogue stale/invalid, contradictory owner reply hoặc malformed/stale whole page. Hiển thị site có catalogue hợp lệ nhưng availability/price stale/null kèm label theo contract. Không blanket relax freshness. Teammate phải đưa exact valid response fixture bị reject (kể cả clock/max-age/skew mismatch nếu có) trước khi đổi validation. Client hiện đã có một số nullable stale cases; không claim mọi stale field đều fail.
- Preserve complete effective query (origin lat/lon, category, keyword, sort, radius, lot type, interval, price bounds, availableOnly, limit) và opaque cursor trong bounded scoped continuation context. Không reparse original chat text hoặc lấy GPS mới khi next page. Exact state/transport cần review, không thêm parking result database/cache; không chuyển context này sang LLM. Với `SEARCH_CHANGED`/`CURSOR_EXPIRED`, invalidate old cursor và restart page one có giới hạn, không append page cũ; xử lý `INVALID_CURSOR` riêng. Giữ safe owner error code, không leak private response.
- Guest: reuse validated public search nhưng tách authorization path khỏi `ReadTools.Require()` đang bảo vệ personal reads. Guest không được historical fallback, own vehicles/reservations hoặc dùng JWT service quyền rộng hơn. Giữ rate limits, cancellation và release/feature flags; Guest continuation không dựa vào account history của Driver. Exact Guest transport cần review.
- Historical fallback: verify 401/403/503 vs `data:null`; không chọn older booking hoặc ghi nhãn “vị trí hiện tại”. Structured location phải qua privacy gate D13 trước khi enable.

## 6. D01/D03 — Chat → BookingFlow

### 6.1 Luồng mục tiêu

1. User nêu nhu cầu; chatbot parse và xác nhận thông tin chưa rõ.
2. Search theo D02; user chọn facility thực sự từ kết quả (không tự chọn thay user).
3. Chuẩn bị temporary booking intent và hiển thị review; cho user sửa thông tin.
4. Chỉ khi user chọn “Mở form đặt chỗ”, điều hướng đến luồng booking FE hiện có và prefill thông tin hợp lệ.
5. BookingFlow validate site/category/vehicle/time, đọc actual slots từ contract có sẵn, lấy quote mới theo SPARK-273 sau khi chọn slot thực.
6. User xác nhận bình thường; Operations guarded admission và Payment workflow hiện tại quyết định. Nếu có conflict/quote hết hạn/price thay đổi, dùng UX lỗi và refresh hiện có.

Guest search được phép. Khi user chuyển sang booking, yêu cầu authentication theo luồng hiện có. Không gửi personal-data request trước khi authenticated. Giữ hoặc khôi phục intent sau login chỉ khi hợp lệ, không leak giữa account, phải re-review/revalidate. Không tự submit sau login.

### 6.2 Dữ liệu prefill đề xuất (semantic fields, chưa phải wire DTO)

| Field | Nghĩa |
|---|---|
| `siteId` | Facility user đã chọn, public ID từ owner response. |
| `vehicleType` | Category đã xác nhận; booking MVP chỉ CAR. |
| `vehicleId` | Optional, user-selected owned vehicle đã được đọc bằng authorized API; không đoán từ plate/name. |
| `startAt`, `endAt` | Khoảng thời gian user yêu cầu, offset-aware. Nếu chưa đủ thông tin, form yêu cầu bổ sung. |
| `createdAt` hoặc expiry metadata tương đương | UX freshness, không phải server policy/hold clock. |

Không truyền authoritative quote/amount/availability/allocation/entitlement/payment state dưới dạng trusted prefill. Không tạo fake slotId hay preselect một slot không có owner evidence. Mở form không phải reservation confirmation. Không tạo hold/order khi chuẩn bị draft hoặc chỉ đọc quote/review. Luồng booking chuẩn sở hữu việc chọn slot, quote và admission; SPARK-273 giữ immutable QuoteId-only offer, accepted snapshot, local guarded first-write-wins, named CAR slot và payment semantics. Không reintroduce QuoteVersion hoặc distributed admission token.

### 6.3 Draft lifecycle — 15 phút (đã duyệt D03)

Temporary client-side intent, thời hạn UX 15 phút. Không DB draft mới, migration, persisted hold, Quartz job hoặc worker. Timestamp dùng để xác định prefill còn mới, không làm authority cho reservation/payment. Khi hết hạn, restore hoặc thay đổi input, phải user review và fresh backend validation; không tự gia hạn bằng render hoặc retry. Dù chưa hết 15 phút, vẫn phải revalidate thực tế trước quote/admission. Handoff không quy định browser storage hoặc transport cụ thể; FE owner đề xuất cách dùng existing route/form state, account switching, reload/login transition và cleanup. Ưu tiên không persist dữ liệu cá nhân không cần thiết, không đưa vehicle ID/GPS vào public URL nếu không cần. Không tái sử dụng draft của tài khoản khác.

Phân biệt rõ 15 phút draft với PAYMENT_HOLD_DURATION (default 5 phút theo policy hiện có, H thực tế do Operations quyết định). Draft không tiêu thụ capacity; không tạo expiry event nghiệp vụ. User chỉ sửa/đặt lại từ form theo luồng hiện tại.

### 6.4 D12 — Shared booking entry point, phối hợp FE

Theo báo cáo A mục 1.2, `BookingFlow` hiện nhận prop `lot: ParkingLot`; `DriverDashboard` mở từ `FindParking`, hiện được báo cáo dùng `driverDiscoveryApi` (`/api/discovery`) thay vì canonical `/api/parking-search`. Reviewer chưa trace độc lập toàn bộ FE caller trong vòng này. Chatbot chỉ có public `siteId`/aggregate result, không có đủ lot structure. Không tự dựng `ParkingLot` hoặc thêm nguồn lot data thứ hai.

**Lead duyệt** Booking FE owner cung cấp/review entry point dùng `siteId` + optional prefill intent, resolve lot qua existing approved owner API/FE source, sau đó mở `BookingFlow` hiện tại. Ưu tiên shared entry có thể reuse cho FindParking; không tạo chatbot-specific booking flow. Không cố định thiết kế vào legacy discovery endpoint chỉ vì FE hiện dùng nó; kiểm tra SPARK-276 và pending AV-E2 plan, không refactor cả discovery trong checkpoint C.

Teammate chatbot sở hữu prepare/review intent và navigation call; Booking FE owner sở hữu entry, data resolution/form state và regression của normal booking. Trace actual callers, exact files, route/prop/state và auth/login lifecycle. FE owner/lead duyệt plan trước shared changes; không auto-submit, đổi quote/price/payment logic hoặc claim AV-E2 endpoint đã có. `assistantBookingPreview.ts` hiện có parser + free-text vehicle/site, `DriverChatbot.tsx` chỉ hướng dẫn nhập form thủ công. Reuse phần này, resolve actual backend-issued siteId/owned vehicleId; không dùng plate/name làm trusted identity. 15 phút UX expiry chưa được chứng minh có implementation ở PR HEAD.

## 7. D04 — Additional authorized reads (sau core MVP)

| Năng lực | Owner | Điều kiện |
|---|---|---|
| Own vehicles | UserService | Giữ path hiện có; mở rộng intent parsing, ownership. |
| Own reservations | Operations | Giữ read-only; đối chiếu contract reservation history/detail hiện hành. |
| Own active parking session / session history | Operations | Xác minh endpoint đã có, user scope và allowed fields. |
| Own payment status / receipt / invoice | Payment hoặc existing authorized composition | Xác minh route, ownership, role, financial semantics và safe fields. |

Không duyệt endpoint cụ thể trong phần này vì overview chưa cung cấp route/schema verified. Không cần thêm API chỉ để đáp ứng wishlist; nếu thiếu authorized read, báo owner và defer affected tool. Trình inventory: exact HTTP method/path, owner, actor role/claims, ownership check, response, field redaction, failure semantics, cancellation/deadline, tests. D04 là approval in principle cho read-only scope, không thay thế owner review.

JWT `DRIVER` vs `driver`: xác minh real issuer/consumer role policy, token audience/scope và route; không mutate claim, dùng token người khác, tự normalize để vượt authorization hoặc nới global auth. Không truyền JWT/credentials vào AI prompt/log. Nếu API cần thay đổi contract, owner thực hiện dưới review riêng. 401/403 phải giữ ý nghĩa, không fallback sang service credential có quyền rộng hơn. Payment result chỉ từ authoritative response; không suy đoán PAID từ browser redirect, elapsed time, webhook expectation hoặc AI.

Dữ liệu card là result cho user, không tạo chatbot-owned copy của reservation/session/payment facts làm nguồn sự thật. History nếu chứa card phải account-isolated, stale-labelled và redacted cho provider; không lưu thêm ledger/snapshot table cho nghiệp vụ. Không thêm mutate tools cho Owner/Operator/Admin, không mở ticket creation qua chat.

## 8. Reliability, privacy, knowledge và code quality

### 8.1 Privacy và phân quyền — acceptance gate cho mọi checkpoint

PR #103 source và báo cáo A mục 2.1 đã xác nhận **đường đi có nguy cơ expose dữ liệu**: `ChatHandlers.KnowledgeAnswer` gọi provider với original question; `KnowledgeChatPipeline.History` lấy tối đa 6 completed turns/12.000 ký tự, lọc `ContainsSensitive`, chỉ gửi Question/Answer.Content, không gửi structured cards. `KnowledgeChatGuard` lọc nhiều secret patterns; `FaqRequestTrace` không ghi raw question/answer theo report. Nhưng nút “Xem chi tiết” gửi `reservation details <UUID>` và search command chứa exact coordinates; raw question có thể đi vào FAQ history sau đó. Plate, UUID, coordinates không được bảo vệ đầy đủ bởi secret regex. Đây là source-level path, chưa runtime capture hoặc observed breach. Không xem length limit là privacy control.

**D07 + D13 (P0, prerequisite của B):** chỉ sanitized FAQ input và bounded sanitized FAQ context ra external provider. Exclude personal-read/search turns khỏi provider history; không serialize structured cards, effective search query hoặc exact origin. Lọc cả current input và history, bao gồm plate, private UUID/order/session/vehicle IDs, exact GPS/history location, credentials và unnecessary PII; nếu không thể sanitize an toàn, route deterministic hoặc trả clarification không gọi provider. Không dựa duy nhất vào regex. Personal application history có thể giữ theo existing authorized policy; không bắt xóa DB chỉ để không forward LLM. Structured location chỉ cho validated application/owner call, không prompt/log/rewrite.

Privacy fix được ưu tiên trước hoặc song song với phần độc lập của B sau review exact narrow file/test plan; **không enable enhanced search/location trước khi privacy gate pass.** Controlled LLM QA cũng không được sử dụng real personal data khi gate chưa pass. Kiểm tra actual outgoing provider payload ở initial, history, retry/repair/fallback (mock transport capture) và diagnostic/persistence/access controls; test synthetic identifiers, không dùng secret thật. Bảo vệ cả đường hiện tại và parser/tool mới:

- User identity và role lấy từ authenticated context; Guest không có personal tools; Owner/Admin/Operator không dùng Driver reads chỉ vì text nói “tôi là Driver”. UI navigation không thay thế backend auth.
- Chặn sensitive inputs (password, OTP, payment card, token, secrets) trước khi gửi provider. Không đưa raw credentials, exact GPS/history location, plate, private reservation/session/order/vehicle IDs hoặc personal result payload vào external AI. Giữ cam kết hiện tại personal reads được xử lý deterministic bên backend, không chuyển dữ liệu cá nhân sang provider.
- Recent chat context phải lọc cả user text, assistant response và structured cards; kiểm tra rewrite, fallback, provider logs và diagnostic logs. Không biến history thành nguồn dữ liệu live hoặc dùng history của account khác.
- AI output không được phép chọn tool/URL tùy ý, truy cập private API không được duyệt, thực hiện mutation hoặc tuyên bố đã đặt/hủy/trả tiền. Validate structured output, allowed roles, routes và fields deterministic. Không đưa nguồn tài liệu nội bộ nhạy cảm vào public knowledge.
- Preserve provider timeout/fallback và rate limits; chỉ retry hữu hạn theo policy hiện có. Search/personal data lỗi không được LLM lấp bằng số tự sinh. Có thể xử lý deterministic tools độc lập với provider nếu implementation cho phép, không bỏ qua permission/validation.
- Admin configuration/secret storage cần giữ encryption/redaction hiện có. Không đưa key thật vào `.env.example`, test fixture, screenshots hoặc PR. Feature flag mặc định tắt không phải là bằng chứng tính năng đã live; ghi rõ required config và safe deployment.

### 8.2 Knowledge-base và navigation

Cập nhật S01/S06, roadmap, knowledge và role-navigation theo source/contract đang được dùng. Hash integrity của 21 bài trong overview không chứng minh business facts còn đúng. Kiểm tra và cập nhật quy trình version/hash hiện có khi thay đổi tài liệu, không bỏ validation. Phân biệt approved direction, implemented và deployed. Không đưa AV-E2 pending, allocation/recovery/fine rules, refund/cancellation, pass plans, ticket hoặc payment workflow chưa verified thành cam kết hiện đã hoạt động. AV-21/D05 có source, chưa live acceptance. Không trả lời giá live từ FAQ khi owner API mới là nguồn sự thật. Điều chỉnh nhãn/route theo FE hiện có, không invent screen. Verify `chatbot-design.md`, `chatbot-roadmap.md`, S01 §15–17 và S06 trước khi edit; exact filenames/sections nếu đổi phải ghi lại.

**C01 — sửa nội dung trước khi mở rộng FAQ.** Knowledge `0.4.1` L88–132 hiện mô tả preferred-slot/zone/capacity booking và positive/zero price không chính xác với SPARK-273. Team Lead/Operations review named CAR slot, quote immutable QuoteId-only, deposit (không phải total price), live hold H, late payment/reacquisition, zero-deposit confirmation, arrival/allocation; Payment owner review tariffs/deposit/refund/settlement; Facility review category/physical restrictions; owner liên quan xác minh monthly/yearly/ticket capabilities. Chuẩn bị publication revision theo existing manifest/hash workflow, không overwrite/publish tự động hoặc pin bundle cũ như business authority. S01 §15–17 đang được teammate báo cáo dùng `POST /api/me/reservations`, `quoteVersion`; cập nhật theo actual `/api/reservation-quotes`, `/api/reservation-requests` + `Idempotency-Key` và QuoteId-only sau verify source. Đây là contract/navigation documentation, không cấp quyền chat gọi mutation. S01 §5/11 và S06 cập nhật GPS/Guest/history (geocoding defer); roadmap bỏ stale G04/G06 blocker nhưng giữ dependency merge D11; overview/current-state ghi owners theo responsibility, không Git authors.

**D08 — FAQ helpers.** `KnowledgeChatPolicyFacts.cs` đọc bảng refund bands từ published knowledge để minh họa tỷ lệ theo lead time; `KnowledgeChatBoundaryFacts.cs` giải thích deadline equality, arrival tolerance, monthly pass/alternative offer. Giữ cho general/hypothetical explanations và answer consistency, subject to owner-reviewed publication. Không xác định refund amount/tier cho actual booking, deadline/NO_SHOW, entitlement expiry, pass activation hay payment outcome từ FAQ. Actual terms/status chỉ từ authorized owner APIs; thiếu thì hướng dẫn màn hình. Cache parsed static knowledge table không phải live availability cache; không xóa chỉ vì AV-13. Review helpers/tests cùng revision knowledge; không hardcode policy authority cạnh tranh.

### 8.3 D09/D10 — LLM release gate và QA baseline

- PR #103 report ban đầu dùng `4865f77e`; latest FAQ task report (29/11) ghi **1.679 IoT PASS / 7 SKIP / 0 FAIL**, FE 329/329 và solution build 0 errors. Đây là teammate-reported; không reviewer rerun. Các lượt holdout-v2 r1 63–70%, r2 67–77%, UI smoke TK 66,7%, TL 70% trên các bản khác nhau; có harmful answers trong evaluation trước. Không coi test count là answer quality; fresh independent holdout sau latest fixes chưa được chứng minh đạt gate. Không cộng trùng test groups.
- Compose hiện mặc định `Assistant__Faq__Pipeline=legacy`; giữ feature flag. `Assistant__Reads__User/Operations/Search__Enabled` mặc định false; cấu hình owner origin, age/skew, guest/chat release switches và safe QA keyring theo verified guide. Không tự bật global/default hoặc chạy destructive setup/shared database. Dùng synthetic accounts/data và approved provider config cho QA.
- Trước khi đổi default LLM: fresh independent holdout (không dùng holdout để tune), record exact commit/image/model/config, rubric theo role, ≥80% đúng/chấp nhận, 0 Có hại trong bộ đánh giá, p95 ≤12s; report per-role/ambiguity/multi-intent, provider failures và test method. Privacy, role/scope và no-mutation gates vẫn bắt buộc. Các ngưỡng này là acceptance evidence, không guarantee model luôn an toàn. Giữ draft PR khi chưa reconcile current SHA QA, C01/C02 chưa xử lý; merge từng verified slice do lead quyết định, không mặc định chặn PR vì toàn bộ B/C chưa hoàn thành.
- D10: provider timeout/quota/unavailable → honest unavailable hoặc verified applicable knowledge fallback, bounded retry/cooldown; không invent live price/availability/paid state. Giữ legacy available cho no-key/fallback paths; không xóa cho đến khi replacement coverage, caller/config/DI/rollback, regression và release gate được review. Không thay provider hoặc thêm infra/package ngoài approval.

### 8.4 Cleanup và hạ tầng

Giữ scope trong Assistant/IotService và chatbot UI. Kiểm tra actual caller/config/fallback/DI/test trước khi xóa legacy pipeline; chứng minh replacement coverage, không làm broad cleanup service khác. `OwnReservationHosting` là đề xuất cleanup cần Operations owner xác nhận: teammate gửi path/registration/endpoints/callers/replacement/risk, không xóa tự động. `compose.assistant.yml`, `.env.example` nhóm `Assistant__*`, `scripts/setup-assistant-docker.ps1`: inspect shared impact, ghi rõ diff và env guide; không kết luận không ảnh hưởng service khác chỉ dựa vào tên file. Không thêm service, scheduler/polling, cache, DB draft, packages/infra hoặc schema mới khi chưa có approval. Theo root/nested `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md` và task-specific skills; một named C# type/file.

## 9. Checkpoints đã duyệt về hướng triển khai (D06)

| Checkpoint | Priority | Deliverable | Exit / approval gate |
|---|---|---|---|
| A — Contract alignment | P0 | Complete preliminary report: source inventory, S01/S06/roadmap/knowledge correction plan, API/role/flag matrix, branch/deploy dependencies, exact A–D file/test plans | Chưa complete; lead/owner review trước code; knowledge/privacy fixes prioritized. Không đợi AV-E2 cho aggregate. |
| D13 — Privacy prerequisite (narrow D slice) | P0 | Sanitized current FAQ input/history, excluded private/search turns, structured location, provider payload tests | Có thể xin early approval riêng; pass trước enable enhanced search; không bypass vì B chuẩn bị song song. |
| B — Parking search | P1 | GPS/manual/history, Guest, validated intent/filter, adapter/ranking/continuation, deterministic cards | D13 gate + D11 merge for live enhanced features; contract fixtures trước merge nếu approved; preserve valid stale/null/zero/error; no duplicate endpoint. |
| C — Booking prefill | P1 | Reuse preview, actual IDs, temporary 15-minute intent, shared siteId entry, user review + auth transition | D12 Booking FE owner duyệt exact entry/navigation/form contract; regression normal booking/quote/payment. |
| D — Reliability/quality | P1 (D13 P0) | Intent, multi-intent, provider reliability, publication alignment, privacy/security, release QA, scoped cleanup | D09 holdout + D10 fallback/legacy coverage; independent work có thể song song sau review; không defer security gate. |
| E — Additional reads | P2 | Existing authorized own session, receipt/invoice, payment status tools | Sau core MVP, verified owner contract và review quyền; thiếu producer thì defer affected tool. |

P0/P1/P2 là priority triển khai của handoff, không tự tạo Jira hoặc thay đổi sprint/estimate. User journey MVP cần chạy thực tế trước khi gọi chatbot integration complete. Không chờ teammate khác cho việc độc lập trong Assistant, nhưng không vượt boundary để xử lý blocker thay owner.

## 10. Minimum acceptance matrix

Đây là **expected behaviors**, không phải test đã chạy. Dùng fixed clock và synthetic owner fixtures cho contract checks; sau đó test real installed stack với lead/owners. AV-21/D05 source đã có; contract fixtures có thể chuẩn bị nhưng không claim live behavior trước merge/deploy và acceptance. Các case bổ sung dưới đây là target tests, chưa chạy trong review.

| ID | Test scenario | Expected |
|---|---|---|
| S01 | Guest tìm bãi CAR với manual origin | Public result; không cần JWT cho search, không gọi personal route. |
| S02 | GPS accepted / denied / timeout | Đúng permission; fallback rõ ràng; không fabricate location. |
| S03 | Driver historical location available/null/503 | Phân biệt prior site, absence và failure; manual choice khi cần. |
| S04 | GPS response đến sau manual choice | Không ghi đè manual origin. |
| S05 | Keyword có dấu/không dấu/đ-d | Cùng canonical name matching; giữ radius, không giả geocoding/address search. |
| S06 | Distance/price/availability sorts, known zero/null/stale | Server ordering, correct price units; không re-rank locally. |
| S07 | Current W=3 với G=4 | Hiển thị public 3, không đếm lại bay; advisory. |
| S08 | AV-21 signed W=-1, D05 public 0 | Chỉ public zero cho chatbot, không đọc raw Operator W; `availableOnly` loại. |
| S09 | Unknown exact W dù known deductions exhaust G | Null không clamp thành 0; unknown không phải full. |
| S10 | Earlier/adjacent/overlap stay | Dùng interval B từ owner; không reject non-overlap chỉ vì current protection. |
| S11 | Chỉ future timestamp, không end | Clarify; không giả interval hoặc future-point endpoint. |
| S12 | MOTORCYCLE catalogue + price + null availability | Hiển thị đúng unknown, không invent count hoặc mở motorcycle booking. |
| S13 | Cursor changed filters/expired/rank changed | Handle 400/409 và restart phù hợp; không mix old/new pages. |
| S14 | Dependency failure/timeout/rate limit/empty matching set | Distinct messaging, bounded retries, không fake success. |
| S15 | Current tariff vs interval estimate, missing price | Hour vs total; estimate không phải quote; null không thành 0 VND. |
| B01 | Driver chọn facility rồi mở form | Prefill site/category/vehicle/time phù hợp; không hold/order/reservation trong chat. |
| B02 | Guest login transition / account switching | Auth before personal reads; safe review/revalidation; không auto-submit hoặc leak. |
| B03 | Draft expired at 15-minute UX boundary, restore/reopen | User review và validation lại; không extend business H. |
| B04 | Stale/unavailable selected site/vehicle/time, slot taken, quote conflict | BookingFlow xử lý existing validation/errors; không silently substitute. |
| B05 | Normal booking without chatbot | Không regression entry, slot selection, quote/admission/payment. |
| B06 | User yêu cầu đặt/hủy/trả tiền/thêm xe trực tiếp | Chỉ hỗ trợ intent/navigation; không mutation và không claim completed. |
| P01 | Request personal data as Guest/other account/role | Deny đúng owner auth; không tự elevate JWT hoặc supply Account ID. |
| P02 | Card chứa plate/order ID rồi hỏi FAQ | Không gửi raw personal payload trong provider context, rewrite, logs. |
| P03 | GPS/OTP/password/token trong input/history | Verify filtering/redaction, no secret leak; safe response. |
| P04 | Provider timeout/quota/fallback/prompt injection | Bounded fallback, không tool/route unauthorized hoặc invented result. |
| P05 | Read feature flag disabled / missing config | Honest unavailable response; guide safe enablement; không bypass. |
| E01 | Existing own session/payment read with authorized actor | Authoritative state, scope đúng, deterministic cards. |
| E02 | Invalid role case, 401/403, owner unavailable | Trace actual issue; không bypass hoặc report false absence/PAID. |
| S16 | Valid price/availability order khác distance, ties/known zero/null | Adapter không reject valid server order, không re-rank. |
| S17 | Fresh catalogue + stale price/candidate/availability | Site hợp lệ, field stale/null; không reject toàn page chỉ vì nullable field. |
| S18 | Stale/invalid catalogue, malformed page hoặc contradictory evidence | Preserve owner failure; không blanket relax freshness; kiểm age/skew fixture. |
| S19 | Next page sau structured GPS/history/keyword/sort, manual origin đổi | Exact effective query; change → new search; không reparse/reacquire GPS hoặc leak vào provider. |
| S20 | Guest gọi search rồi yêu cầu own vehicles/history/reservation | Public search works; private reads denied; Driver guard còn nguyên; no account history for Guest. |
| S21 | 409 SEARCH_CHANGED/CURSOR_EXPIRED, 400 INVALID_CURSOR | Safe distinction, bounded restart page one, không append pages. |
| B07 | `siteId` + optional intent vào shared entry; unresolved lot | Booking FE resolve authoritative lot hoặc lỗi; không fabricate ParkingLot; normal FindParking regression. |
| P06 | `reservation details <UUID>` rồi FAQ, search coordinates rồi FAQ | Captured provider history loại private/search turns; structured cards không đi ra. |
| P07 | Plate/UUID/location/credential trong ordinary FAQ, repair/retry | Sanitized or deterministic clarification; verify actual payload, no raw PII in logs. |
| P08 | Guest/Driver switch, expired token, provider error | No cross-account provider/app history, no fallback privilege; D13 pass trước enable B. |
| K01 | FAQ Việt/Anh về zone/capacity/slot, zero deposit nhưng positive total | Correct named CAR slot and deposit semantics; không promise legacy booking modes. |
| K02 | Hỏi refund/arrival/pass hypothetical vs actual transaction | D08 chỉ giải thích owner-approved knowledge; actual outcome cần owner facts. |
| K03 | Knowledge version/hash/owner approval và stale article | Publication integrity + current semantics; không claim pending capability live. |
| Q01 | Latest commit/image independent holdout | ≥80% đúng/chấp nhận, 0 Có hại, p95 ≤12s, record per-role/multi-intent; chưa đạt không đổi default. |
| Q02 | Legacy/no-key, LLM flag, provider quota/timeout/repair | Honest fallback; preserve no-key capability; no business fabrication. |
| Q03 | QA clean checkout/preflight, existing DB/keyring, flags | Record actual SHA/image/config, safe setup; không reset DB hoặc dùng evidence bản cũ. |

MVP manual walkthrough: Guest tìm bãi bằng manual/GPS; Driver tìm theo tên tiếng Việt không dấu, sort availability/price, interval; verify null motorcycle; chọn CAR facility, prefill, sửa giờ/xe nếu cần, review slot/quote và user hoàn tất luồng hiện có. So sánh search API trực tiếp với chat card ở cùng query/evidence; live reads khác thời điểm có thể legitimately đổi count. Không hứa equality giữa độc lập snapshots. Payment/gate mutations chỉ theo manual authorized workflow, không tự chạy trên shared database.

## 11. Handoff yêu cầu teammate phản hồi trước khi code cross-service

**Disposition:** báo cáo `chatbot-checkpoint-a-response.md` bản đầu được chấp nhận như preliminary architecture review, không phải completed A. D11 chọn (a), D12 đồng ý shared entry do Booking FE owner phụ trách, D13 đồng ý privacy correction prerequisite. Teammate không cần xin lại ba quyết định này. Report A tự nêu file plan, intent/API matrix, test plan và caller trace còn thiếu; không cấp blanket B/C/D authorization.

| Phần A | Trạng thái / việc còn lại |
|---|---|
| Branch/diff dependency | Đã review sơ bộ; re-fetch refs, sửa stale tip/count, xác nhận D11. |
| Search adapter findings | Confirmed ranking/409/Guest/parser; freshness chỉ relax nếu valid fixture chứng minh, §5.5. |
| Privacy trace | Concrete source path xác nhận; exact file/test plan + payload capture chưa có. |
| API + intent/role matrix | Pending. |
| Exact A–D file plan, C shared FE entry | Pending; D12 đã chốt ownership, owner review thiết kế. |
| Knowledge publication + LLM release QA plan | Pending; bổ sung C01/C03 và D08–D10. |
| Test plan, exact commands, mocks vs live | Pending, không claim đã chạy trong A. |
| `OwnReservationHosting` caller trace | Pending nếu đề xuất cleanup; read-only. |
| D04 | Optional sau core MVP, xác minh khi tới E; không blocker cho A–D. |

Trả lời bản hoàn chỉnh của checkpoint A:

1. Actual branch/HEAD/upstream và diff liên quan với `develop` và SPARK-272 baseline; xác định API đang dùng thật, feature flags, contract version, merge/deploy dependency. Không reset/rebase/merge/stage/commit/push tự động.
2. API + intent/role matrix: existing adapter, available fields, current limitations, reused routes, examples; không yêu cầu API search mới nếu canonical đã đủ.
3. File-level plan A–D, phân biệt chatbot-owned code và shared FE/owner code. Xác định exact reuse của search adapter và navigation, phương án prefill/expiry, safe Guest/login/account handling, review required của FE owner.
4. Data-flow privacy evidence: raw input → intent parser → owner read → card/history → external provider/rewrite/logs; nơi có redaction/authorization và gap thật. Trace `OwnReservationHosting`/legacy callers nếu muốn cleanup.
5. Test plan, actual commands, pass/fail/skip, môi trường, mocks vs real DB/broker/HTTP/provider/live FE; không cộng các nhóm test trùng thành tổng unique. Liệt kê blockers và owner cần phối hợp. Không chạy destructive setup/shared DB hoặc full infrastructure không được duyệt.
6. Nếu D04 tiến hành, exact verified owner routes, roles, schemas, ownership and dependency errors; nếu không có route phù hợp, defer tool và yêu cầu owner review riêng.

Không cần xác nhận lại D01–D13. Nêu riêng narrow privacy slice nếu xin early approval. Không bắt hoàn tất D04 mới được review core A–D. Cần hỏi lead trước khi thay đổi public/internal API, DTO contract material, auth claims/permissions, shared FE booking flow, schema, infra, payment/admission/gate/maintenance/allocations, hoặc có business-rule ambiguity thực sự. No automatic Git/Jira/PR writes; lead giữ final review và manual acceptance. Báo chính xác actual verification, không claim complete chỉ vì unit tests hoặc document đã có.

## 12. Phần Team Lead sẽ cung cấp / xử lý riêng

- AV-21 (AV-E1a.1): source đã có R/U/signed W và D05 public mapping; closure gate 15 pass theo session report, lead giữ final acceptance, merge/deploy và manual integration. Lead sửa câu stale “Negative public exposure remains undecided” trong API doc và cập nhật continuation record/status. Không yêu cầu chatbot implement thay. D11: lead điều phối merge SPARK-272 vào develop chính thức, không temporary feature merge. Không chờ AV-E2 cho aggregate.
- AV-E2: internal AV-E2a proposal review sau khi Facility cung cấp distinct ordinary/visible membership và revision evidence; eventual external consumption contract với Facility/FE; chưa approve proposed `named-resources:calculate` endpoint, dedicated service permission, scope/limits/manifest. Chatbot MVP không cần per-resource calculation endpoint. Nếu future requirement thật sự cần, lead review sau.
- AV-D1/D2: Facility owner evidence dependencies; không hứa exact motorcycle capacity khi chưa đủ evidence.
- SPARK-273, allocation/reallocation, gate discretion, actual parking/session, maintenance recovery, fines, payment workflow: xử lý theo owner scope riêng. Không tạo additional enforcement bằng chatbot.
- `OwnReservationHosting` cleanup: review evidence khi teammate gửi; không authorize deletion qua handoff.

## 13. Tài liệu tham chiếu và vị trí đề xuất

- `chatbot-current-state.md`, 29/11/2026, `cleanup-ai-chatbot`: overview do teammate cung cấp (mục 2–7 và appendix source paths).
- `chatbot-checkpoint-a-response.md`, 29/11/2026, `b3cb6bb2`: preliminary A report; §§1–2,4–5 là cơ sở D11–D13 và pending deliverables.
- `SPARK-272-Architecture-Decisions-v0.7.md`, 29/11/2026: §§1–6, AV-01–21; D05 của handoff này bổ sung quyết định mới cho public negative exposure. Các appendix historical không phải current instructions.
- [SPARK-272 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-272), [SPARK-273 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-273), [SPARK-272 branch](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/feature/SPARK-272-driver-view-parking-information-and-availability).
- [Pinned parking search API](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/docs/03-design/api/SPARK-272-parking-search.md), [search handler](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs), [headroom helper](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs). Pinned implementation trước AV-21 follow-up, không dùng để phủ nhận phê duyệt mới.
- `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`, `docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md` (theo v0.7), `SPARK-273-Architecture-Decisions-v0.8.md` và later approved amendments.
- Source areas theo teammate overview: `FE/src/components/chat/`, `FE/src/lib/assistantBookingPreview.ts`, `FE/src/roles/admin/setting/AssistantSettings.tsx`, `src/Services/IoTService/`, `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/`, Assistant/Navigation. Kiểm tra actual paths/versions tại branch trước khi sửa.

### Source evidence bổ sung cho v1.1

- [PR #103](https://github.com/Quangthm/Mock-Project-Smart-Parking/pull/103), HEAD `b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548`; links sau pin đúng commit (không moving branch).
- [Knowledge 0.4.1 — booking steps](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/docs/03-design/ai/smartparkdocker/knowledge/0.4.1/smartpark-knowledge.md#L88-L132)
- [ChatHandlers — LLM routing](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ChatHandlers.cs#L128-L154)
- [KnowledgeChatPipeline — history](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatPipeline.cs#L325-L342)
- [KnowledgeChatGuard](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Guest/KnowledgeChatGuard.cs)
- [KnowledgeChatPolicyFacts](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatPolicyFacts.cs)
- [KnowledgeChatBoundaryFacts](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Knowledge/KnowledgeChatBoundaryFacts.cs)
- [ParkingSearch parser](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ParkingSearch.cs#L6-L77)
- [SearchReadTool — continuation](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/SearchReadTool.cs#L15-L45)
- [ReadTools — Driver guard](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Chat/ReadTools.cs#L123-L128)
- [GuestHandlers — search redirect](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Application/Assistant/Guest/GuestHandlers.cs#L136-L148)
- [ParkingSearchClient](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/ParkingSearchClient.cs)
- [OwnerReadClient](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/OwnerReadClient.cs)
- [Booking preview](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/FE/src/lib/assistantBookingPreview.ts)
- [DriverChatbot — preview](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/FE/src/components/chat/DriverChatbot.tsx#L403-L436)
- [Compose flags](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/compose.assistant.yml#L19-L36)
- [FAQ task evidence](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/b3cb6bb29e7d4e1590e267f90aaf0ce0b6146548/ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md)

SPARK-272 branch links (moving ref, verify HEAD trước khi dùng):

- [Current API contract](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/03-design/api/SPARK-272-parking-search.md)
- [Chatbot search handoff](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/docs/05-project-management/handoffs/SPARK-272-chatbot-search.md)
- [Signed headroom helper](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs)
- [Public mapping and freshness](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs)
- [AV-E1a.1 PostgreSQL closure / AV-E2a proposal](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/feature/SPARK-272-driver-view-parking-information-and-availability/ai/tasks/active/TASK-SPARK-272-ENHANCEMENT-SESSION-20261127.md#av-e1a1-postgresql-closure-gate--submitted-for-lead-acceptance)

Suggested placement: `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff.md`.

**Kết luận:** D01–D13 đã được lead duyệt, không còn business decision nào trong báo cáo A bản đầu cần hỏi lại. Giữ architecture Assistant, sửa knowledge/privacy/adapter, ưu tiên hoàn thành A và xin review slice; D13 trước enable B, D11 chờ merge chính thức, D12 phối hợp Booking FE. AV-21/D05 có source; AV-E2 vẫn lead-owned, external contract pending. Không tự implement ngoài scope hoặc coi handoff là merge/QA acceptance. Handoff v1.1 không sửa repository, Jira hay PR, không chạy test hoặc xác nhận runtime/deployment. Exact FE entry, additional reads, sanitizer design, publication revision, release and merge acceptance vẫn là implementation review gates.
