# SmartParking — Phản hồi và bàn giao triển khai AI Chatbot cho demo 04/12/2026

**Ngày:** 01/12/2026  
**Người duyệt:** Technical Lead  
**Người nhận:** Thành viên phụ trách AI Chatbot / Assistant (IoTService)  
**Trạng thái:** Đã duyệt Q1–Q5, C-D14, C-D15 — được triển khai trong phạm vi giới hạn bên dưới.  
**Nguồn:** `chatbot-demo-plan.md` ngày 01/12/2026; Chatbot Architecture Handoff v1.1; SPARK-272 v0.9; SPARK-273.  
**Mốc mục tiêu:** Hoàn thành chức năng chính trước 04/12/2026; dành ngày demo cho smoke test, nghiệm thu và rehearsal.

## 1. Phản hồi của Technical Lead

Anh đồng ý với hướng tập trung vào hành trình **hỏi đáp → tìm bãi → chọn bãi → xem lại thông tin → mở form đặt chỗ hiện có**. Em có thể triển khai các hạng mục đã duyệt bên dưới mà không cần làm lại một vòng kế hoạch kiến trúc tổng thể.

Do thời gian còn hạn chế, ưu tiên hoàn thành chức năng MVP. Các yêu cầu phi chức năng cần nhiều hạ tầng, kiểm thử diện rộng hoặc cơ chế production-grade có thể giản lược hoặc đưa vào follow-up sau demo. Tận dụng implementation và test infrastructure hiện có; không mở rộng scope chỉ để đạt mức hoàn thiện production.

Giữ các ranh giới tối thiểu về quyền truy cập, cách ly tài khoản, dữ liệu gửi AI provider, tính đúng đắn của nghiệp vụ và tài chính. Khi gặp yêu cầu tốn quá nhiều công sức, ưu tiên giảm độ phức tạp của cơ chế hoặc giảm tính năng tùy chọn thay vì tạo thêm nguồn sự thật, bỏ kiểm tra ownership hay trả kết quả nghiệp vụ không đúng.

### Quyết định đã duyệt

| ID | Quyết định | Điều kiện / hướng triển khai |
|---|---|---|
| Q1 | D13 privacy | Triển khai tối thiểu tại provider boundary; bảo vệ input/history/repair/fallback, giữ authorized reads. |
| Q2 | Structured location | Thêm `origin` tùy chọn, tương thích client cũ; không đưa tọa độ vào nội dung chat hoặc provider. |
| Q3 | Checkpoint B | Driver-first; dùng canonical Operations search, không bật enhanced search trước khi D13 tối thiểu đạt. |
| Q4 | Full D12 | FE booking owner cung cấp shared entry theo `siteId` + optional prefill; chatbot chỉ chuẩn bị và gọi entry. C-lite chỉ là fallback điều hướng. |
| Q5 | Local demo configuration | Cho phép `Assistant__Faq__Pipeline=llm` và read flags cần thiết trong môi trường demo được phép; không đổi mặc định hoặc release production. |
| C-D14 | Outdated FAQ containment | Chuẩn bị C01 publication; nếu chưa duyệt kịp, ngăn nội dung sai ảnh hưởng FAQ đang bật. |
| C-D15 | Minimum A preflight và priority | Kiểm tra contract/quyền/source cần thiết trước từng slice; hoãn phần tài liệu và qualification không thiết yếu. |

Các quyết định D01–D13 trước đây vẫn giữ nguyên. C-D14/C-D15 là quyết định bổ sung về kiểm soát triển khai demo, không phải thay thế business rules của D01–D13.

## 2. Baseline và tài liệu áp dụng

Repository: `Quangthm/Mock-Project-Smart-Parking`.

| Hạng mục | Baseline review gần nhất |
|---|---|
| Chatbot branch | `cleanup-ai-chatbot` |
| Chatbot HEAD | `e44aa655b6a881de15ea4460dcf84f81cc93bb40` |
| Official develop / merge PR #122 | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| Merge base | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| PR #103 | Open, draft, chưa merge; 17 commit ahead, 0 behind, 153 changed paths tại lần review |

