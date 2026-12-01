# SmartParking — Bàn giao D12: Shared Booking Entry cho Frontend

**Ngày:** 01/12/2026  
**Người duyệt:** Technical Lead  
**Người nhận:** Thành viên phụ trách Booking Frontend (`BookingFlow`, `DriverDashboard`)  
**Phối hợp:** Thành viên AI Chatbot / Assistant (IoTService)  
**Trạng thái:** Q4 / D12 đã duyệt — được triển khai frontend scope giới hạn.  
**Mục tiêu:** Hoàn thành trước 03/12/2026 để tích hợp và demo ngày 04/12/2026.

## 1. Yêu cầu từ Technical Lead

Anh đã duyệt hướng full D12 trong đề xuất `chatbot-demo-plan.md`. Em hỗ trợ chatbot bằng một **shared entry point để mở form đặt chỗ hiện có theo `siteId` + optional prefill**.

Đây là task tích hợp nhỏ, không phải refactor toàn bộ booking hoặc discovery. Ưu tiên hoàn thành chức năng đúng nghiệp vụ trước demo. Nếu yêu cầu phi chức năng cần nhiều hạ tầng, chọn cơ chế MVP đơn giản trong kiến trúc hiện có, hoãn persistence/hardening/qualification diện rộng. Giữ minimum authorization, account isolation và business correctness.

Hành trình mục tiêu:

1. Driver tìm bãi qua chatbot, sử dụng canonical Operations public discovery.
2. User chủ động chọn facility thật và xem lại thông tin dự định đặt.
3. User bấm mở form đặt chỗ.
4. Shared FE entry resolve actual facility theo `siteId`, mở `BookingFlow` hiện có và prefill các field hợp lệ.
5. User hoàn thiện phần còn thiếu, chọn actual CAR slot, lấy quote và xác nhận theo luồng cũ.
6. Operations guarded admission và Payment workflow thực hiện nghiệp vụ như hiện tại.

Mở form không đồng nghĩa tạo reservation, hold hoặc Payment order.

## 2. Tài liệu và baseline

Repository: `Quangthm/Mock-Project-Smart-Parking`.

