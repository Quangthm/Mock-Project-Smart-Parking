# SmartPark AI Chatbot — Phản hồi kiến trúc và bàn giao từ Team Lead

**Ngày:** 29/11/2026  
**Trạng thái:** Định hướng nghiệp vụ D01–D06 (8 mục phê duyệt) đã được Team Lead xác nhận; triển khai theo từng checkpoint và review hợp đồng tích hợp.  
**Đối tượng:** Thành viên phụ trách AI Chatbot / Assistant (IoTService), phối hợp với các owner liên quan.  
**Baseline:** `SPARK-272-Architecture-Decisions-v0.7.md`, `chatbot-current-state.md` (nhánh `cleanup-ai-chatbot`), SPARK-273 và các quyết định đã được duyệt.  
**Mục tiêu:** Hoàn thiện trải nghiệm hỏi đáp → tìm bãi → chọn bãi → mở form đặt chỗ điền sẵn → người dùng xác nhận theo luồng đặt chỗ hiện có.

> Đây là phản hồi chính thức về định hướng đã được lead duyệt, không phải yêu cầu viết lại toàn bộ chatbot. Giữ những phần hiện tại phù hợp; sửa những điểm không còn đúng với baseline; không mở rộng trách nhiệm sang service khác. Các đề xuất chi tiết về DTO, component, endpoint mới, quyền, schema và hạ tầng vẫn phải được review trước khi triển khai.

## 1. Kết luận review

Kiến trúc tổng thể chatbot hiện tại phù hợp với MVP: FAQ theo vai trò, tra cứu chỉ đọc qua API service sở hữu, kiểm soát câu trả lời, hướng dẫn người dùng sang đúng màn hình, không trực tiếp thực hiện thao tác nghiệp vụ. Tiếp tục sử dụng Assistant trong IoTService; không cần tạo thêm service, engine hay pipeline nghiệp vụ đặt chỗ riêng.

Cảm ơn phần tổng quan hiện trạng. Những điểm cần điều chỉnh chủ yếu là roadmap tích hợp và cách hiểu dữ liệu availability. SPARK-272 đã có nhiều khả năng mà báo cáo đang mô tả là thiếu. Không cần chờ Facility xây API tìm theo tên, cũng không cần một hệ thống tính chỗ trống riêng cho chatbot.

Ưu tiên MVP là hoàn thành một hành trình người dùng thực sự sử dụng được thay vì mở rộng nhiều công cụ chỉ hoạt động một phần. Read-only tools bổ sung được duyệt có điều kiện nhưng không được làm chậm tìm bãi và booking prefill.

### Phân biệt mức độ bằng chứng