D11 đã đạt ở mức Git ancestry của baseline trên. Không cần merge/cherry-pick lại SPARK-272 feature branch. Kiểm tra lại HEAD, upstream, index và worktree trước khi sửa; bảo toàn thay đổi không thuộc task.

Tài liệu điều chỉnh:

- `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` — D01–D13, các test ID và gate.
- `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.9.md` — phần normative, áp dụng trước wording cũ về physical authority và availability.
- `docs/03-design/api/SPARK-272-parking-search.md` — public contract hiện hành.
- `SPARK-273-Architecture-Decisions-v0.8.md` và `2026-11-18-SPARK-273-reservation-contract-amendment.md` — reservation/quote/admission/payment.
- Root và scoped `AGENTS.md`, `ai/AGENTS.md`, `ai/rule.md`, `ai/architecture-reference.md`, `docs/07-skills/SmartPark-Coding-Skill-v1.0.md`.

Quyết định mới nhất của Technical Lead ưu tiên hơn tài liệu cũ. Không dùng historical annex để thay normative contract.

### Mức bằng chứng hiện tại

- Reviewer đã kiểm tra độc lập PR metadata, develop ancestry, handoff v1.1, public API contract và các đoạn source trọng yếu của privacy, adapter, paging, Guest dispatch và booking preview; chưa audit toàn bộ 153 paths.
- Báo cáo teammate: merge `4bbe87c5` không conflict, sửa CRLF `19995115`, 62 search tests PASS, IoT 1.679 PASS / 0 FAIL / 7 SKIP. Không coi đây là reviewer rerun hoặc chứng nhận live stack.
- Ba test `operator-provisioning.test.cjs` được báo cáo thuộc FE Owner dashboard; xác định kết quả thực tế và ảnh hưởng, không mặc định chúng pass hoặc fail. Ghi lý do các skip.
- Chưa kiểm chứng đầy đủ FE booking callers, D12 shared entry, provider payload mới, demo configuration và installed-stack journey.

## 3. Scope và quyền sở hữu

| Owner | Trách nhiệm |
|---|---|
| Assistant / IoTService | FAQ, intent parsing, validation, authorized read, result cards, temporary intent, navigation. |
| Operations | Public parking discovery, availability engine, quota/policy, reservation/quote/admission, allocation, session và actual recorded occupation/location. |
| Facility | Registered site/slot/category, structural eligibility, maintenance/emergency restriction, published infrastructure/model facts. |
| UserService | Identity, actor scope, vehicle ownership. |
| Payment | Tariff/estimate và authoritative financial execution/evidence. |
| Booking FE owner | Shared entry, lot resolution, actual slot selection, BookingFlow và form state. |

Assistant chỉ đọc và chuẩn bị (D01). Không trực tiếp tạo/hủy/gia hạn booking, sửa xe, tạo hold/order, thanh toán/refund hoặc thực hiện mutation nghiệp vụ Owner/Operator/Admin. Không đọc database service khác; không tạo engine, projection hay API discovery thứ hai. Không tự sửa Operations, Facility, Payment, UserService hoặc BookingFlow.

Không cần chờ AV-E2c.2, AV-22, AV-24, D08 Facility facts integration hay AV-D1/D2 để dùng public aggregate CAR search đã merge. Không đưa private availability contract, Operator signed W hoặc future-point W vào MVP chatbot. Motorcycle search có thể hiển thị catalogue/giá và unknown availability; không mở motorcycle reservation.

## 4. Thứ tự ưu tiên

| Mức | Deliverable |
|---|---|
| P0 | Minimum A preflight; D13 tối thiểu; C01 containment cho FAQ đang bật. |
| P1 | Structured origin; Driver search; canonical result cards; chọn site thật; temporary intent; D12 shared entry. |
| P2 | Guest public search, last-booked-location, pagination đúng contract, nếu còn thời gian. |
| Sau demo | D04 additional reads; production privacy/security/observability/load qualification; D09 holdout để rollout mặc định; D10 legacy retirement; tài liệu không thiết yếu. |

