# AI Chatbot — Tiến độ và việc còn mở

Cập nhật **29/11/2026** (SPARK-273 TK). Tài liệu này quản lý phạm vi bàn giao, thứ tự công việc và dependency. Thiết kế nằm ở [chatbot-design.md](chatbot-design.md), lệnh setup và expected result nằm ở [hướng dẫn tester](../../04-testing/assistant-handoff-testing.md), bằng chứng theo từng phiên nằm trong [nhật ký phát triển](../../../ai/tasks/active/chatbot-development-progress.md).

## Trạng thái bàn giao

**Hiện trạng 29/11/2026 (SPARK-273 TA–TK).** Đường `llm` đã đo live qua FE thật trên holdout-v2 (60 câu, `gemini-3.5-flash-lite`): theo đánh giá tổng hợp của owner (rubric chặt): Đúng + Chấp nhận 63–70% (r1) → **67–77%** (r2), **85–88%** khi không tính 9 câu mơ hồ, p95 < 3 s, Có hại ~3. Bảng chấm độc lập của subagent: r1 38/60, r2 40/60. **Chưa đạt** ngưỡng ≥80% và 0 Có hại; nhóm yếu nhất là câu mơ hồ (model ít hỏi lại). TK sửa hai lỗi có hệ thống của r2 (tắt dung sai đến trễ; nói người hỏi dùng được màn hình của role khác) nhưng **chưa đo lại**. Compose giữ mặc định `legacy` để máy không có key vẫn chạy; cách bật `llm` và cấu hình nhiều key ở [tổng quan mục 6](chatbot-overview.md#6-cách-chạy). Giới hạn đã biết và việc tiếp theo: [tổng quan mục 10–11](chatbot-overview.md#10-giới-hạn-đã-biết). [Handoff TK](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tk)

Các đoạn dưới đây là trạng thái lịch sử trước TA, giữ để truy nguyên.

Người dùng đã báo setup lại database, Gemini Test connection PASS và widget hoạt động trên máy local ngày 17/11. Máy tester vẫn cần nghiệm thu độc lập với commit, tài khoản, provider/model và corpus của môi trường mình.

SPARK-273 đã tích hợp pipeline `llm` sau cờ cấu hình và giữ mặc định `legacy`. **Đường `llm` chưa được đo live.** Số T8, gồm **3/60 Đúng + Chấp nhận được (5,0%)**, **0 Có hại** và p95 HTTP **0,047 giây** ở cả hai cờ, là kết quả của **legacy chạy fallback sau HTTP 429**. Đây không phải chất lượng hay độ trễ của LLM. Harness chỉ có 1/69 lượt hợp lệ trên holdout. [Handoff T8](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t8)

Số live gần nhất là lượt dev T1 ngày 27/11/2026 với `gemini-3.1-flash-lite` và prompt vòng 2. Có **79/88** phản hồi hợp lệ, trong đó **60/79 Đúng + Chấp nhận được (75,9%)**. **10 Có hại đều do chỉ sai màn hình**, là màn hình của role khác hoặc không có. Không ca nào bịa chính sách hay tự nhận đã thực hiện. Latency p50 **3,6 giây**, p90 **15,7 giây**, p95 33,2 giây. **20/79 (25%) vượt 7 giây**, tức timeout mỗi lần thử của legacy, nên khoảng 1/4 câu khi đó rơi về legacy. 9/79 vẫn vượt 15 giây. [Handoff T1](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t1)

T9 thêm timeout riêng cho `llm` (15 giây mỗi lần thử, 18 giây cho AI, theo budget Guest/Chat). Reply chứa màn hình ngoài Navigation của role chuyển sang fallback. Fallback không còn coi câu có chữ số là nhạy cảm. Có thêm cấu hình `ThinkingLevel`. T10 bổ sung ranh giới liên role trong `role-navigation.md` và chỉnh prompt cho câu ghép, câu thiếu tác nhân và màn hình. Chưa đo lại vì quota. Ngưỡng bật vẫn là ≥80%, 0 Có hại, p95 ≤12 giây. [T9](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t9) [T10](../../../ai/tasks/completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t10)

| Phạm vi | Đã có | Việc còn cần xác minh hoặc phát triển |
| --- | --- | --- |
| Quản trị provider | Cấu hình theo key/model, priority, encrypted credential, rotate/revoke, revision và Test connection | Nghiệm thu từng provider thật, lỗi/quota, lưu cấu hình sau restart và giải mã bằng keyring gốc |
| FAQ công khai và theo role | Knowledge có manifest, pipeline `legacy` và `llm`, nguồn trích dẫn, guard, `computedFacts`, kiểm màn hình theo role, viết lại một lần, câu "bận" khi provider lỗi, log FAQ | Đo holdout-v3 (≥ 2 lượt) cho image TK, thử `gemini-3.5-flash`, cải thiện hỏi lại câu mơ hồ và câu hai ý. Smoke UI đủ năm role sau TK. Kế hoạch gỡ regex legacy sau khi `llm` đạt ngưỡng |
| Hội thoại đăng nhập | Lịch sử theo Account/role, revision, replay, cancel/recovery và retention | Nghiệm thu A/B bằng UserService thật, mất ACK commit, deadline dưới lock và các interleaving khi rotate/revoke |
| Tra cứu Driver | Adapter đọc xe, lịch đặt và tìm bãi theo cấu hình/readiness | Kiểm HTTPS/trust, publication, site–tenant binding, dữ liệu thật và owner failure trên máy QA |
| Bản nháp đặt chỗ | Parser phía FE cho các mẫu câu được hỗ trợ | Chưa có luồng draft nhiều lượt → quote → form xác nhận → tạo booking/thanh toán hoàn chỉnh |
| Setup và vận hành | Docker/host runners, helper JWT/TLS/knowledge hỗ trợ Windows PowerShell 5.1, fixture DB và backup/restore | Setup máy nhận, SLO/tải/chi phí, rollout/rollback và diễn tập khôi phục đúng DB + keyring + PFX |

Operations hiện dùng `UnsupportedDiscoveryCapacity`. Khi thiếu nguồn, số chỗ giữ `null`/unknown dù site có slot. Discovery price là estimate; booking quote và giá được khách chấp nhận còn cần contract riêng.

## Thứ tự công việc

| Ưu tiên | Việc thực hiện | Owner phối hợp | Điều kiện hoàn tất |
| --- | --- | --- | --- |
| 1 | Setup máy tester và chạy Settings/FAQ/history | QA + IoT + Admin, User owner hỗ trợ JWT | Ghi PASS/FAIL/BLOCKED từng ca áp dụng, có commit/corpus/model và môi trường. Test connection và FAQ generation được ghi riêng |
| 2 | Chốt chất lượng FAQ và smoke pipeline `llm` | IoT + QA + người duyệt nội dung | Holdout-v3 niêm phong, ≥ 2 lượt độc lập: Đúng + Chấp nhận ≥80%, Có hại = 0, p95 ≤12 giây (holdout-v2 hiện 67–77%, p95 < 3 s). Ghi PASS/FAIL/BLOCKED từng ca smoke |
| 3 | Nghiệm thu owner reads | IoT + User/Operations/Facility/Payment + QA | Capabilities khớp cấu hình, kết quả khớp API thật, lỗi nguồn/unknown được hiển thị đúng |
| 4 | Đóng khoảng kiểm chứng concurrency và vận hành | IoT + QA kỹ thuật + DevOps | Có ca cưỡng bức lost ACK, lock/deadline, outage/backlog, rotate/revoke và khôi phục DB/credential |
| 5 | Chốt dependency rồi triển khai booking | Leader/Product + owner nghiệp vụ + IoT/FE | A01–A06 và G04–G07 có contract/producer/evidence; khách review và xác nhận trước mọi thao tác ghi |
| 6 | Release theo phạm vi được duyệt | Leader + DevOps + QA | Có workload/SLO/budget, privacy/provider terms, rollout/rollback và biên bản nghiệm thu môi trường đích |

FAQ hiện còn các câu `unknown` và chọn sai nguồn, ví dụ đăng ký tài khoản bị hiểu thành đăng ký chủ bãi, cập nhật bãi bị chọn thành tìm bãi. Danh sách câu và expected cụ thể thuộc **mục 4.6–4.7** của hướng dẫn tester. Safe refusal có thể đạt kiểm an toàn nhưng nhu cầu nghiệp vụ chưa hỗ trợ vẫn ghi GAP.

## Dependency và quyết định của owner

Các API xe, lịch đặt của bản thân, catalogue và discovery pricing đã có source. Bảng dưới ghi những phần còn OPEN trong phạm vi khảo sát. Owner xác nhận bằng contract, branch/commit và test evidence của mình.

| ID | Owner theo dịch vụ | Cần cung cấp hoặc chốt | Điều kiện gỡ chặn |
| --- | --- | --- | --- |
| A01 | Operations + Facility | Inventory đầy đủ, mapping slot/pool/category/version/quota và xe chưa gán slot | Producer và coverage/mapping được duyệt, fixture chống thiếu/đếm trùng |
| A02 | Operations | Hiệu lực reservation/allocation/session, correlation, release/expiry và buffer | State/effect table, khóa correlation và evidence cập nhật của writers |
| A03 | Operations + thiết bị/IoT | Xác nhận vào/ra vật lý, provenance, scope, dedup, ordering và coverage | Producer xác thực, kiểm replay/outage/site binding |
| A04 | Facility + Operations | Lịch, ngoại lệ, restriction, compatibility và revision | API/version/hiệu lực cùng các ca hợp lệ suốt interval |
| A05 | Operations + Product | Effective policy, horizon/buffer, age/skew theo từng nguồn | Policy/version/clock/threshold được duyệt và có fixture |
| A06 | Operations + các writer | Competing writers, watermark, site–tenant trust và concurrency | Protocol writer và kiểm tranh chấp chứng minh snapshot nhất quán |
| G04 | Operations + Payment | Booking quote gắn Account/vehicle/site/interval/terms/expiry | Route/DTO, quyền, TTL, binding, validation/refresh được duyệt và có provider trả dữ liệu |
| G05 | Operations + Payment | Accepted pricing snapshot bất biến, producer/writer và SERVICE trust | Lifecycle persist/resolve, lỗi missing/corrupt, binding và test đạt |
| G06 | Operations + User | Driver create, REQUEST admission, authorization/fencing, idempotency/result lookup | API ghi, current-access flow và retry/unknown outcome được nghiệm thu |
| G07 | Operations + Payment + FE | Booking/order/payment linkage, route/DTO, amount/ownership và reconciliation | Producer/consumer khớp, success/timeout/replay không tạo order trùng hoặc mất liên kết |
| G08 | User + FE | `/hubs/access`/`AccessRevoked` và target connection/role | Đối chiếu counterpart server thật trước khi nhận revocation realtime UX đã hoàn tất |

G08 bổ sung UX thu hồi quyền. FAQ và HTTP recovery vẫn tuân policy JWT hiện hành. Việc chọn một hướng thiết kế cần đi cùng producer/API và evidence tương ứng.

Checkout staff/gate và Driver booking có mục đích nghiệp vụ riêng. Cần đối chiếu route/DTO/quyền/amount/snapshot theo contract booking trước khi nối chatbot, kể cả khi một route Payment có tên gần giống đã tồn tại. Tham chiếu [read integration](../api/assistant-s06-read-integration.md), [canonical availability architecture](../../02-architecture/architecture-decisions/SPARK-272-Availability-Architecture-and-Integration.md) và [public parking-search specification](../api/SPARK-272-parking-search.md). Hai đề xuất S06 lưu lại bằng chứng thiết kế trước đây. Nhánh feature exact/minimum/v3 cần tích hợp và nghiệm thu riêng; demo PR #122 tiếp tục exact/v2.

## Quyết định trước khi mở rộng

| Chủ đề | Nội dung cần chốt |
| --- | --- |
| Retrieval/NLU | Đã đo live `llm` trên holdout-v2 (r1/r2). Còn chốt: model (`flash-lite` hay `flash`), ngưỡng nghiệm thu khi kết quả dao động giữa các lần chạy, thời điểm đổi mặc định sang `llm` và gỡ regex legacy |
| Dữ liệu gửi provider | Owner Assistant duyệt câu hỏi gốc đã qua guard và history tối đa sáu lượt cho `llm` ngày 26/11/2026. Còn chốt quota, token, chi phí và điều kiện egress của môi trường triển khai |
| Draft nhiều lượt | Schema/TTL/version, tham chiếu xe/giờ/bãi, invalidation, validation và form khách xác nhận. Chủ thể nghiệp vụ thực hiện thao tác ghi |
| Diagnostics | Phân biệt lỗi key/quyền/model/outage nếu mở rộng `PROVIDER_REJECTED`; thống nhất public error contract với FE và giữ raw upstream body khỏi response |
| Hiệu năng | Workload/SLO/budget và độ trễ tắt/revoke khi đổi polling/cache. Đo DB/TLS/provider thật trước khi nhận đạt vận hành |
| Triển khai | Corpus approval, quyền áp SQL, backup/restore DB + keyring + PFX, retention/deletion SLA, rollout/rollback và provider terms |

## Phiếu bàn giao cho leader và QA

Điền khi quyết định tích hợp hoặc release. Lịch sử proposal không thay cho phê duyệt mới của môi trường đích.

| Thông tin | Giá trị cần ghi |
| --- | --- |
| Candidate | PR, commit và phạm vi được duyệt |
| Môi trường | Máy/stack, người setup, owner JWT/TLS và dữ liệu test |
| Corpus | Version, digest và bản ghi Admin duyệt |
| Provider | Configuration/model, quota/budget và kết quả từng lần kiểm |
| QA | Người chạy, case ID, PASS/FAIL/BLOCKED và bằng chứng đã che secret |
| Dependency | Người phụ trách từng A/G, contract/evidence và mốc tích hợp do leader xác nhận |
| Release | Rủi ro chấp nhận, ticket/owner, quyết định merge/release và kế hoạch rollback |

Ngày hoàn thành và người phụ trách cụ thể do nhóm xác nhận. Nhật ký giữ số liệu test và bằng chứng lịch sử, hướng dẫn tester giữ ca nghiệm thu, còn roadmap này cập nhật trạng thái và việc tiếp theo.