- Baseline nghiệp vụ: tài liệu SPARK-272 v0.7 và phê duyệt D01–D06 trong review ngày 29/11/2026. Phê duyệt mới D05 bổ sung v0.7, không khẳng định code đã thay đổi.
- Hiện trạng chatbot: báo cáo `chatbot-current-state.md` do teammate cung cấp, chưa audit toàn bộ source nhánh `cleanup-ai-chatbot` trong review này. Các tính năng được báo cáo là có chưa đồng nghĩa đã được nghiệm thu runtime.
- API SPARK-272: reviewer đã đọc contract tại commit AV-E1a `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. Không khẳng định đó là tip hiện tại hoặc bản đã deploy. Phải kiểm tra branch/merge/deployment thực tế trước khi nghiệm thu tích hợp.
- Không chạy test mới, sửa repo, Jira, PR hoặc database trong quá trình review/handoff này.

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

Các quyết định trên đã được xác nhận. Không cần hỏi lại về việc có cho GPS, Guest search hay direct mutations trong MVP hay không. Chỉ escalate nếu có thiếu bằng chứng owner, xung đột contract hoặc thay đổi material chưa được phê duyệt.

## 3. Ranh giới trách nhiệm (bắt buộc)

| Owner | Sở hữu / chịu trách nhiệm | Không thuộc scope chatbot |
|---|---|---|
| Team Lead / Operations | Reservation, quote/admission, hold lifecycle, entitlement, allocation/reallocation, parking-session facts, policy/quota, availability engine và authoritative availability reporting; public discovery contract; AV-E1a.1 và AV-E2 | Teammate chatbot không tự sửa engine, admission, gate, allocation, session writer hoặc tạo read model nghiệp vụ cạnh tranh. |
| Chatbot / IoTService | FAQ, intent parsing, validated tool dispatch, authorized read integrations, result cards, navigation, booking intent preparation, AI settings và quality, chat history/privacy | Không sở hữu nguồn sự thật về reservation, giá, occupancy, eligibility hoặc payment; không trực tiếp đọc DB service khác. |
| Facility | Site/floor/zone/slot structure, model mapping, registered stock, category, backup, maintenance/restrictions, authoritative physical observations | Chatbot không yêu cầu API search mới chỉ để tìm tên; không dùng layout counters làm availability. |
| Frontend / booking flow | Location UX chung, navigation, `BookingFlow` và form state, actual slot selection/review/confirmation, login transition | Teammate chatbot không tự refactor luồng thanh toán/đặt chỗ; thay đổi liên module phải được owner review. |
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
    D --> B[Existing BookingFlow]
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
- D05 là bổ sung phê duyệt mới, không phải bằng chứng AV-21 đã triển khai. Lead cập nhật decision record/contract và mapping trong checkpoint Operations; chatbot không sửa handler để thực hiện thay.

### Status và phụ thuộc SPARK-272

| Checkpoint | Trạng thái theo v0.7 / review này |
|---|---|
| Original discovery, Enhancements A–C | Đã hoàn thành; keyword, ranking, historical origin, docs/Postman. |
| AV-A/B/C/E1 | Đã accepted ở mức verification ghi nhận; public CAR protection-aware search đã tích hợp. |
| AV-E1a (AV-20) | Accepted ở mức agent report, commit ghi nhận `e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2`. |
| AV-E1a.1 (AV-21) | Lead phụ trách follow-up: per-bay R, U, signed W, D05 public mapping; chưa xác nhận đã implement/test. |
| AV-D1 / D2 | Named motorcycle / pool production integration blocked do thiếu authoritative owner evidence. |
| AV-E1b | Đề xuất mandatory gate enforcement đã rút; không implement gate writer mới. |
| AV-E2 | Design investigation đã có; internal output phải review sau AV-21; external resource-level contract, auth/limits và owner integration chưa approved. |
| AV-F | Final integration/manual acceptance, live chatbot, FE/3D và loaded performance còn pending. |

MVP slot category exclusive: CAR-only hoặc MOTORCYCLE-only. Không suy ra Facility hiện đã enforce invariant này. Public motorcycle search có thể trả catalogue và giá; khi availability null phải ghi unknown. Không tạo motorcycle reservation, không dùng CAR count/legacy pool counters hoặc tỷ lệ chuyển đổi. Không yêu cầu AV-D1/D2 hay AV-E2 hoàn thành để tích hợp public aggregate search CAR hiện có.

## 5. D02 — Contract tìm bãi và location

### 5.1 Canonical API

`GET /api/parking-search` — PUBLIC, Operations, no body, `Cache-Control: no-store`.

Nguồn: [API SPARK-272 tại commit AV-E1a](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/docs/03-design/api/SPARK-272-parking-search.md). Các giới hạn dưới đây lấy từ contract này; kiểm tra phiên bản merge/deploy trước khi tích hợp. D05/AV-21 sẽ được lead cập nhật; phần contract cũ nói gate cần guarded capacity integration đã bị supersede bởi advisory-only AV-21.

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

### 6.4 Phối hợp FE

Teammate đề xuất optional prop trong `BookingFlow.tsx`, có thể cần `DriverDashboard.tsx`, `FindParking.tsx`. Đây là phương án để review, chưa chốt file-level design. Trace actual callers và existing navigation before edit. Ưu tiên change tối thiểu, backwards compatible cho entry flow thông thường; không sửa giá, thanh toán, quote lifecycle hoặc auto-confirm. Trình exact file plan, type/route, account/login lifecycle, expiry handling và regression cases cho booking FE owner/lead duyệt.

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

Overview mô tả personal data không gửi AI nhưng recent chat turns có thể được đưa vào prompt. Đây là **rủi ro cần kiểm tra**, chưa phải kết luận có leak. Trace thực tế request builder, history serialization, logs, provider retry/rewrite, card rendering và account switching. Bảo vệ cả đường đi hiện tại lẫn tool/intent parser mới:

- User identity và role lấy từ authenticated context; Guest không có personal tools; Owner/Admin/Operator không dùng Driver reads chỉ vì text nói “tôi là Driver”. UI navigation không thay thế backend auth.
- Chặn sensitive inputs (password, OTP, payment card, token, secrets) trước khi gửi provider. Không đưa raw credentials, exact GPS/history location, plate, private reservation/session/order IDs hoặc personal result payload vào external AI khi không cần thiết. Giữ cam kết hiện tại personal reads được xử lý deterministic bên backend, không chuyển dữ liệu cá nhân sang provider.
- Recent chat context phải lọc cả user text, assistant response và structured cards; kiểm tra rewrite, fallback, provider logs và diagnostic logs. Không biến history thành nguồn dữ liệu live hoặc dùng history của account khác.
- AI output không được phép chọn tool/URL tùy ý, truy cập private API không được duyệt, thực hiện mutation hoặc tuyên bố đã đặt/hủy/trả tiền. Validate structured output, allowed roles, routes và fields deterministic. Không đưa nguồn tài liệu nội bộ nhạy cảm vào public knowledge.
- Preserve provider timeout/fallback và rate limits; chỉ retry hữu hạn theo policy hiện có. Search/personal data lỗi không được LLM lấp bằng số tự sinh. Có thể xử lý deterministic tools độc lập với provider nếu implementation cho phép, không bỏ qua permission/validation.
- Admin configuration/secret storage cần giữ encryption/redaction hiện có. Không đưa key thật vào `.env.example`, test fixture, screenshots hoặc PR. Feature flag mặc định tắt không phải là bằng chứng tính năng đã live; ghi rõ required config và safe deployment.

### 8.2 Knowledge-base và navigation

Cập nhật S01/S06, roadmap, knowledge và role-navigation theo source/contract đang được dùng. Hash integrity của 21 bài trong overview không chứng minh business facts còn đúng. Kiểm tra và cập nhật quy trình version/hash hiện có khi thay đổi tài liệu, không bỏ validation. Phân biệt approved direction, implemented và deployed. Không đưa AV-21/AV-E2 pending, allocation/recovery/fine rules, refund/cancellation, pass plans, ticket hoặc payment workflow chưa verified thành cam kết hiện đã hoạt động. Không trả lời giá live từ FAQ khi owner API mới là nguồn sự thật. Điều chỉnh nhãn/route theo FE hiện có, không invent screen. Verify `chatbot-design.md`, `chatbot-roadmap.md`, S01 §15–17 và S06 trước khi edit; exact filenames/sections nếu đổi phải ghi lại.

### 8.3 Cleanup và hạ tầng

Giữ scope trong Assistant/IotService và chatbot UI. Kiểm tra actual caller/config/fallback/DI/test trước khi xóa legacy pipeline; chứng minh replacement coverage, không làm broad cleanup service khác. `OwnReservationHosting` là đề xuất cleanup cần Operations owner xác nhận: teammate gửi path/registration/endpoints/callers/replacement/risk, không xóa tự động. `compose.assistant.yml`, `.env.example` nhóm `Assistant__*`, `scripts/setup-assistant-docker.ps1`: inspect shared impact, ghi rõ diff và env guide; không kết luận không ảnh hưởng service khác chỉ dựa vào tên file. Không thêm service, scheduler/polling, cache, DB draft, packages/infra hoặc schema mới khi chưa có approval. Theo root/nested `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md` và task-specific skills; một named C# type/file.

## 9. Checkpoints đã duyệt về hướng triển khai (D06)

| Checkpoint | Priority | Deliverable | Exit / approval gate |
|---|---|---|---|
| A — Contract alignment | P0 | Source inventory, S01/S06/roadmap/knowledge correction, API/role/feature flag matrix, actual branch/deploy dependencies; proposed exact file plan for B/C | Lead review; owner approval cho bất kỳ material cross-service change. Không đợi AV-E2 cho public search. |
| B — Parking search | P1 | GPS permission, manual/historical fallback, guest public search, keyword/category/radius/sort/interval/price/availability, deterministic cards | Contract tests và demo qua canonical API; no new search endpoint; stale/null/zero/error semantics; negative mapping owner dependency được ghi đúng. |
| C — Booking prefill | P1 | User selects facility, temporary 15-minute intent, review, open existing form, authenticated transition | Booking FE owner duyệt exact navigation/form contract; regression normal booking/quote/payment, no direct mutations. |
| D — Reliability/privacy/quality | P1 | Intent recognition, multi-intent, provider failure, privacy/redaction, authorization, cleanup proven obsolete Assistant code | Security tests, feature/config verification; có thể song song A–C nếu độc lập, safeguards không defer. |
| E — Additional reads | P2 | Existing authorized own session, receipt/invoice, payment status tools | Sau core MVP, verified owner contract và review quyền; thiếu producer thì defer affected tool. |

P0/P1/P2 là priority triển khai của handoff, không tự tạo Jira hoặc thay đổi sprint/estimate. User journey MVP cần chạy thực tế trước khi gọi chatbot integration complete. Không chờ teammate khác cho việc độc lập trong Assistant, nhưng không vượt boundary để xử lý blocker thay owner.

## 10. Minimum acceptance matrix

Đây là **expected behaviors**, không phải test đã chạy. Dùng fixed clock và synthetic owner fixtures cho contract checks; sau đó test real installed stack với lead/owners. Với AV-21/D05, synthetic future contract tests có thể chuẩn bị nhưng không claim live behavior trước khi Operations follow-up được merge/deploy.

| ID | Test scenario | Expected |
|---|---|---|
| S01 | Guest tìm bãi CAR với manual origin | Public result; không cần JWT cho search, không gọi personal route. |
| S02 | GPS accepted / denied / timeout | Đúng permission; fallback rõ ràng; không fabricate location. |
| S03 | Driver historical location available/null/503 | Phân biệt prior site, absence và failure; manual choice khi cần. |
| S04 | GPS response đến sau manual choice | Không ghi đè manual origin. |
| S05 | Keyword có dấu/không dấu/đ-d | Cùng canonical name matching; giữ radius, không giả geocoding/address search. |
| S06 | Distance/price/availability sorts, known zero/null/stale | Server ordering, correct price units; không re-rank locally. |
| S07 | Current W=3 với G=4 | Hiển thị public 3, không đếm lại bay; advisory. |
| S08 | AV-21 signed W=-1 (target), D05 public 0 | Chỉ public zero cho chatbot, không đọc raw Operator W; `availableOnly` loại. |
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

MVP manual walkthrough: Guest tìm bãi bằng manual/GPS; Driver tìm theo tên tiếng Việt không dấu, sort availability/price, interval; verify null motorcycle; chọn CAR facility, prefill, sửa giờ/xe nếu cần, review slot/quote và user hoàn tất luồng hiện có. So sánh search API trực tiếp với chat card ở cùng query/evidence; live reads khác thời điểm có thể legitimately đổi count. Không hứa equality giữa độc lập snapshots. Payment/gate mutations chỉ theo manual authorized workflow, không tự chạy trên shared database.

## 11. Handoff yêu cầu teammate phản hồi trước khi code cross-service

Trả lời ngắn gọn theo checkpoint A:

1. Actual branch/HEAD/upstream và diff liên quan với `develop` và SPARK-272 baseline; xác định API đang dùng thật, feature flags, contract version, merge/deploy dependency. Không reset/rebase/merge/stage/commit/push tự động.
2. API + intent/role matrix: existing adapter, available fields, current limitations, reused routes, examples; không yêu cầu API search mới nếu canonical đã đủ.
3. File-level plan A–D, phân biệt chatbot-owned code và shared FE/owner code. Xác định exact reuse của search adapter và navigation, phương án prefill/expiry, safe Guest/login/account handling, review required của FE owner.
4. Data-flow privacy evidence: raw input → intent parser → owner read → card/history → external provider/rewrite/logs; nơi có redaction/authorization và gap thật. Trace `OwnReservationHosting`/legacy callers nếu muốn cleanup.
5. Test plan, actual commands, pass/fail/skip, môi trường, mocks vs real DB/broker/HTTP/provider/live FE; không cộng các nhóm test trùng thành tổng unique. Liệt kê blockers và owner cần phối hợp. Không chạy destructive setup/shared DB hoặc full infrastructure không được duyệt.
6. Nếu D04 tiến hành, exact verified owner routes, roles, schemas, ownership and dependency errors; nếu không có route phù hợp, defer tool và yêu cầu owner review riêng.

Không cần xác nhận lại D01–D06. Cần hỏi lead trước khi thay đổi public/internal API, DTO contract material, auth claims/permissions, shared FE booking flow, schema, infra, payment/admission/gate/maintenance/allocations, hoặc có business-rule ambiguity thực sự. No automatic Git/Jira/PR writes; lead giữ final review và manual acceptance. Báo chính xác actual verification, không claim complete chỉ vì unit tests hoặc document đã có.

## 12. Phần Team Lead sẽ cung cấp / xử lý riêng

- Hoàn thiện AV-21 (AV-E1a.1): R dedup theo effective bay, U correlation, signed W, D05 public mapping và regression ranking/availableOnly/cursor/chatbot; update normative docs/API/Postman. Không yêu cầu chatbot implement thay hoặc wait AV-E2 để gọi aggregate search.
- AV-E2: internal resource result review, eventual external consumption contract với Facility/FE; chưa approve proposed `named-resources:calculate` endpoint, dedicated service permission, scope/limits/manifest. Chatbot MVP không cần per-resource calculation endpoint. Nếu future requirement thật sự cần, lead review sau.
- AV-D1/D2: Facility owner evidence dependencies; không hứa exact motorcycle capacity khi chưa đủ evidence.
- SPARK-273, allocation/reallocation, gate discretion, actual parking/session, maintenance recovery, fines, payment workflow: xử lý theo owner scope riêng. Không tạo additional enforcement bằng chatbot.
- `OwnReservationHosting` cleanup: review evidence khi teammate gửi; không authorize deletion qua handoff.

## 13. Tài liệu tham chiếu và vị trí đề xuất

- `chatbot-current-state.md`, 29/11/2026, `cleanup-ai-chatbot`: overview do teammate cung cấp (mục 2–7 và appendix source paths).
- `SPARK-272-Architecture-Decisions-v0.7.md`, 29/11/2026: §§1–6, AV-01–21; D05 của handoff này bổ sung quyết định mới cho public negative exposure. Các appendix historical không phải current instructions.
- [SPARK-272 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-272), [SPARK-273 — Jira](https://mangamanagement.atlassian.net/browse/SPARK-273), [SPARK-272 branch](https://github.com/Quangthm/Mock-Project-Smart-Parking/tree/feature/SPARK-272-driver-view-parking-information-and-availability).
- [Pinned parking search API](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/docs/03-design/api/SPARK-272-parking-search.md), [search handler](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Application/Discovery/ParkingSearchHandler.cs), [headroom helper](https://github.com/Quangthm/Mock-Project-Smart-Parking/blob/e2cc2e513e5c4c50b1441d3c2f05de3f1efd79b2/src/Services/OperationService/SmartParking.OperationService.Domain/Reservations/WalkInProtectionHeadroom.cs). Pinned implementation trước AV-21 follow-up, không dùng để phủ nhận phê duyệt mới.
- `docs/05-project-management/handoffs/SPARK-272-AV-D1-facility-motorcycle-evidence.md`, `docs/05-project-management/handoffs/SPARK-272-AV-E1a-headroom-and-gate-review.md` (theo v0.7), `SPARK-273-Architecture-Decisions-v0.8.md` và later approved amendments.
- Source areas theo teammate overview: `FE/src/components/chat/`, `FE/src/lib/assistantBookingPreview.ts`, `FE/src/roles/admin/setting/AssistantSettings.tsx`, `src/Services/IoTService/`, `docs/03-design/ai/smartparkdocker/knowledge/0.4.1/`, Assistant/Navigation. Kiểm tra actual paths/versions tại branch trước khi sửa.

Suggested placement: `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff.md`.

**Kết luận:** Hoàn thiện chatbot bằng cách tiêu thụ đúng contract hiện có và hỗ trợ user chuẩn bị thao tác, không tạo nguồn tính toán hoặc luồng nghiệp vụ thứ hai. D01–D06 đã được lead duyệt; các phần implementation-level chưa xác định được ghi rõ review gates. Handoff này không sửa source, Jira hay PR, không khẳng định runtime/deployment đã được kiểm chứng.