Có thể chuẩn bị parser/adapter/fixtures độc lập song song với D13. FE booking owner triển khai D12 song song, không chờ toàn bộ B hoàn thành. Không enable enhanced search trước gate D13 tối thiểu. Không cắt quyền kiểm tra business/ownership để kịp demo.

## 5. C-D15 — Minimum Checkpoint A preflight

Trước từng implementation slice, xác nhận actual baseline, file Add/Modify/Delete/Retain, active callers/registrations, owner API/DTO, role và authorization, feature flags, focused test commands. Kiểm tra provider initial/history/retry/repair/fallback trước D13; kiểm tra public contract trước B; thống nhất D12 với FE owner trước wiring.

Không làm lại toàn bộ A. Có thể hoãn full API/intent/role matrix, roadmap và trace cleanup `OwnReservationHosting` không thiết yếu đến sau demo; không tự xóa `OwnReservationHosting` hoặc code service khác.

## 6. Q1 — D13 privacy tối thiểu

### Source evidence và hướng sửa

- `ChatHandlers.cs` L148–154 và `GuestHandlers.cs` L92–98: original message có thể đi vào knowledge pipeline.
- `KnowledgeChatPipeline.cs` L64–73, L325–342: request gồm question/history/articles/computed facts; history lấy text các lượt gần đây trừ lượt bị guard phát hiện.
- `KnowledgeChatPipeline.cs` L211–215: repair gửi previous rejected reply trong revision.
- `KnowledgeChatGuard.cs`: đã có nhiều secret patterns nhưng chưa bảo vệ đầy đủ private business identifiers và exact location.

Đây là exposure path từ source, không phải breach runtime đã được chứng minh.

Reuse `KnowledgeChatPipeline`, `KnowledgeChatGuard`, `ChatHandlers`, `GuestHandlers`, `FaqRequestTrace` và transport/fallback hiện có. Chỉ gửi sanitized FAQ input và bounded safe FAQ context. Chỉ include history được xác định là FAQ an toàn; exclude search/personal-read (kể cả failure/empty không có card), unknown classification, owner result cards, effective query, exact GPS/history location, UUID nghiệp vụ, plate, credential/OTP và PII không cần thiết. Không chỉ dựa vào regex hoặc việc có card.

Kiểm tra cả computed facts, initial, retry/repair/fallback và diagnostic/log/exception paths. Nếu không sanitize an toàn thì deterministic clarification hoặc fallback an toàn, không gửi provider. Giữ existing access control, rate limit, cancellation và legacy/no-key behavior.

**Không làm hỏng legitimate authorized reads:** `reservation details <UUID>` cần identifier để gọi authorized owner API nhưng không được gửi identifier ra provider. Phân biệt guard của business reader và provider-boundary sanitation.

### Giản lược được phép vì deadline

Nếu phân loại history an toàn cần nhiều công sức, có thể **không gửi bất kỳ conversation history nào ra provider trong demo pipeline**; vẫn giữ application history theo quyền hiện có và lọc current FAQ input. Nếu repair không thể sanitize tin cậy, bỏ repair và dùng safe fallback/clarification. Không cần classifier service, schema, DLP infrastructure hoặc privacy monitoring mới.

### Gate tối thiểu

Dùng synthetic identifiers, mocked transport capture thực tế. P01–P03, P06–P08: search/private history không đi ra, current UUID/plate/coordinate/credential không leak, repair/fallback an toàn, authorized reads còn hoạt động, account isolation và legacy/no-key không regression. Kiểm tra log liên quan. Có thể hoãn adversarial testing diện rộng và production monitoring; **không enable enhanced search khi các kiểm tra tối thiểu này chưa đạt**.

## 7. Q2 — Structured location