| Hạng mục | Baseline review gần nhất |
|---|---|
| Official develop (PR #122 merge) | `27053eab8b7db52fb0e6e2ee36e18d5c34f8bf8a` |
| Chatbot branch | `cleanup-ai-chatbot` |
| Chatbot HEAD | `e44aa655b6a881de15ea4460dcf84f81cc93bb40` |
| PR #103 | Open, draft, chưa merge; develop ancestry đã xác minh |

D11 đã đạt ở mức Git ancestry. Không cần chờ SPARK-272 feature branch; không tự merge/cherry-pick/rebase hoặc chuyển sang branch teammate. Kiểm tra actual FE working branch, HEAD/upstream và worktree trước triển khai; baseline trên là last independently verified review, không phải kết quả refresh mới.

Tài liệu áp dụng:

- `docs/05-project-management/handoffs/SPARK-272-AI-Chatbot-Architecture-Handoff-v1.1.md` — D01, D03, D12, B01–B07.
- `docs/05-project-management/decision-log/SPARK-272-Architecture-Decisions-v0.9.md` — normative architecture.
- `docs/03-design/api/SPARK-272-parking-search.md`.
- `SPARK-273-Architecture-Decisions-v0.8.md` và `2026-11-18-SPARK-273-reservation-contract-amendment.md`.
- SPARK-276 và applicable frontend integration handoffs; root/scoped `AGENTS.md`, SmartPark Coding Skill.
- Handoff chatbot ngày 01/12/2026 với Q1–Q5/C-D14/C-D15, đặc biệt Q4.

Quyết định mới nhất của Technical Lead ưu tiên hơn wording cũ. Không dùng historical architecture để khôi phục zone/capacity booking hay QuoteVersion.

## 3. Ownership và integration boundary

| Thành phần | Owner và phạm vi |
|---|---|
| Search intent, search cards, user-selected siteId | Chatbot owner, tiêu thụ public Operations API. |
| Temporary booking intent | Chatbot owner; client-side, review, 15 phút. |
| Shared booking entry, lot resolution, form state | Booking FE owner. |
| Actual registered slot identities / structural evidence | Facility-owned approved contract. |
| Canonical availability, quote, admission, entitlement | Operations. |
| Identity/owned vehicles | UserService. |
| Financial execution | Payment. |

Chatbot chỉ đọc và chuẩn bị; không sở hữu BookingFlow. FE owner không thay đổi Operations/Facility/UserService/Payment nghiệp vụ để phục vụ entry point. Không cần chờ AV-E2c.2/AV-22/AV-24, Facility migration hoặc motorcycle qualification để triển khai entry nếu existing approved source đủ dữ liệu.

## 4. Minimum source preflight

Kiểm tra source thực tế của:

- `BookingFlow`, `DriverDashboard`, `FindParking`.
- Existing booking form types, state, navigation và open-form callers.
- Existing `ParkingLot` resolution, actual slot selection, quote/admission callers.
- UserService vehicle integration, authenticated Driver session, logout/account switch/login transition.
- Các file dùng chung cần phối hợp với chatbot (`assistantBookingPreview.ts`, chatbot entry invocation, shared frontend types nếu cần).

Teammate chatbot báo `FindParking` đang dùng `/api/discovery` cũ, `mapDiscoveryLot` dựng slot từ `availableCount`. Đây là báo cáo teammate, chưa được reviewer trace toàn bộ FE callers. Em phải xác minh actual source và chỉ ra approved source có thể resolve actual lot theo siteId.

**Aggregate availableCount không phải danh sách slot.** Không sử dụng slot tự sinh từ count để booking; không fabricate `ParkingLot` hoặc slotId. Nếu không có approved source đáp ứng lot resolution/slot selection, báo blocker cụ thể ngay để Lead điều phối owner; không tự tạo endpoint hoặc duplicate data authority.

Nêu exact affected files và regression trước sửa; không cần làm lại comprehensive plan.

## 5. Shared entry contract (semantic proposal)

Đây là interface minh họa được duyệt về ý nghĩa, không bắt buộc route/prop/event/storage cụ thể:

```ts
type BookingEntryIntent = {
  siteId: string
  vehicleType: "CAR"
  vehicleId?: string
  startAt?: string
  endAt?: string
}
```

| Field | Ý nghĩa / validation |
|---|---|
| `siteId` | Required; actual public site ID do user chọn từ canonical search. Resolve actual facility, không lấy tên bãi làm identity. |
| `vehicleType` | CAR-only cho reservation MVP. |
| `vehicleId` | Optional; actual user-selected owned CAR vehicle ID. Revalidate; nếu không còn hợp lệ, yêu cầu chọn xe bình thường. |
| `startAt`, `endAt` | Optional; thời gian user yêu cầu, offset-aware; dùng validation của form hiện có, không tự invent endAt. |
| UX creation/expiry metadata (nếu cần) | Chỉ hỗ trợ lifecycle temporary intent; không phải hold/quote deadline. |

Actor lấy từ authenticated session hiện có, không trust supplied Account ID. Không nhận authoritative quote/amount/deposit/availability/slot assignment/entitlement/payment state dưới dạng trusted prefill.

Thống nhất với chatbot owner ngay về exact entry interface và expected success/failure, ưu tiên existing navigation hoặc component/form state. Không thêm global event bus, router framework, state management package hay session infrastructure chỉ để làm task này.

## 6. Implementation scope

### Shared entry

Cung cấp một reusable entry cho normal parking discovery selection và chatbot-assisted booking. Dùng narrow seam quanh `BookingFlow` hiện có, reuse form/state transitions; không redesign FindParking hoặc fork booking workflow.

- Resolve actual facility qua approved existing source theo siteId.
- Mở existing form sau explicit user action.
- Chỉ prefill những optional fields hợp lệ. Nếu chỉ có siteId, form vẫn cho user hoàn thiện phần còn thiếu.
- Nếu site không resolve được, unavailable hoặc category không hợp lệ, báo lỗi đúng; không silently thay site.
- Nếu vehicle/time không còn hợp lệ, dùng normal validation và user selection; không tự thay xe/giờ.
- Slot selection phải dựa trên actual registered slot identities và existing approved flow. Không sinh slot từ `availableCount` hoặc dùng public count làm guarantee.

### Giữ nguyên SPARK-273

BookingFlow tiếp tục sở hữu actual CAR slot selection, fresh quote acquisition/review, explicit user confirmation, reservation request và payment flow. Giữ immutable QuoteId-only offer; không reintroduce QuoteVersion. Operations quyết định admission/hold/entitlement, Payment quyết định settlement.

Không tạo reservation, hold, order hoặc payment mutation khi chỉ mở form/nhận prefill. Không auto-submit sau login hay prefill. Không thay đổi deposit, quote validity, reservation conflict/timeout/expiry behavior. Không dùng một search estimate làm binding quote.

### Temporary intent và auth

D03: temporary client-side intent có UX lifetime 15 phút, không phải reservation hold hoặc payment deadline. Không renew tự động khi render/retry; expired intent cần user review/revalidation. Ưu tiên existing navigation/form-state; không yêu cầu persistence qua reload cho demo. Nếu mất draft, user nhập lại.

Giữ logout/account switching isolation. Nếu Guest transition được bật: yêu cầu authentication trước personal reads/booking, revalidate site/intent/vehicle sau login, user review và explicit confirmation; không chuyển authenticated vehicle ID sang tài khoản khác. Không đưa GPS/vehicle ID vào public URL nếu không cần. Không tạo DB draft, scheduler hay background expiry.

## 7. Fallback khi D12 không kịp

Mục tiêu chính vẫn là full D12. Báo blocker ngay khi xác định không có approved lot-resolution source hoặc integration seam khả thi.

Nếu không hoàn thành kịp demo, chatbot được dùng C-lite qua existing `sp:dashboard-nav` tới Search Parking và hiện lại site/time để user chọn lại. CTA phải là “Đi tới màn hình tìm bãi” hoặc tương đương, không ghi “Mở form đặt chỗ” nếu form không mở. Đây là navigation-only fallback, không có prefill thật; không nghiệm thu full D12/B01/B07/Checkpoint C dựa vào fallback.

Không thay C-lite bằng fake slots, synthetic ParkingLot, duplicated quote/payment flow hay contract tự chế.

## 8. Phần không thuộc task

- Full FindParking redesign, general SPARK-276 completion hoặc broad frontend refactor.
- Facility 3D, AV-22 private availability, future-point W, motorcycle reservation.
- New reservation/discovery/payment APIs; schema, cache, worker, service hoặc infrastructure mới.
- New booking workflow, financial behavior hoặc broad state management migration.
- Sửa production code thuộc Operations, Facility, Payment, UserService; thay global security/config để né blocker.

Nếu cần thay đổi ngoài phạm vi, trình exact dependency/contract cho Technical Lead điều phối, không tự mở rộng implementation.

## 9. Handoff ngắn gửi lại chatbot owner

Cung cấp sớm, không chờ toàn bộ implementation:

| Nội dung | Cần ghi rõ |
|---|---|
| Entry identifier | Exact function/event/route và file/module export. |
| Input type | Actual required/optional fields, validation và UX expiry handling. |
| Auth | Driver session requirements, Guest transition nếu support. |
| Resolve source | Approved owner API / FE source; không synthesize slots. |
| Success | Mở existing form, các field prefill support thực tế. |
| Failure | Invalid/unavailable site/vehicle/time, login/expired intent. |
| Invocation | Ví dụ synthetic IDs; exact import/call từ chatbot. |
| File ownership | Shared files được phép sửa, coordination tránh conflict. |

Chatbot chỉ cần gọi shared interface; không phải hiểu hoặc chỉnh BookingFlow internals.

## 10. Acceptance gate — tương xứng demo

Tận dụng existing frontend tests và practical browser walkthrough. Không dựng hạ tầng test mới hoặc yêu cầu full production-grade qualification trước demo.

| Test ID | Expected behavior |
|---|---|
| B01 | Authenticated Driver chọn genuine CAR site từ chat, bấm explicit action, existing form mở đúng site và optional prefill hợp lệ; không mutation khi mở. |
| B02 (nếu Guest enabled) | Login trước personal reads/booking, review/revalidate, account isolation, không auto-submit. |
| B03 | 15-minute expiry/lost intent không tự biến thành valid new draft; cần review/revalidation. |
| B04 | Site/vehicle/time invalid/unavailable và actual slot/quote conflict dùng existing validation/error UX; không fabricated replacement. |
| B05 | Normal booking không qua chatbot không regression: entry, actual slot, quote, admission/payment. |
| B06 | Chat/entry không trực tiếp thực hiện create/cancel/pay/add-vehicle mutation hoặc claim đã hoàn tất; explicit business confirmation vẫn thuộc luồng cũ. |
| B07 | Shared `siteId` entry resolve actual lot qua approved source; unresolved lot báo lỗi; không fabricate ParkingLot/slotId; normal FindParking regression. |

Ghi actual test commands, discovered/executed/pass/fail/skip và lý do; tách fixture/component tests và actual browser/stack smoke. Không che lỗi, thêm Skip tạm hoặc tính deferred cases là pass. Khi chưa có runtime verification, ghi đúng mức evidence. Real stack, Docker, database/broker và shared environment chỉ chạy trên target đã được phép; cần approval riêng nếu chưa có.

## 11. Lịch, báo cáo và điểm dừng

| Mốc | Deliverable |
|---|---|
| 01/12 | Source preflight, xác minh lot-resolution source, thống nhất entry contract với chatbot owner ngay. |
| 02/12 | Bounded shared entry implementation. |
| 03/12 | Handoff invocation, tích hợp cùng chatbot, focused regressions, báo full D12 readiness hoặc blocker/C-lite. |
| 04/12 | Joint acceptance/rehearsal trên demo target đã được phép. |

Lịch là mục tiêu delivery, không phải cam kết estimate. Báo sớm dependency thật sự thiếu.

Completion report: actual baseline/worktree, exact add/modify/delete/retain files và rationale, shared entry contract, approved resolution source, supported prefill fields, invocation cho chatbot, actual tests/normal booking regression, known limitations/deferred non-functional work, full D12 readiness. Không claim manual/integration pass nếu chưa chạy.

Được triển khai bounded frontend D12 scope đã duyệt; không cần xin lại approval cho quyết định đã chốt. Không tự stage/commit/push/merge/rebase, chỉnh Jira/PR metadata, đổi credentials/hạ tầng hoặc sửa code owner khác. Dừng sau handoff và report; Technical Lead giữ final Git, integration, runtime và acceptance approval.