Thêm field tùy chọn vào `POST /api/assistant/conversations/{id}/messages` và `POST /api/assistant/guest/messages` (Guest khi được triển khai):

```json
{
  "origin": {
    "latitude": 10.75,
    "longitude": 106.7,
    "source": "gps"
  }
}
```

`source`: `gps`, `history`, `manual`; chỉ mô tả nguồn, không cấp quyền. Validate finite latitude [-90,90], longitude [-180,180] và giá trị source. Client cũ omit `origin` vẫn tương thích. Dữ liệu chỉ phục vụ validated search call; không ghép vào message, provider prompt, unnecessary persistent metadata hoặc log. Kiểm tra outbound HTTP diagnostics vì Operations nhận `lat/lon` trong query string.

Giữ `clientMessageId`, `expectedRevision`, idempotency/retry: không silently đổi origin của cùng request identity khi retry. Ưu tiên bounded client interaction state nếu phù hợp; không thêm search context DB/cache. Nếu continuation được bật, giữ nguyên effective query/cursor trong scoped state, không chuyển vào LLM.

Priority origin: manual override rõ ràng → GPS có permission → authenticated Driver historical fallback (nếu triển khai) → manual selection. GPS đến muộn không ghi đè manual choice. Xử lý denied/unavailable/timeout; không bịa default coordinates hoặc yêu cầu user phải biết tọa độ kỹ thuật nếu có thể reuse UI. Guest không có historical fallback. Không thêm geocoding.

## 8. Q3 — Checkpoint B: Driver parking search

Dùng `GET /api/parking-search` hiện có (public, Operations). Reuse `ParkingSearch.cs`, `ParkingSearchClient.cs`, `SearchReadTool.cs`, `OwnerReadClient.cs`/`OwnerReadFailure`, `DriverChatbot.tsx`, `assistantApi.ts` và existing result cards; thêm Guest path nếu kịp.

### Intent và wire contract

Deterministic structured parser/validation, không bắt buộc gọi external LLM để search. Category `CAR`/`MOTORCYCLE`, radius, keyword, sort, availableOnly, paired interval, interval price bounds. Hỏi lại khi thiếu category hoặc thời gian mơ hồ; không tự tạo endAt cho future-point request. Dùng `Asia/Ho_Chi_Minh` và offset-aware timestamps.

| Query | Contract hiện hành cần giữ |
|---|---|
| `lat`, `lon` | Required finite, trong khoảng tọa độ hợp lệ. |
| `vehicleType` | `CAR` hoặc `MOTORCYCLE`. |
| `radiusKm` | Default 5; >0, <=50. |
| `lotType` | Optional `outdoor`, `basement`, `multi_storey`. |
| `keyword` | Published facility name substring, trim <=100; canonical Vietnamese accent folding incl. đ/d; không search address/fuzzy/geocode. |
| `sort` | `distance` (default), `price`, `availability`. |
| `availableOnly` | Fresh exact positive public count. |
| `startAt`, `endAt` | Cặp ISO timestamps có offset; start < end; stay <=24h; start <=7 ngày tới; theo actual canonical validator. |
| `minTotalVnd`, `maxTotalVnd` | Nonnegative integer, interval-only; không áp vào hourly tariff. |
| `limit`, `cursor` | Canonical limit 1–50; giữ existing bounded client limit nếu phù hợp; opaque cursor, cùng effective query, expiry 5 phút. |

Keyword vẫn cần origin/radius; no match chỉ có nghĩa không match bộ lọc/khu vực hiện tại. Giữ 5 giây canonical search deadline, cancellation và existing bounds; không fan-out per slot.

### Adapter và cards

Source tại HEAD review: `ParkingSearchClient.cs` L40–43 bắt distance order; `SearchReadTool.cs` L15–36 reparse initial question; `OwnerReadClient.cs` L115–116 gom 409 thành conflict; owner transport kiểm current Driver actor. Sửa đúng các gap, không rewrite toàn bộ.

Gửi keyword/sort, giữ thứ tự server (không tự rank lại), giữ defensive category/site/radius/integrity/freshness validation. Chỉ nới freshness nếu có exact valid response fixture bị reject. Fresh catalogue với stale/null price hoặc availability khác với stale/invalid catalogue hay malformed whole page. Giữ known zero, null, stale và closure.

| Kết quả | Diễn giải |
|---|---|
| Current count >0 | Khả năng tiếp nhận thêm xe thông thường, advisory, không phải distinct physically free bays hoặc cam kết gate. |
| Interval count >0 | Bookability của toàn bộ stay; vẫn phải chọn slot và quote/admission thật. |
| Known zero | Không còn ordinary headroom hoặc compatible whole-stay capacity theo mode. |
| Null / stale | Chưa xác định được, không nói hết chỗ. |
| Published closure | Bãi đóng theo authoritative facts. |
| `tariff` / `hour` | Giá theo giờ. |
| `estimate` / `total` | Ước tính cả stay, không phải quote. |
| Missing price | Chưa có giá, không biến thành 0 VND. |

Public hiện chỉ expose exact counts; minimum-only/unknown trả null. Không tự tính G/W/B, protection, quota, signed deficit hoặc lower bound mới. Không dùng current headroom loại future interval. Không tự clamp; Operations đã map `max(0,W)` cho exact W. Không cache/recalculate authoritative count, không polling hoặc boundary network timer.

Cards deterministic, giữ category/mode/interval/price unit/freshness; user chọn bằng actual `siteId`. Không LLM tự sinh kết quả khi API/provider lỗi. Phân biệt validation, empty, 401/403, 429, 503, 504. Search không tạo quote/order.

### Pagination (tùy chọn)

Nếu bật next-page, phải giữ exact effective origin/category/keyword/sort/radius/lotType/availableOnly/interval/price/limit/cursor; không reparse chat text hoặc lấy GPS mới. `409 SEARCH_CHANGED` / `CURSOR_EXPIRED`: invalidate và bounded restart page one, không append old pages. `400 INVALID_CURSOR`: xử lý riêng, discard invalid cursor và xác nhận query phù hợp; không retry vô hạn. Nếu không làm đúng kịp, omit next-page UI; không dựng persistent search storage.

### Guest và historical location (tùy chọn)

Guest public search qua genuinely public transport riêng hoặc reusable public path đúng scope, không nới `ReadTools.Require()` hay actor checks của personal APIs. Không dùng privileged service credential để bypass. Guest không gọi own vehicles/reservations/history.

Driver fallback dùng `GET /api/me/discovery/last-booked-location`, actor JWT hiện có, không Account ID; `data:null` khác 401/403/503; không tự chọn booking cũ hơn. Hiển thị đây là vị trí bãi đã đặt trước, không phải current GPS. `source: history` từ client không cấp quyền historical read. Nếu chưa kịp, dùng GPS/manual và ghi deferred.

## 9. Q4 — Temporary intent và D12 shared booking entry

Reuse `assistantBookingPreview.ts` và Driver chatbot UI. Parser hiện có free-text site/vehicle, chưa có authoritative IDs; không coi preview hiện tại là full prefill.

User chọn actual siteId từ canonical result. Optional vehicleId phải do user chọn từ own vehicles API và thuộc CAR; không suy từ plate/name. Semantic intent: `siteId`, `vehicleType: CAR`, optional `vehicleId`, optional `startAt/endAt`, client-side creation/expiry metadata. Không bắt buộc hoàn thành mọi field trước khi mở form; form xử lý phần thiếu.

Intent client-side 15 phút (D03), cách ly account; clear/isolate khi logout/switch; expired/reopened draft cần user review và revalidation, không tự renew theo render/retry. Không DB draft, hold, order, capacity commitment hoặc expiry job. Có thể không hỗ trợ persistence qua reload để giảm scope.

**Full D12:** FE booking owner cung cấp shared entry `siteId + optional prefill`, resolve actual lot qua approved source, mở existing BookingFlow. Assistant gọi sau explicit user action. BookingFlow tự validate site/vehicle/time, chọn actual slot, lấy fresh QuoteId, user xác nhận và chạy admission/payment hiện có. Không truyền trusted quote/price/deposit/availability/allocation/entitlement/payment state; không fake slot ID hoặc dựng ParkingLot từ aggregate count. Không tự chỉnh BookingFlow, quote/admission/payment logic. Guest login phải review/revalidate, không auto-submit hay chuyển authenticated vehicle data giữa accounts.

Phối hợp ngay với FE owner theo file bàn giao D12 riêng. Teammate báo FindParking đang dùng `/api/discovery` và `mapDiscoveryLot` sinh slot từ count; FE owner phải xác minh, không để chatbot tự sửa hoặc dựa vào slot tổng hợp.

**C-lite:** nếu D12 chưa sẵn sàng, có thể dùng existing `sp:dashboard-nav` để đến Search Parking, hiện lại site/time cho user nhập/chọn lại. CTA “Đi tới màn hình tìm bãi” (không ghi “Mở form đặt chỗ” nếu chỉ điều hướng). Không prefill thật; không claim B01/B07, D12 hay Checkpoint C complete.

## 10. C-D14 — C01 knowledge containment

Chuẩn bị publication revision theo existing manifest/version/hash, owner review; không tự publish. Sửa nội dung outdated: one concrete CAR slot, zone/site chỉ discovery, immutable QuoteId-only, deposit (không phải total price) quyết định hold/payment behavior, zero-deposit confirmation theo approved flow; search/draft advisory, không promise entitlement. Operations/Payment/Facility review phần thuộc owner.

Nếu chưa duyệt publication kịp, dùng smallest existing knowledge-selection hoặc deterministic clarification để **ngăn nội dung đã biết sai ảnh hưởng FAQ đang bật**. Lưu ý pipeline có thể đưa published article collection vào request, không chỉ đúng câu hỏi demo. Chỉ tránh hỏi câu booking trong kịch bản là chưa đủ. Có thể exclude nội dung sai khỏi enabled FAQ path và trả hướng dẫn an toàn, không sửa publishing infrastructure hoặc tự publish business rules.

Ví dụ: “Thông tin hướng dẫn đặt chỗ này đang được cập nhật. Bạn có thể tìm bãi và kiểm tra thông tin đặt chỗ trực tiếp trên màn hình Search Parking.”

Giữ FAQ policy helpers cho general/hypothetical owner-reviewed facts (D08), không quyết định actual refund/deadline/entitlement/price. Không để C01 block deterministic search/navigation.

## 11. Q5 — Controlled local demo config

Được phép dùng `Assistant__Faq__Pipeline=llm` và chỉ bật existing read flags cần cho demo (xác minh actual `Assistant__Reads__*`, guest/chat flags và origin/config). Không đổi compose defaults, không release hoặc production/global enable. Dùng synthetic demo accounts và approved provider credentials; không log/commit key hoặc dùng nhiều key để né provider restrictions.

Giữ legacy/no-key, bounded timeout/retry/cooldown và honest unavailable hoặc verified fallback (D10). Kiểm chứng deterministic search vẫn hoạt động khi provider lỗi nếu dispatcher hỗ trợ; không giả định pass.

D09 default rollout giữ nguyên: fresh independent holdout ≥80% correct/acceptable, 0 harmful answers trong bộ đánh giá, p95 ≤12s, exact SHA/image/model/config. Không bắt full qualification này trước controlled demo; không claim release gate đã đạt. Không retire legacy.

Approval cấu hình demo không phải blanket authorization chạy Docker, database/broker, provider hoặc installed/shared stack. Chỉ dùng target đã được phép; xin approval riêng cho runtime/infrastructure execution còn thiếu. Không destructive reset/seed shared data hoặc đổi credentials.

## 12. Verification tương xứng MVP

Dùng existing test infrastructure và focused fixtures/mock transport; không dựng integration harness mới chỉ để đạt full non-functional qualification.

| Gate | Bằng chứng tối thiểu |
|---|---|
| D13 | P01–P03, P06–P08; actual captured provider payload initial/history/repair/fallback, log checks, account isolation, authorized-read regression. |
| Origin | Finite/range/source validation, compatibility, manual precedence, unchanged retry identity, no raw location leak. |
| B | Applicable S01–S21: ranking/keyword, current/interval, exact zero/null/stale, price units, owner failure, bounds; Guest/history/paging tests khi bật. |
| C | Applicable B01–B07; genuine site/vehicle identity, expiry, no auto-mutation, normal booking regression; C-lite không tính full-entry pass. |
| Knowledge | K01–K03 hoặc verified containment của nội dung outdated. |
| Reliability | Applicable P04/P05, Q02/Q03; bounded provider/owner errors, flags, legacy/no-key. |
| Demo | Smoke/browser journey trên target được phép, đúng source/config/data; actual CAR published sites, tọa độ, giá, slot identity. |

Chạy focused tests và relevant existing IoT/frontend regression trong khả năng. Ghi discovered/executed/pass/fail/skip và lý do; không thêm Skip tạm, không chỉnh expected để che lỗi; không tính deferred/không chạy là pass. Phân biệt static/fixture/controlled test, real-stack và manual acceptance. Báo riêng unrelated FE failures và chứng minh phạm vi. Hoãn expanded security/load/production QA; ghi follow-up rõ ràng, không tuyên bố production-ready.

## 13. Lịch và checkpoint report

| Ngày | Trọng tâm |
|---|---|
| 01/12 | Minimum A, bắt đầu D13, phối hợp FE D12 ngay, chuẩn bị C01 containment. |
| 02/12 | D13 minimum gate, structured origin, Driver parser/adapter, deterministic cards. |
| 03/12 | GPS/manual UX, actual site selection, draft và D12 wiring; core regression; optional Guest/history/paging nếu còn thời gian. |
| 04/12 | Authorized final smoke, configuration freeze, rehearsal/demo; không thêm feature không cần thiết. |

Lịch là target, không phải cam kết estimate. Nếu thiếu thời gian: bỏ pagination → historical fallback → Guest → giản lược provider history/repair và FAQ → giản lược draft persistence; C-lite chỉ khi full D12 thật sự chưa sẵn sàng.

- **CP-1 — Privacy và origin:** preflight, exact changed files, D13 capture/gate, structured origin, existing authorized reads.
- **CP-2 — Driver search:** supported filters, adapter/card contract, failure cases, optional status; ghi rõ enhanced enable gate.
- **CP-3 — Booking handoff và demo readiness:** intent lifecycle, D12 hoặc C-lite, normal booking regression, C01 containment, actual demo flags/evidence, deferred hardening.

Mỗi report nêu exact SHA/worktree, add/modify/delete/retain, lý do thay/xóa và regression, test evidence thực tế, blocker theo owner và scope chưa hoàn thành. Một named C# type mỗi file. Không cần xin lại approval cho hạng mục đã duyệt trong phạm vi; escalate material deviation, new cross-service contract, hạ tầng/schema/package mới hoặc business-rule conflict.

## 14. Giới hạn thực thi và điểm dừng

Được triển khai bounded scope Q1–Q5, C-D14/C-D15 trong Assistant và chatbot UI; phối hợp shared FE owner, không vượt quyền. Không tạo service, scheduler/polling, cache, DB draft, schema, package/hạ tầng mới. Không tự thay đổi code của owner khác, Jira, PR metadata hoặc credentials.

Không tự stage/commit/push/merge/rebase/cherry-pick. PR #103 giữ dưới Technical Lead review. Dừng sau bounded demo implementation và completion report, không tiếp tục deferred roadmap. Technical Lead giữ quyền nghiệm thu, Git, runtime/infrastructure execution, integration và release cuối cùng.
