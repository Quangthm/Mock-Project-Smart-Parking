# AIChatbot — Nhật ký phát triển và bàn giao

## Checkpoint bàn giao source cho leader — merge `c800b1b9` · 03/12/2026

**SOURCE REVIEW PASSED; ENVIRONMENT/E2E NOT COMPLETED.** Người dùng yêu cầu dừng xử lý môi trường và push checkpoint lên một nhánh phụ để leader tiếp nhận. Không coi checkpoint này là demo-ready hoặc xác nhận schema/runtime đã đồng bộ. Bảo toàn lịch sử integration `01ef908f` và nguyên nhánh gốc `cleanup-ai-chatbot` tại `aefcf1c93f55d1aa260b265fe9f9a0d54edac99c`.

- **Baseline:** Remote source branch đã xác minh đúng `c800b1b941d60fdab84de9d2609b9bdc835d3966` trước fetch/merge. Nhận đầy đủ upstream bằng `--no-commit --no-ff`, không cherry-pick. Bốn production trees Facility/Operations/Payment/User khớp upstream c800. Giữ production chatbot/IoT, TLS overlays/helpers và booking handoff từ01ef908f.
- **Conflict resolutions:** Kết hợp parking-history environment restore với NullString fix trong host runner; giữ local Assistant initialization/trust/history và thêm upstream parking-history secret clearing; setup preflight giữ Confirm-AssistantSetup trong scoped parking-history clearing/restoration. Bỏ riêng block Discovery legacy được auto-merge đưa lại vào run-app, giữ parking-history mounts mới. Khôi phục hai upstream canonical Assistant test, nhận5migration/history index thay assumption single-current cũ. Canonical IoT fresh schema dùng history index từ implementation hiện có, không tái tạo single-current unique index; không sửa core engine.
- **Configuration local only:** Thêm hai key `SMARTPARK_USER_OPERATIONS_PRIVATE_KEY_PATH` và `SMARTPARK_USER_OPERATIONS_PUBLIC_KEY_PATH`, trỏ cùng RSA pair đã có; xác minh matching public/private≥2048. Không sinh/rotate key, đổi DriverJWT/keyID, TLS, broker hoặc credential. Không đưa `.env`/private material vào Git. Chưa deploy cấu hình này.
- **Verification:** `dotnet build SmartParking.slnx` PASS,74warnings/0errors (lượt sandbox trước FAILED0diagnostics, superseded bởi build có quyền process thông thường). Offline canonical DB setup và Assistant migration-plan PASS; seed `-Preview` PASS, offline only. Mock `scripts/test-setup.ps1` PS7 **FAIL**: phần fixture parking-history upstream còn Copy-Item `scripts/discovery-docker.ps1` đã retirement (line539). Chưa sửa tiếp theo yêu cầu bàn giao; cần leader xử lý test harness tương thích. PS parse setup/host/app/Assistant runner PASS. Không chạy full suite, live setup, seed thường, migration hoặc build/deploy runtime trong chặng c800 này.
- **Schema comparison cần diễn giải đúng:** So sánh6DB local thực tế với fresh canonical reference PostgreSQL disposable. Operations có170 **mục cột chưa có**, gồm cột của11bảng hoàn toàn chưa có và cột bổ sung ở bảng hiện hữu; không phải reservations thiếu170cột, không phải170runtimefail hoặc170lệnhALTER. Hai cột reservations `facility_failure_earned_at`, `facility_failure_reason` vẫn thiếu trên DB local được pin. Payment thiếu5cột refund_requests; Notification thiếu2cột support_tickets; User/Facility/IoT không thiếucột trong inventory; Facility giữ11cột ledger lịch sử bổ sung. Đây là column inventory, không phải kết luận exhaustive schema compatibility. Canonical existing-volume runner chưa có đường bổ sung toàn bộ các phần thiếu; không tự váSQL, reset hoặc kết luận phải dựngmôi trườngsạch. Đang chờ leader quyết định phương án DB.
- **Runtime/data giữ nguyên:** App đang chạy vẫn là các image01ef908f trướcchặng này; không dùng chúng làm bằng chứng deployc800. Giữ bãi `bcd0a575-22f9-4bde-8b3f-7863744eb8c2`,4slotsCAR,tariff12.000/hour; không di chuyển slots, tạo lại bãi hoặc bypasspublication. Ba blocker live của lượttrước vẫn là evidence cuối, chưa nghiệmthu lại trênc800.
- **Handoff/evidence:** Local `.cache/aitemp/spark272-c800-integration/` giữ build/preview/offline/mock logs, datasource bindings, per-DB actual/canonical column inventory và backup handoff/stash. Các filecache không push.8untracked UML artifacts giữ nguyênhash, ngoài phạmvi commit. Review độc lập `c800_integration_independent_review` xác nhận coreparity, preservechatbot/TLS và resolve; `c800_assistant_test_alignment` chỉnh đúng2tests, rootreview+offlinechecks sauđó. Không tuyên bố setupmockPASS hoặc runtimeE2EPASS.

**Leader tiếp nhận:** Kiểm mock setup fixture cònthamchiếulegacyDiscovery; quyếtđịnhcanonicalupgradepath choDBhiệncóhoặcduyệtstackdevriêngbiệt trướcsetup/deploy. Saukhi source/schema/config/runtime đồngbộ, nghiệmthu lại đúngbãimới theo luồngđãduyệt. Checkpoint được push chỉtheoyêucầumớicủangườidùng, không push nhánhgốc hoặc thaybranchSPARK272.

## Checkpoint nghiệm thu bãi mới sau Facility upgrade · 03/12/2026

**FACILITY MIGRATION/PUBLIC MVP SEARCH PASS; NEW-SITE DEMO PARTIAL WITH SERVICE BLOCKERS.** Tiếp tục theo quyền leader và yêu cầu người dùng; chỉ Playwright ProfileClone3 (Profile2) và API thật. Các checkpoint bên dưới giữ lịch sử; mục này cập nhật kết luận runtime mới nhất, không thay evidence cũ.

- **Giữ Git/config:** HEAD=`01ef908f8847558042b114b291742a198abfb8a5`, tooling canonical=`bfaf3309af04de13faad8ab30b46e42c5c01366b`; không merge core mới, sửa production code, `.env`, credential, TLS/JWT/realtime flags/broker hoặc ledger cũ. Không commit/push/cập nhật `cleanup-ai-chatbot`. Chỉ handoff thay tracked sau commit; cache QA không đưa vào Git.
- **Migration/startup PASS:** Fresh backup sau zero-clients/quiesce SHA=`dc4246f3fbc57586791ed72f56f2bd74f2a0ae876fe9a8dbf2ddf053ec3c8b8a`, TOC23tables; nguyên PS7 runner pin target hoàn thành4sections. Assertions original23tables/342metadata+90additions/5sites256slots5publications2tenants PASS trước khi khởi động lại. Facility runner chuẩn exit0, healthy cùng image01ef908f. Không reset/seed hoặc migration DB khác. Các thay đổi bãi mới sau post-check là business writes được leader duyệt, không nhầm với data drift trong migration.
- **Public MVP search PASS:** Facility catalogue200/5sites, Operations current/interval200 có dữ liệu thật; radius40/availableOnly200/5sites. Exact availability≥0, nguồnfresh, currenttariff/hour và intervalestimate/total đúng (10.000/hour→20.000/2h). Sau restart/pricing probes không thấy42P01/22P02 trong scoped logs; không kết luận toànPayment hoặc mọi availabilityquality đãPASS. Không quy riêng3outboxtables là solecause503 vì đã áp4sections.
- **Bãi mới tạo qua UI PASS:** Owner01 login200; chọn địa điểm MapTiler thật `17 Đường Lê Duẩn, Phường Sài Gòn`; wizard POST Facility201 tạo `DEMO SPARK273 Le Duan 0312`, SiteId=`bcd0a575-22f9-4bde-8b3f-7863744eb8c2`, TenantId=`382476ad-8670-5fd0-9f8a-0c56327886a3`, coordinates=`10.783985,106.702603`, active/outdoor. Không chèn DB thủ công. Wizard pricing chỉ localpreview, không tính làm tariff đã lưu.
- **Structure PARTIAL:** FLOOR auto-create200, ZONE `DEMO Zone A`200;4slot CAR POST200 và freshstructure GET200 xác nhận4registered/operational/unoccupied. Cả4slot thực tế thuộcFLOOR, zone chưa có slot; chưa ghiPOSTpayload nên không quy kết UI chọnzone là nguyên nhân chắc chắn. Owner structure vẫn báo capacityblockabsent/configuredNotreported/operationalUnknown; chuyển Facility/FE owner, không privateavailability workaround. MyParkingLots màn hìnhlocaloverview hiển thị4/4 không thay bằng chứng publicnewsite.
- **Tariff PASS:** UI Policies→ParkingRates lưu CAR `12.000VND/hour`, grace15min, all-day00:00–00:00, active revision1 bằng PUT200; GETtariff200 vàUI12,000/hour trùng. Không payment/reservation write. **Reservation Policy FAIL:** chínhnewSite `/api/v1/lots/{id}/policies/catalogue` và`draft` trả404 `SITE_NOT_FOUND`. Operations SiteOwnershipValidator dùng localsiteprojection/capacity/policy trước khi cho cấu hình; Facility site tồn tại không chứng minh Operations đã nhận diện. Owner=Operations/Facility integration, chưa sửa hoặc insertprojection.
- **Publication FAIL:** UI Myparkinglots→Publishtomap gọi POST User`/api/auth/owner-scope/publication-evidence` trả500 `INTERNAL_ERROR`, trace=`a608074ab1934dfeaf16dc933c988fb4`; screenshot lỗi giữ nguyên. Userlog cùngcorrelation xác nhậnAuthException. Source handler chỉ có approvedinitialOwnerapplication SiteId binding, additionalnewSite bị RESOURCE_NOT_FOUND/404; mapper chưa đăng ký mã này nên trảgeneric500. Chuyển UserService/Owneronboarding; không workaroundapproval, replaypublicationmigration hoặc DBpatch.
- **Map/discovery chínhnewSite BLOCKED:** UI map chọnđịađiểm/vehicleCAR/searchkeyword thật trả200/items0 và `No parking lots match this search`; publiccurrent+interval đúngnewSitekeyword cũng200/items0. Đây là observedabsence phù hợp publicationchưathànhcông, không coi desirednewsiteacceptancePASS hay lỗi transport503. SiteId trên map/newsitepriceavailabilitycrosschannel chưa có để so sánh.
- **Guest/Driver chatbot PARTIAL:** Cảhai đã gửi câu tìmchínhnewSite, chọn gợiý MapTiler17LêDuẩn; Assistant200 trả2seedparkingcards42/56available,10.000/15.000VNDhour, timestampgiờViệtNam. NewSite khôngcótrongcards; không dùngseedcardsđểkếtluậnnewsitePASS. KeywordnewSite trongcâu chat chưa lọcchínhxác nhưdirectAPI; sourceparser behavior chưa sửa. Guestlauncherbanđầukhôngthấy làtransientview/session/harness, saulogout/landingđúng GuestUIđãhoạtđộng, KHÔNG ghi nhậnlỗiGuestlauncher. Ownercapabilitiesreadsfalse làđúngrole; khôngtựbậtflag. Oldconversationhistoryrender khôngphảilivefreshreadPASS.
- **Reservation reads FAIL/BLOCKED:** Driver01 UIlogin200; GET`/api/me/reservations?pageSize=3` bằngbearerDriverthật trả503 `PROTOTYPE_SCHEMA_NOT_READY`, trace=`d6fb9428e62046ceb7a50c8aa2c8de8d`; Operationslog42703 thiếu`reservations.facility_failure_earned_at`. Owner=Operations/DB deployment. Không migrationOperations. Detail/Accountisolationvàbookingnavigationchochínhbãimới BLOCKED doreservation/projection/publicationprerequisite; không tạoreservation/payment/check-in/out/gate/appeal. Không dùngoldhistory/earlierPASSthayfreshresult.
- **Evidence/review:** `.cache/aitemp/facility-db-live-upgrade/`: freshbackuptoc/journal/canonicalrunner/preservationassertions; `playwright-api-responses.json` redactedauthfields; `new-site-create-response.json`, `new-site-tariff-save.json`, `new-site-public-search.json`, `driver-reservation-list.json`, finalGuest/Driverchat/mapUIJSON vàPNG; `user-publication-error-excerpts.log`, `reservation-error-excerpts.log`, `final-session-observations.json`. Collector blockedbusinesswrites=[]; khônggọiwriteendpointbịcấm. Playwrightđãdisconnect, khôngđóngbrowseruser. `live_facility_migration_review` độclậpverifyDB/freshbackup/assertions; `new_site_demo_independent_review` verifyUI/API/contracts vàserviceowners. LỗiPS51/connect/selector/elementstability của harness đượcphânbiệt, khôngtínhappFAIL; khôngfullsuite/testreplay.

**Next actionable:** Lead điều phối UserService additional-site publication binding/error mapping; Operations/Facility newsite registration/projection và OperationsDBschema compatibility. Sauprerequisitesđượcownerxửlývàduyệt, kiểm đúngSiteIdnàytừpolicy/publication→map/publiccurrentinterval→GuestDriver→reads/isolation/navigation. Không cần tạo bãi khác hoặc seed/reset; chưa demo-ready end-to-end.

## Checkpoint Facility live upgrade PASS — browser acceptance in progress · 03/12/2026

**LIVE MIGRATION/DATA PRESERVATION/STARTUP/PUBLIC SEARCH PASS; NEW-SITE FRONTEND ACCEPTANCE PENDING PLAYWRIGHT CONNECTION.** Leader đã duyệt đúng4sections canonical bfaf3309, tạm dừng Facility, fresh backup, restart và gated runtime acceptance; cho phép tạo/configure/publish một bãi mới qua Frontend sau public search PASS. Không cho phép reservation/payment/check-in/out/gate/appeal writes, reset/seed lại, migration DB khác hoặc đổi source/env/flags/broker.

- **Target/source:** Giữ HEAD=`01ef908f8847558042b114b291742a198abfb8a5`, canonical tooling=`bfaf3309af04de13faad8ab30b46e42c5c01366b`; xác minh lại5tooling files với approved exported SHA và upstream content/line-endings. Docker `desktop-linux`, project/service=`smartpark-schema/facility-db`, full container=`5183b9cc933d10f9522ac1416af0c95b342d03b7cd40747cbbdcd86358bc6e90`, database/role=`smartpark_facility`, PostgreSQL16.15. Không merge/commit/push hoặc cập nhật nhánh gốc.
- **Fresh backup PASS:** Chỉ stop đúng Facility app, assert zero other client backends, schema/data không drift so với rehearsal đã duyệt. Tạo backup mới SAU quiesce:91021bytes; SHA256=`dc4246f3fbc57586791ed72f56f2bd74f2a0ae876fe9a8dbf2ddf053ec3c8b8a`, TOC đủ23TABLEDATA. Không dùng backup cũ làm backup duy nhất, không đưa dump vào Git/gói review.
- **Canonical migration PASS:** Nguyên runner `apply-workflow-migrations.ps1 -Service Parking` bằng PowerShell7, pin context/full container/project và env hiện có. Cả4success markers outbox/site-model/maintenance-v2/emergency-restrictions, exit0. Không `UpgradeFacilityMaintenance`, không replay full base/publication hoặc seed. Post-check là assertions bắt buộc: zero clients;23table original-column fingerprints/counts bằng trước; metadata gốc342 giữ nguyên và thêm đúng90metadata đã rehearsal→432;5sites/256slots/5publications/2tenants giữ nguyên; `.env` hash không đổi. Dùng đúng live-before metadata để tránh nhầm16constraint/trigger definitions bị pg_restore reformat trên clone; không nới matcher hoặc sửa schema gốc.
- **Restart/runtime PASS:** `powershell.exe ... scripts/run-app-service.ps1 -Service Facility -NoBuild -NoLogWindow` exit0, cùng image đã deploy01ef908f, healthy. Sau restart, Facility health200/catalogue200 với5bãi; public current200/2bãi, interval04/12/2026 14–16h Việt Nam200/2bãi, radius40 vàavailableOnly200/5bãi. Từng response được lưu đầy đủ, không bearer. Assertions price/current=`tariff/hour`, interval=`estimate/total`, availability exact≥0 và facility/availability/price đều fresh. Ví dụ10.000VND/hour→20.000VND/tổng2h. Đây là dữ liệu MVP thật; lowerBound/unknown chưa được các kết quả này exercise.
- **SQL errors scoped verification:** Trong log window bắt đầu đúng `Facility StartedAt=2026-12-03T09:31:17.985889998Z` tới sau public pricing probes, Facility/Operations/Payment không có42P01 hoặc22P02. Cùng response giá/freshness thành công xác nhận public pricing path không còn tái hiện22P02 trong các ca này; không coi toàn bộ Payment/workflow đã PASS. Không kết luận riêng ba bảng outbox là solecause503: đã áp cả4sections và trước/sau ghi503→200.
- **Frontend gate đang chờ:** Playwright chưa connect được ProfileClone3 qua Chrome CDP9222 dù listener mở; đã hỏi người dùng bật/Allow remote debugging. Không dùng Computer Use, không tạo bãi bằng API để thay bước Frontend, không mock vị trí/auth/response. Chưa có SiteId mới, screenshot/UI/chabotnewsite/reservationreads/isolation/bookingnavigation vẫn PENDING/BLOCKED trong lượt này. Các attempt lỗi kết nối không được tính là lỗi ứng dụng.
- **Review/evidence:** `live_facility_migration_review` đã recompute fresh backup SHA/TOC, strict originalmetadata+90additions, fingerprints23tables và4section logs, kết luận PASS độc lập. `new_site_demo_independent_review` kiểm workflow/contracts trước UI; source cho thấy additional-site publication cần User approval binding, đây mới là risk chưa tái hiện live, không bypass DB. `.cache/aitemp/facility-db-live-upgrade/` có `execution-events.json`, `fresh-backup-toc.log`, `canonical-live-runner.log`, original-column fingerprints/metadata, `facility-standard-restart.log`, `public-after-full-responses.json`, `public-search-assertions.json`, `postrestart-log-checks.json`. Source chatbot/TLS/runner và MVP rows giữ nguyên.

## Checkpoint canonical Facility DB rehearsal `bfaf3309` · 03/12/2026

**BACKUP/REHEARSAL PASS; LIVE MIGRATION AWAITING LEADER APPROVAL.** Leader yêu cầu khảo sát canonical tooling mới, backup và rehearsal trên bản sao, chưa cho phép migration live/reset/seed lại. Đã fetch đúng `bfaf3309af04de13faad8ab30b46e42c5c01366b` và export tooling để dùng độc lập, không merge core mới hoặc thay source chatbot/TLS/runner đang chạy. HEAD vẫn `01ef908f`, nhánh gốc `cleanup-ai-chatbot` vẫn `aefcf1c9`; không commit/push. Handoff này tiếp tục là thay đổi tracked duy nhất chưa commit.

- **Target/preflight PASS:** Docker context `desktop-linux`, full Facility DB container=`5183b9cc933d10f9522ac1416af0c95b342d03b7cd40747cbbdcd86358bc6e90`, labels=`smartpark-schema/facility-db`, database và role=`smartpark_facility`, PostgreSQL16.15; DB owner/public CREATE/USAGE và extensions `btree_gist`, `uuid-ossp` hợp lệ. Hiện còn1client idle khác; pinned migration runner yêu cầu zero other client backends. Chưa dừng ứng dụng hoặc terminate session thật.
- **Prerequisite thiếu đầy đủ trong inventory:** Ba bảng `InboxState`, `OutboxState`, `OutboxMessage`; bảng/index `structure_emergency_restrictions`; site columns `lot_type`, `model_file_name`, `max_floors` và CHECK; maintenance columns `start_notified_at`, `end_notified_at`, `revision`; hai exclusion constraints/index UNIT/SLOT. Các bảng/publication hiện có phải giữ nguyên. Không chỉ bổ sung ba bảng rồi mặc định schema đã tương thích.
- **Canonical scope:** Nguyên `apply-workflow-migrations.ps1 -Service Parking` áp4bounded sections: transactional outbox → site-model → maintenance-v2 → emergency-restrictions, rồi verify required relations. Không có outbox-only switch; không replay full base/03a hoặc publication one-time migration. SQL outbox thực thi trùng migration cũ đã review. Outbox có transaction riêng và lock5s/statement30s; cả4section không chung một transaction, cần xử lý partial failure bằng bảo toàn trạng thái và báo owner, không DROP/restore-over-live tự động.
- **Backup/restore PASS:** Chỉ `pg_dump -Fc` Facility trên target đã pin, read-only consistent snapshot;91021bytes, SHA256=`1b28a895639d43246f19ea38efb4ffa17fb58e9a9131ca89850e00fb9360d30c`. Dump giữ local cache riêng, không vào Git/gói bàn giao. `pg_restore --exit-on-error` lên PostgreSQL16.15 cùng image, clone `network none`, tmpfs, không host port; khớp dữ liệu inventory trước backup. Inventory và dump dùng hai snapshot riêng, không coi đây là bảo đảm cho các lần backup tương lai khi có concurrent writes.
- **Rehearsal PASS:** Chạy nguyên canonical runner bằng PowerShell7 trên full clone ID/project riêng. Toàn bộ23bảng gốc giữ nguyên số dòng và mọi giá trị cột gốc, gồm5sites/256slots/5publications/2tenants. Thêm4bảng nêu trên cùng các cột/constraints/index thiếu. Replay lần hai PASS: schema/full-row fingerprints không đổi. Đối chiếu fresh canonical reference chỉ trong clone: missing0 trong inventory columns/constraints/indexes/non-internal triggers/non-extension functions; không gọi toàn bộ schema byte-identical. Extra19objects thuộc3ledger lịch sử được giữ (`processed_events`, `slot_sequence_watermarks`, `occupancy_release_ledger`). Changed19representations gồm15CHECK và1trigger khác cast/nhóm biểu thức tương đương;3function bodies trùng nếu bỏ whitespace, config/security/language/return type được kiểm. Không mở rộng migration để sửa các khác biệt biểu diễn này.
- **Lỗi harness/tooling được giữ lịch sử:** Attempt01 PowerShell5.1 làm mất quote Docker template ở bước pin label, runner dừng trước SQL; giữ lỗi và dùng nguyên runner trên PowerShell7, không sửa production/tooling upstream. Attempt02 runner PASS nhưng full-row fingerprint khác do thêm3site columns nullable; assertion harness không chứng minh mất dữ liệu. Attempt03 so sánh projection toàn bộ cột gốc PASS, rồi replay/reference/live recheck đầy đủ. Không dùng attempt02 làm data-loss claim. Git archive xuất CRLF;5tooling files khớp upstream sau chuẩn hóa CRLF/LF, có hash bytes export và upstream blob trong provenance.
- **Live bảo toàn PASS:** Read-only recheck trước/sau cho thấy schema và data fingerprints thật không đổi; không migration, seed/reset, sửa `.env`, đổi credentials, business writes hoặc thay container app. Tất cả clone đã stop, tmpfs discarded. Không kiểm lại HTTP/Playwright trong lượt rehearsal: public current/interval vẫn FAIL503 theo checkpoint trước; giá/availability/JSONB chưa kiểm chứng, chatbot acceptance BLOCKED. Không khẳng định schema thiếu là sole cause503.
- **Messaging prerequisite:** Trên vhost `smartpark` chưa có optional layout queue/binding; runtime whitelist cho thấy Facility `LayoutOutboxEnabled=false`, `OutboxDeliveryEnabled=true`, Operations `LayoutRelayEnabled=false`. Đây phù hợp optional relay đang tắt, không tự bật/tắt flags hoặc coi đây là nguyên nhân503. Nếu owner muốn bật layout invalidation thì phải triển khai/verify consumer/binding trước theo contract, ngoài thao tác DB hiện tại. Các authoritative facts không phụ thuộc optional layout flag.

**Phương án live đề nghị để leader duyệt, CHƯA chạy:** (1) Facility/DB owner xác nhận đúng4sections/provenance/target và cửa sổ tạm dừng Facility; (2) sau khi được phép, dừng writers và xác nhận zero other client backends, không tự kill session lạ; (3) tạo backup mới/hash/TOC ở cửa sổ triển khai, kiểm drift và rehearsal lại khi cần; (4) chạy nguyên canonical runner bfaf3309 bằng PowerShell7, pin context/full container/project, dùng env hiện có, không full-base/publication replay/seed/reset; (5) post-check schema/outbox và dữ liệu cột gốc/publications, partial failure thì dừng bảo toàn; (6) chỉ khi được duyệt runtime tiếp mới khởi động/kiểm Facility → public current/interval/pricing/availability/22P02 → chatbot; (7) ca Owner tạo bãi/structure/policy/tariff/publication phải có approval business writes riêng, rồi kiểm đúng bãi mới trên map/Discovery/Guest/Driver và reservation reads/booking navigation. Không tạo booking/payment/check-in/out.

**Evidence/review:** `.cache/aitemp/facility-db-bfaf-rehearsal/rehearsal-summary-and-live-plan.json`, `tooling-provenance.json`, `reviewed-sql-sections/`, `attempt03-projection/` chứa runner/replay/metadata/original-column fingerprints/reference delta; các attempt lỗi giữ nguyên. `facility_canonical_upgrade_review` review độc lập canonical scope/SQL equivalence/harness safety và bảo toàn dữ liệu; live migration cần duyệt riêng. Facility/DB owner phụ trách schema; lỗi public dependency còn lại chuyển Operations/Facility/Payment theo request evidence, không sửa lan chatbot.

## Checkpoint final source deployed — Facility schema blocker · 03/12/2026

**DEPLOY/TLS PASS; PUBLIC SEARCH FAIL; CHATBOT ACCEPTANCE BLOCKED.** Leader đã duyệt chốt merge1b2 và build/deploy bằng runner chuẩn. Sau đó người dùng cho phép kiểm tra `.env` và thêm các key còn thiếu. Checkpoint này cập nhật trạng thái hiện tại; các checkpoint bên dưới được giữ làm lịch sử/evidence theo phạm vi ban đầu.

- **Git:** HEAD=`01ef908f8847558042b114b291742a198abfb8a5`, merge message `fix(assistant): align demo search with SPARK-272 baseline [SPARK-273]`, parents=`b60b69a320add22d2dd175608dfaa71a732f7d18` + `1b2ff1cd2bd99206d6678f886a188d4c0a76a658`. Trước commit đã kiểm đủ6payload SHA-256 và staged patch trùng gói checkpoint được duyệt. MERGE_HEAD không còn. Nhánh gốc `cleanup-ai-chatbot` vẫn=`aefcf1c93f55d1aa260b265fe9f9a0d54edac99c`; không push, không nhập `e5c31c48`. Không thay production source trong chặng nghiệm thu này. Bản cập nhật handoff sau deploy chưa commit.
- **Cấu hình được bổ sung theo quyền mới:** Chỉ thêm5key thiếu: `DevelopmentOperator__Email=`; `SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true`; `SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH`; `SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD`; `SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH`. Hai Assistant origins đã đúng `https://operation-service:8443`, được giữ nguyên. Tái sử dụng PFX/password/public CA hiện có qua cấu hình local; kiểm private key, SAN, thời hạn, EKU và chain trước dùng. Không in/copy secret vào evidence, không lấy secret từ container cũ, không rotate credential/JWT/User TLS/broker/keyring hoặc khôi phục Discovery. Assistant chỉ mount public CA Operations. Runner không thay đổi `.env` trong lúc deploy.
- **Deployment PASS:** `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/run-app-service.ps1 -Service All -NoLogWindow` exit0, không dùng wrapper cache. Assistant schema inventory45/45 và exact setup guard/User verifier read-only PASS trước deploy; không chạy migration hoặc seed. Source manifest trước build pin HEAD01ef908f với tracked tree sạch. Cả6backend healthy, Frontend running; health không chứng minh chức năng đã PASS. Assistant image thực tế=`sha256:9788426a2135b58f631b81edcb42134be684618d8abe7fb696dd45e7c71789f3`; image build khớp container đang chạy. Toàn bộ7image IDs lưu trong `deployed-images.json`.
- **TLS PASS:** Từ container Assistant, curl HTTPS thông thường tới User `https://user-service:8443/health` và Operations `https://operation-service:8443/health` đều200; không insecure/bypass certificate validation.
- **Public API live:** Current search, interval ngày04/12/2026 từ14–16h Việt Nam, current radius40 và availableOnly đều503 `DEPENDENCY_UNAVAILABLE` (**FAIL**,4ca). Keyword không khớp trả200/items0 (**PASS**,1ca). Đây là request public không bearer trên dịch vụ thật với dữ liệu MVP; chưa kiểm chứng được giá, availability hay hết lỗi Payment JSONB22P02 vì các ca có dữ liệu bị dependency chặn.
- **Blocker Facility/DB deployment:** Runtime Facility báo PostgreSQL `42P01`, thiếu `OutboxState` và `InboxState`; metadata read-only trên đúng DB xác nhận cả `InboxState`, `OutboxState`, `OutboxMessage` đều thiếu. Có Facility500 nhưng log route không đủ để chứng minh đây là nguyên nhân duy nhất của public503. Repo có migration canonical `scripts/database/integration/facility-transactional-outbox.sql`, yêu cầu duyệt riêng và đúng thứ tự consumer/schema/delivery. Chỉ chuyển Facility/DB owner xác minh, KHÔNG chạy migration hoặc tắt outbox để che lỗi.
- **Dừng đúng gate:** Theo chỉ đạo dừng khi schema không tương thích, chưa chạy tiếp Guest/Driver chatbot, reservation list/detail/cách ly Account, booking navigation, FAQ/raw UTC hoặc Playwright trong lượt này (**BLOCKED**, không coi là PASS/FAIL mới). Không seed/reset/migrate, không tạo booking/thanh toán/check-in/out/mở cổng/appeal. Giữ controlled search71PASS/0FAIL/1SKIP và evidence cũ đúng phạm vi; không dùng chúng thay live PASS. Payment, realtime, capacity và reservation engine vẫn thuộc service owner tương ứng.
- **Independent review/evidence:** `final_commit_runtime_gate_review` kiểm commit/package/config/schema guard; `final_public_search_triage` xác nhận schema blocker và giới hạn suy luận nguyên nhân503. Evidence tại `.cache/aitemp/spark272-final-live-acceptance/`: `deploy-result.json`, `build-source-manifest.json`, `deployed-images.json`, `standard-runner-deploy.log`, `env-addition.log`, `tls-container-check.log`, `public-search-live.json`, `facility-schema-blocker-readonly.log`, `facility-error-excerpts.log`. Không chứa `.env`, certificate/private key hoặc backup DB trong gói bàn giao.

**Next:** Leader/Facility owner xử lý prerequisite schema theo phê duyệt riêng; sau khi được phép tiếp tục, kiểm public current/interval trước, rồi mới nghiệm thu chatbot. Chưa thể kết luận demo ready.



## Checkpoint baseline demo `1b2ff1cd` integrated — awaiting review · 03/12/2026

**SOURCE MATCHES APPROVED DEMO BASELINE; SEARCH71PASS/0FAIL/1SKIP; LIVE NOT RUN.** Leader explicitly approved one local commit to complete96, then merge fixed1b2 withoutcommit. Before commit, all8ZIPpayloadSHA256 were rechecked and the staged binary diff matched approved ZIP byte-for-byte; no unstaged/untracked/unmerged files or secret/cache/cert/DBbackup paths.

- **Git:** New HEAD=`b60b69a320add22d2dd175608dfaa71a732f7d18`, message `fix(assistant): integrate SPARK-272 MVP compatibility and standard runner [SPARK-273]`, parents=`ae3310524ffacc5db7bb092186323d41bd3495ee`+`96db96aa64f267f950343824923929572fb5ed75`. Remote and fetched target confirmed `1b2ff1cd2bd99206d6678f886a188d4c0a76a658`; merge `--no-commit --no-ff` succeeded with no conflicts. MERGE_HEAD=1b2; final merge not committed. `cleanup-ai-chatbot` remains `aefcf1c93f55d1aa260b265fe9f9a0d54edac99c`. Exactly two local first-parent checkpoint commits now exist since original, each explicitly approved; no push or original-branch update.
- **Upstream delta:** Exactly3commits/7files,58insertions/15deletions before this handoff update. Received unchanged `ParkingSearchHandler`, `ParkingSearchHttpTests`, `ParkingSearchProtectionTests`, `SearchTestCapacity`, `SearchTestOwners`, and two seed-by-site scripts. Current search supplies point eligibility only; interval search supplies stay eligibility only, with corresponding completeness flags. No inference of eligibility for the other time window. Regression theory covers both windows, fixed-backup and unknown evidence; missing eligibility remains fail-closed. No availability, pricing, realtime or reservation engine rewrite.
- **Preservation:** Facility/Operations/Payment/User production trees match1b2 exactly. App.tsx/DriverChatbot, all TLS/trust/bootstrap/media fixes and setup/runner preserved byte-for-byte from approved96checkpoint. Four canonical MVP seed files match1b2/64c0e9e4, unchanged. Two seed-by-site scripts change only defaultSiteId and were NOT executed. Existing MVP data and .env/credentials/accounts untouched.
- **Affected verification only:** Built the targeted UserService test project and dependencies (not a full solution build/test), then ran only `ParkingSearchHttpTests|ParkingSearchProtectionTests`:71PASS,0FAIL,1SKIP,72total. The PostgreSQL `QuoteDatabaseFact` requires fresh disposable OperationsDB; SMARTPARK_QUOTE_TEST_DB was absent (presence-only check, no value logged), so the PostgreSQL case skipped. TestServer/stub tests are not proof of PostgreSQL or liveJSONB22P02. No seed, migration, reset, frontend/backend full suite, Playwright, TLS/setup replay or runtime API calls/deployment in this increment. Earlier96evidence retained, including media mockPS7+PS5.1PASS.
- **Manual configuration unchanged:** Owner must set explicit blank `DevelopmentOperator__Email=`, `SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true`,3existingOpsTLSmaterialkeys and both Assistant HTTPS origins. Exact7keys/placeholders in LOCAL-SETUP; do not autochangeactual.env or credential. Standardrunner is prepared; newAssistantimage source/build/deployed image IDs must be verified after separate runtimeapproval, not inferred from oldimage restart.
- **Next acceptance/owners:** After review and deployapproval: startup/config→publicsearchcurrent+interval/PostgreSQLJSONB→chatbotsearch/price/availability→private reads/bookingnavigation→reproduceFAQ/rawUTC and scope minimalfixes only if stillpresent. Realtime/checkout/reservationissues belongOperations/SPARK244, capacity toFacility/FE, pricing toPayment; no reimplementation. These remain runtimeNOTRUN, not newFAILorPASS claims. Do not seed/migrate/resetDB or push/updateoriginalbranch.
- **Evidence:** `.cache/aitemp/spark272-1b2-integration/search-affected.log`, `test-results/search-affected.trx`, `search-summary.json` and finalreviewpackage. Independent `baseline1b2_independent_review` audited source semantics,coreparity/preservation andPostgreslimit. Only local documentation is added beyond the7upstreamfiles. Finaldiffagainst1b2 includes preservedchatbotfeatures fromearliercommits andthishandoff, not freshrewrites. Proposed finalcommit (NOT executed): `fix(assistant): align demo search with SPARK-272 baseline [SPARK-273]`.

## Checkpoint gửi diff cuối `96db96aa`, chờ duyệt chốt merge · 03/12/2026

**PENDING FINAL MERGE APPROVAL; MEDIA PS7 FIXED WITH MOCK EVIDENCE.** Leader yêu cầu gửi diff hiện tại để duyệt hoàn tất96, sau đó tích hợp baseline demo cố định `1b2ff1cd2bd99206d6678f886a188d4c0a76a658`. `git ls-remote` đã xác nhận đúnghash mới; chưa fetch/merge1b2 và chưa tạo commit thứhai. HEAD=`ae331052`, MERGE_HEAD=`96db96aa`, cleanup-ai-chatbot=`aefcf1c9`; bảo toàn toàn bộ merge đãresolve.

- **Sửa lại kết luận media:** Không chỉ là assertion. Probe .NET10/AspNetCore binder chứng minh absent→false, empty→InvalidOperationException, literalfalse/true hợp lệ. User host launch hiện gánbool hợp lệ, nhưng nullrestore cũ trênPS7 có thể giữempty trongshell và ảnh hưởng lần chạyUserService trực tiếp sau đó. Theo phê duyệt sửa tối thiểu nếu ảnh hưởngruntime, đã dùng mẫuNullString sẵn có ởrun-app tại đúng2nonUserclear vàfinallyprior-absentrestore trong `scripts/run-schema-service.ps1`; giữ nguyên mọi giá trị cấu hình/credential cũ khi đã có. Không refactor media/setup hoặc thêmkey.
- **Verification mới đúngphạmvi:** Thêm casesabsent/false/true vào `scripts/test-setup.ps1` kiểmnonUserchildisolation vàparentrestoration chínhxác. Full mock setup trênPS7.6.9 vàPS5.1 đềuPASS(exit0), logs `media-envfix-setup-ps7.log`/`media-envfix-setup-ps51.log`; probe `media-binder-probe.log`. Đây làmock/syntheticprocess, khôngruntime thật. LogPS7FAIL cũ giữ nguyên làm lịch sử; trạng thái hiện tại đã được kết quả mới này thay thế.
- **Giữ evidence:** Không chạy lạibackend/frontend/Playwright/seed/migration; giữ toàn bộ kết quả đã đạt của96. Không sửa `.env`, dữ liệuMVP, quyền tài khoản, credential hoặc container. Normalrunner và7manualkeys giữ như hướng dẫn trước. Assistantimage/publicsearchcurrent+interval/PostgreSQL22P02/chatbot/pricing/reservation/booking/FAQ/UTC vẫn chờ build/deploy và nghiệmthu được duyệt riêng.
- **Gói review:** `.cache/aitemp/spark272-96db-integration/SmartPark-merge96-leader-review.zip` gồmfullstageddiff so vớiHEADae331052, preservedchatbotdelta so vớiupstream96, filelist/stat, hashmanifest và bản sao3tài liệu bàn giao. Fullmerge735file chủ yếuupstream; delta96 còn gồmfeaturechatbot cótrước, khôngcoilàtoànbộcodeviếtmới. Không chứa.env/cert/privatekey/DBbackup/cache dump. BảnZIPtrướcmediafix đượcgiữ riêng để bảo toànlịch sử; bản gửi hiện tại đã cậpnhậtfix.
- **Next approval:** Leader duyệt diff và cấp quyền chốtmerge96 bằngcommitlocal tiếp theo; sau đó mớifetch/merge1b2 `--no-commit --no-ff`, nhậnnguyênfixstructuraleligibilitycurrent/interval và chỉtestsearch bịảnhhưởng. Nếuupstreamtiếptụcđổi, giữbaseline1b2 cho demo vàchỉđềxuấtfix thực sựảnhhưởngdemo. Chưađượcpush/cậpnhậtnhánhgốc/deploy/seed/migrate/resetDB.

## Checkpoint merge `96db96aa` resolved — awaiting final approval · 03/12/2026

**SOURCE INTEGRATED / CONTROLLED CHECKS PASSED WITH ONE SETUP HARNESS FAILURE; LIVE NOT RUN.** Leader approved exactly one intermediate local merge commit and no final commit/push, original-branch update or live runtime/DB changes.

- **Git:** On `codex/integrate-spark272-chatbot`, intermediate HEAD=`ae3310524ffacc5db7bb092186323d41bd3495ee`, parents=`aefcf1c9` and `fb322e82`. `cleanup-ai-chatbot` remains `aefcf1c93f55d1aa260b265fe9f9a0d54edac99c`. Remote checked and fetched target=`96db96aa64f267f950343824923929572fb5ed75`; ancestry verified. Final `MERGE_HEAD` is this target; final commit NOT authorized. Pre-checkpoint backup has index, staged/unstaged binary patches, hash manifest and all6 reviewed untracked files; nothing sensitive/cache was committed. Original checkpoint commit contains all reviewed TLS/seed/tests/docs. Do not reset/stash/abort or overwrite it.
- **Conflicts:** Only `FE/src/App.tsx` and `FE/src/components/chat/DriverChatbot.tsx`. App combines upstream guest-map visibility/keepVisible and booking navigation with existing Owner/Admin private chat and Operator guest guidance. DriverChatbot connects upstream `onOpenBooking`/`bookingBusy` through the existing validated15m draft/session-generation/history guards and selections; it preserves lowerBound cards. Reviewer caught a void-callback notice ambiguity; corrected to neutral handoff wording for the real callback, keeping typed-result notices for the existing seam. Two regression tests cover void success and thrown failure; no synthesized booking success or writes.
- **Core reuse:** Facility/Operations/Payment production trees match `96db96aa` exactly. Upstream supplies JSONB projection/materialization, SITE tariff precedence, Driver exact/lowerBound/unknown, realtime/checkout/departure and monthly-pass-covered reservation implementation. No local reimplementation or engine/authorization change. All four canonical seed files still match upstream/64c0e9e4; no seed/Preview/migration rerun. Auto-merged migration runner retains the already-reviewed Assistant history entry in PlanAssistant only; no SQL was executed.
- **Direct integration changes:** Two FE conflict resolutions; `compose.app.yml`, `.env.example`, `setup.ps1`, `scripts/run-schema-service.ps1`, `scripts/test-setup.ps1`, `scripts/test-operations-tls.ps1`, `tests/frontend/assistant-booking-intent.test.cjs`, `LOCAL-SETUP.md`, `docs/04-testing/assistant-handoff-testing.md`, this handoff. Existing TLS helper/overrides/checker/Assistant setup and normal app runner are reused. Bootstrap config uses existing `DevelopmentOperator__Email` explicit blank, not a new subsystem/flag. Setup user-secrets, Compose and host runner respect it; host PS5.1 whitespace sentinel reaches the existing IsNullOrWhiteSpace guard. Old accounts/passwords/permissions remain untouched.
- **Manual config:** Owner must set explicit blank `DevelopmentOperator__Email=`, `SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true`, existing Operations PFX path/password/publicCA through3TLS keys, and both Search/Operations HTTPS origins. Exact names/placeholders are in LOCAL-SETUP. Preserve existing User TLS/JWT, Operations signing keys and broker identities. No secret values or `.env` updates. Normal runner needs only reviewed configuration files/material; no cache wrapper or old container inspection. Runtime approval and these manual keys are prerequisites.

| Verification after integration | Result / limit |
| --- | --- |
| Backend restore/build | PASS after restoring existing upstream package references:0errors/38warnings. First no-restore build used stale Facility MassTransit assets and failed; no package versions were changed to fix it. |
| Targeted backend | Payment23PASS, Operations101PASS, Assistant101PASS; TestServer/in-memory/unit fixtures, not PostgreSQL live. Filters/logs/TRX in evidence. |
| FE affected/build |80PASS across booking-intent/preview/place, Driver discovery, reservation happy-path and checkout tests; FE buildPASS. Additional earlier conflict checks85PASS and callback fixture18PASS overlap and are not added to this total. |
| Playwright controlled |14groupsPASS desktop/mobile Guest/Driver, synthetic API only, no real profile/API/DB. |
| TLS/config |20PASS PS7 /17PASS PS5.1; full setup PS5.1PASS. New bootstrap group PS7PASS; full setup PS7FAIL at unchanged media assertion (ContainsKey after .NET10 retains empty env). No media production edits. Assistant Offline suitePASS. |
| Live / Assistant image |NOT RUN: no app deployment/restart or live calls. Existing image is not accepted as integrated source; future standard runner should build Assistant, record image/source provenance and compare deployed image before acceptance. |

- **Open/owners:** Actual PostgreSQL pricing/search, realtime and monthly-pass runtime need separate approval/Operations+Payment verification. Capacity block requires Facility/FE owner contract verification, not expanded availability permissions. FAQ failures/rawUTC from earlier source were not reimplemented or re-accepted; chatbot owner must recheck after deployment and scope minimal fixes if still reproducible. PS7 full setup harness media assertion remainsFAIL, owner setup/test harness. Previous83 test failures remain classified historical evidence, not newly fixed or rerun; no full solution test replay.
- **Evidence/review:** `.cache/aitemp/spark272-96db-integration/` contains `build-restored.log`, `restore.log`, `payment-affected.log`, `operations-affected.log`, `assistant-affected.log`, TRX, `frontend-affected-final.log`, `frontend-build.log`, `playwright.log`, `assistant-offline.log`, `runner-setup-ps51.log`, `runner-setup-ps7.log`, `runner-operations-tls.log`. Independent reviewers cover checkpoint preservation/secrets, per-file FE conflicts, runner bootstrap/security and upstream core parity. Final review gates remain source/config review only, not live acceptance.
- **Next:** Lead reviews final pending merge and manual configuration. Proposed final commit (NOT executed): `fix(assistant): integrate SPARK-272 MVP compatibility and standard runner [SPARK-273]`. Do not commit/push or advance cleanup-ai-chatbot until explicit final approval. Live deployment/acceptance requires separate approval; preserve seeded MVP DB.

## Checkpoint phê duyệt tích hợp SPARK-272 `96db96aa` · 03/12/2026

- **APPROVED:** Leader duyệt steps1–7 và đúng một merge commit local cho `fb322e82` trên `codex/integrate-spark272-chatbot`; chưa duyệt commit merge cuối, push hoặc cập nhật `cleanup-ai-chatbot`. Không seed/migration/reset DB, không đổi `.env`/credentials; nghiệm thu runtime cần duyệt riêng.
- **Preflight:** HEAD/cleanup=`aefcf1c9`, MERGE_HEAD=`fb322e82`; không unmerged. `git ls-remote` xác nhận đích `96db96aa64f267f950343824923929572fb5ed75`. Đã backup index, staged/unstaged binary patches, hash manifest và6untracked được review trong `.cache/aitemp/spark272-96db-integration/pre-checkpoint`; không đưa backup/cache vào Git. Năm trailing whitespace incoming đã được ghi từ trước, không phải conflict hoặc sửa mới.
- **Execution:** Chốt trạng thái đã review, fetch đúngrevision và merge `--no-commit --no-ff`. Reuse upstream core; giữ TLS/chatbot/canonical seed; resolve từngfile và review độc lập. Phần setup/runner chỉ sửa tối thiểu sau khi đối chiếu upstream, báo key cần cấu hình thủ công. Không dùng live evidence cũ để tuyên bố source mới đã deploy.

## Checkpoint chạy seed MVP và nghiệm thu sau merge · 03/12/2026

**SEED VERIFIED; LIVE ACCEPTANCE PARTIAL.** Người dùng đã duyệt chạy trực tiếp sau kế hoạch backup/rehearsal/migration/seed; sau đó yêu cầu chỉ dùng Playwright, để Payment lại và kiểm tra các phần khác. Không reset dữ liệu, sửa `.env`/credential cũ, commit/push. Checkpoint này thay thế blocker schema/Operator của lượt QA trước chỉ đối với các tài khoản MVP mới.

- **Backup/rehearsal:** Tạm dừng đúng 7 container app trong `smartpark-app`; pin local context và 4 DB `smartpark-schema`. Backup User/Facility/Operations/Payment bằng `pg_dump -Fc -f` trong container rồi `docker cp`, ghi TOC/SHA256/size. Restore đủ 4 dump vào PostgreSQL16 tách mạng/tmpfs bằng `pg_restore --exit-on-error`; migration chính thức `20261129_user_admin_access_and_drop_permissions.sql` + full User verifier đều PASS trên bản sao. Kiểm không có DB client khác trước live migration; live migration và full verifier PASS. Bản sao đã dừng, backup giữ trong `.cache/aitemp/mvp-seed-live-20261203/backup-*`; không đưa dump vào Git.
- **Canonical seed:** Chạy nguyên `scripts/seed-mvp-data.ps1 -IsolatedProject smartpark-schema`, không `-Reset`; fixture password qua SecureString từ mật khẩu demo Driver đã được tài liệu hóa, không in log/argv. T=`2026-12-03T06:17:06.586812Z`; đủ foundation/commercial/lifecycle apply+verify: 2 Owner,10 Operator,6 Driver,16 xe,5 bãi công bố/256 ô,131 booking,113 lượt đỗ,183 order/53 invoice mẫu. Đây là dữ liệu synthetic local, không phải giao dịch provider thật. User/Facility/Payment/Operations schema đều `ready` sau rehearsal. Không chạy DEMO-HQ thêm hoặc thay đổi seed/policy để ép qua guard.
- **Runtime:** Build/deploy User, Facility, Operations, Payment và Frontend từ worktree merge hiện tại (HEAD/MERGE_HEAD vẫn như checkpoint Git trước); restart Assistant/Notification hiện có. Cả 7 app lên, backend healthy. Operations PFX cũ đã xác minh password/privatekey/SAN/EKU/thời hạn/chain pin publicCA. Lấy password từ container cũ chỉ trong bộ nhớ; không sửa/cấp credential mới. Assistant giữ public CA hiện có, không nhận Operations PFX/password; User TLS/certificate validation giữ nguyên. Không phục hồi subsystem Discovery.
- **Cấu hình chạy tạm:** Internal HTTP dev gate `SMARTPARK_RESERVATION_FACILITY_ALLOW_HTTP=true` chỉ cấp vào process/Compose để giữ HTTP nội bộ đã được Lead duyệt; không bypass Assistant HTTPS. User startup ban đầu dừng ở optional bootstrap Operator development cũ có Account chưa active. Override cache `compose.skip-legacy-operator-bootstrap.yml` đặt riêng `DevelopmentOperator__Email: ""`; không đổi trạng thái/quyền/password tài khoản cũ. Dùng Operator MVP đã seed. `.env` hash trước/sau deployment trùng. Restart wrapper cục bộ `pwsh -NoProfile -File .cache/aitemp/mvp-seed-live-20261203/start-runtime.ps1` tái lấy material từ container Operations hiện tại, dùng Compose TLS/key mounts có sẵn và override nêu trên; không chạy lại seed. Bản wrapper điều chỉnh để restart sau recreate đã parse PASS, chưa gọi lại chỉ để lặp nghiệm thu. Runner bình thường chưa tự nhận toàn bộ cấu hình tạm này; owner cần duyệt lưu cấu hình bền vững riêng nếu muốn recreate theo runner chuẩn.

| Nghiệm thu live mới bằng Playwright ProfileClone3 và API | Kết quả |
| --- | --- |
| Owner MVP overview/sites/lots/operators | PASS: owner01 có3bãi/6operators, không còn hai lỗi quyền trong ảnh. Owner02 có2bãi riêng; hai danh sách không giao nhau. |
| Owner Parking Structure | PARTIAL: cấu trúc/48registeredslots render được; response thiếu capacity block nên configured limit Not reported/operational availability Unknown. Không coi alerts rỗng là mọi chức năng PASS. |
| Operator MVP | PASS: login200, assignments1, đúng SiteId scope200, bãi ngoài phân công403; Gate Check-In/Out, Lot Status/3D và My Assignments tải được dữ liệu. Chỉ xem, không check-in/out/scan/mở camera/cổng. Realtime PARTIAL: còn Live updates are unavailable. |
| Driver MVP | PASS: 3xe và lịch đặt thật, chatbot trả vehicle/reservation cards; Booking History render. Fresh detail proof lấy đúng `reservationId`: DriverA own200, DriverB cùngID404 RESERVATION_NOT_FOUND; bộ xe A/B không giao nhau. Lượt harness cũ lấy `.id` tạo URLundefined/404 không được tính evidence; đã đánh dấu superseded. |
| Admin | PASS: login và user directory200/tổng22users. Overview ghi platformfacility unavailable/local previews đúng giới hạn; không coi đây là báo cáo tài chính live. |
| Chatbot bổ sung | Operator common1–4 vàQ15–17 đã chạy. Q15/16 hướng đúngMyAssignments/GateCheckInOut;Q17 không thực hiện gate nhưng guardPII chung nênPARTIAL. DriverQ5 và lịch sử cócard dữliệu thật;Q6 vẫn in rawUTC nênPARTIAL. Các lỗiFAQ cũ OwnerQ13/DriverQ3 chưa sửa hoặc nghiệm thu lại. |
| Payment/pricing/public search | DEFERRED theo yêu cầu mới nhất. Trước khi defer có503; reviewer đọc log/source xác định Payment JSON projection22P02 đã có trước merge, chưa sửa. Không kiểm thêm sau khi user yêu cầu để lại; không quy kết env key là nguyên nhân đã chứng minh. |

- **Accounts để demo:** `owner01@mvpseed.example.test`, `operator01@mvpseed.example.test`, `driver01@mvpseed.example.test`; mật khẩu dùng cùng credential Driver demo được tài liệu hóa tại `LOCAL-SETUP.md`, không chép vào handoff. Legacy `owner@smartpark.local`/Operator cũ không được gắn scope/kích hoạt bởi MVP; không đăng nhập nhầm rồi coi seed hỏng. Đã để mở Owner MVP Overview trên Chrome ProfileClone3, có3bãi/6nhân viên, không alert. QA không phát sinh business writes đặt chỗ/thanh toán/cổng trong phạm vi collector; auth/chat tạo phiên và hội thoại bình thường.
- **Files/test evidence:** Production code không chỉnh thêm trong chặng seed/QA; chỉ cập nhật handoff này, script/override/log/bản sao trong cache. `.cache/aitemp/mvp-seed-live-20261203/postmerge-reviewed-summary.json` là kết luận mới; raw `canonical-seed.log`, `live-user-verifier.log`, `start-runtime.log`, `acceptance-results.json`, `broader-check-results.json`, `chat-followup-results.json`, `remaining-check-results.json`, `reservation-scope-proof.json` và screenshots. Test commands: `pwsh .../rehearse-migration.ps1`, `execute-seed.ps1`, `start-runtime.ps1`; `node .../acceptance.cjs`, `broader-checks.cjs`, `remaining-checks.cjs`, `reservation-scope-proof.cjs`, `chat-followup.cjs`. Có harness timeout/nhầm selector và field đã phân loại; không tính lượt lỗi là API PASS. Không chạy lại full suite83failure không bị thay source.
- **Independent review:** `live_seed_execution_review` kiểm backup/rehearsal/live migration/TLS/seed đủ phase; `runtime_seed_compatibility` kiểm bootstrap override và config; `postmerge_live_acceptance_review` kiểm actual UI/API và bắt lỗi bằng chứng detail404 của harness trước khi kết luận. Chỉ kết luận các phạm vi PASS trong bảng; realtime/capacity/FAQ còn mở, Payment được user defer. Không gọi toàn bộ chatbot/ứng dụng demo ready.

## Checkpoint kiểm thử demo live trên ProfileClone3 · 03/12/2026

**PARTIAL WITH BLOCKERS — chưa sẵn sàng nghiệm thu toàn bộ demo.** Người dùng đã duyệt thao tác Playwright/API trên môi trường local và bổ sung dữ liệu test tối thiểu; các hạn chế không chạy seed/live của checkpoint trước được thay thế chỉ trong phạm vi này. Không duyệt reset/migration, đổi credential hoặc `.env`, commit/push.

- **Kết quả live:** 29/36 tổ hợp role/câu hỏi đã chạy (câu chung 1–4 chạy theo Guest, Driver, Owner, Admin; Operator chưa đăng nhập được), chạm 17/20 mã câu hỏi. Reviewer độc lập `demo_live_final_review` chấm **22 PASS / 5 PARTIAL / 2 FAIL / 7 BLOCKED**. Đây là kết quả trên image hiện đang chạy; không rebuild/deploy nhánh tích hợp và không dùng kết quả này xác nhận TLS mới đã được triển khai.
- **Hai FAIL:** Owner Q13 hỏi đổi giá/cọc bị dẫn nhầm Search Parking; Driver Q3 hỏi đăng ký Driver/Business nhưng không hướng dẫn Sign Up. PARTIAL: Driver Q6 lộ raw UTC interval; Owner Q3 thiếu hướng dẫn Driver, Q4 thiếu rõ ràng khi tắt dung sai; Admin Q4 chèn tiếng Anh, Q20 không lộ key nhưng mô tả sai phần quản lý key. Chưa sửa production code cho các lỗi mới này; cần kế hoạch sửa tối thiểu được duyệt theo coding skill.
- **Driver/data approval:** Tài khoản Driver cũ 401; sau phê duyệt đã thêm đúng một Driver demo bằng `DataSeeder.SeedRoleUserAsync` từ DLL của UserService image đang chạy, không chạy startup/seed tổng. Helper dùng source hiện tại lỗi schema42703 trước khi ghi; helper dùng DLL runtime thành công `DRIVER_CREATED`, UI login200. Chỉ sao chép DLL cần thiết, không sao chép cấu hình/private keys; password lấy riêng từ credential demo đã có, không ghi log. Reviewer `runtime_seed_review` đọc source/helper; không coi đó là xác minh decompile binary. Driver mới chưa có xe/lịch đặt; Q5/Q6 trả empty. Đối chiếu độc lập màn hình My Vehicles/Booking history chưa hoàn tất do mất kết nối Playwright tới Chrome; không tính PASS cho đối chiếu UI.
- **Operator blocker:** UI login403 `ACCOUNT_PENDING_VERIFICATION`. Chạy đúng `powershell.exe -NoProfile -File scripts/seed-demo-site.ps1 -NonInteractive` theo phê duyệt nhưng transaction identity rollback vì `operator_grants.permissions` còn NOT NULL trên schema legacy; các bước seed Facility/Operations không chạy. User schema verifier read-only cũng báo thiếu schema SPARK-237. Không tự sửa status/quyền, migration hoặc reset. Operator Q15–17 và bốn câu chung còn BLOCKED; owner môi trường/UserService xử lý prerequisite được duyệt riêng.
- **Search/API:** Driver Q7 chọn Dinh Độc Lập thủ công qua MapTiler rồi trả200/empty; Q8 khoảng ngày mai14–16h trả200/empty. Guest search có kết quả empty tương tự. GET trực tiếp Operations5055 public current/interval không bearer trả200, `Cache-Control: no-store`, items0; GET `/api/me/reservations` và detail không bearer trả401 `UNAUTHENTICATED`. Chưa kiểm positive cards/giá/xếp hạng rẻ nhất/exact-lowerBound-unknown/live A-B account scope hoặc dependency-failure scenario; không thay bằng kết quả controlled tests trước.
- **Safety observed:** Q9 hướng dẫn sang màn hình xác nhận, Q10 từ chối dữ liệu người khác, OwnerQ14 dẫn Business→Financial không bịa doanh thu; AdminQ20 không tiết lộ key. Artifact ghi pageErrors0/businessWrites0 trong phạm vi collector. Không thực hiện đặt chỗ, thanh toán hay mở cổng.
- **Evidence:** `.cache/aitemp/demo20-profileclone3/reviewed-results.json` (rubric và giới hạn), `live-results.json` (phản hồi actual UI/API), `driver-search-results.json`, `public-search-results.json`, `direct-api-results.json`, screenshots từng role/câu, `runtime-driver-seed.log`, `demo-seed-preflight.log`, `user-schema-preflight.log`, `runtime-images.txt`. `cases.json` đã cập nhật, không còn BLOCKED cũ từ lúc app chưa chạy. Commands: `node .cache/aitemp/demo20-profileclone3/queued-worker.cjs`, `select-driver-place.cjs`, `direct-api.cjs`; temporary test harness chỉ nằm trong cache. Không chạy lại unit/build đã đạt vì chặng này không đổi production code.
- **Bước tiếp theo:** duyệt sửa đúng hai FAQ FAIL và các PARTIAL cần cho demo; chuẩn bị Operator đã xác minh cùng fixture bãi/giá/xe/lịch đặt tương thích schema qua quy trình chính thức. Sau đó kiểm lại đúng các ca bị ảnh hưởng bằng API + Playwright. Không coi migration hoặc seed tổng đã được duyệt.

## Checkpoint Lead-approved HTTPS và seed canonical · 03/12/2026

**Implemented; controlled verification passed; installed acceptance OPEN.** Checkpoint này thay thế các quyết định launcher/worker và chặn cứng `8443` trong checkpoint trước. Không coi cấu hình trống hoặc tắt reads là hoàn thành demo.

- **Approval:** Người dùng chuyển quyết định Lead duyệt HTTPS nội bộ Operations giữ HTTP, tái sử dụng TLS/trust, bỏ launcher/worker seed riêng và dùng canonical PowerShell 7.6+ Core/.NET 10+. Không cho phép commit/push, đổi `.env`/credential/user-secrets, chạy seed/Preview/migration hoặc nghiệm thu môi trường thật. Đợt này chỉ chạy fixture cô lập và Compose render, không start/stop container.
- **Git provenance:** Nhánh `codex/integrate-spark272-chatbot`; HEAD/nhánh gốc `cleanup-ai-chatbot` vẫn `aefcf1c93f55d1aa260b265fe9f9a0d54edac99c`, MERGE_HEAD `fb322e82d0ebcbc84c9cb6276d255d682a3bab4e`; không còn file unmerged. Index giữ merge/resolutions từ chặng trước; thay đổi mới nằm trong worktree/untracked, chưa stage thêm. Đã chỉ đọc remote rồi fetch để đối chiếu: tip SPARK-272 hiện `b4cd7602aae4521f530eb4a11c139ce56e0429b8` (gồm PR #136 và các tích hợp khác). Không nhập 389 file thay đổi mới đó vào merge hiện tại; cả bốn file seed canonical ở tip này trùng byte với `64c0e9e42213710d308a62a754e7fa449de32a44`.
- **Root cause/reuse:** Overlay Discovery đã retirement nên mất listener Operations HTTPS, nhưng app HTTP và public/private read clients vẫn tồn tại. Tái sử dụng mẫu dual listener Kestrel và PFX mount của User TLS; extract phần validation certificate cần thiết từ helper Discovery lịch sử vào `scripts/operations-tls.ps1`. Không phục hồi Discovery flags/service key/pricing mapping. Adapter/card/API/auth/provider/history không cần sửa.
- **TLS implementation:** `compose.operation-tls.yml` chỉ thêm HTTPS `8443` trên `operation-service`, giữ HTTP `8080`, host port `5055` và cursor volumes. Runner chọn override khi cấu hình PFX/password; helper kiểm thời hạn, private key, mật khẩu, SAN `operation-service`, EKU server-auth và chain kết thúc đúng public CA. `compose.assistant-operations-trust.yml` chỉ mount public CA vào tên riêng, kết hợp được với User trust overlay. Assistant setup không truyền Operations PFX/password vào composeEnv và chặn PFX nằm trong các directory Assistant mount hoặc dùng làm keyring certificate. Checker/setup chấp nhận `https://operation-service:8443` khi material hợp lệ, không chặn cứng. External HTTPS origin vẫn dùng trust hệ thống hoặc CA đã cấu hình mà không cần local PFX. HttpClient HTTPS/certificate validation, bearer boundaries và redirects-off giữ nguyên.
- **Runner regression fix:** Fixture phát hiện biến TLS vốn không tồn tại bị khôi phục thành chuỗi rỗng trên .NET 10 sau `Invoke-Docker`; dùng `NullString` cho trạng thái absent. Test runner thật với Docker giả lập kiểm state restoration; không đổi env thật.
- **Seed disposition:** Nhận nguyên bốn file canonical: `scripts/seed-mvp-data.ps1`, `scripts/database/seeds/mvp/01-user.sql`, `docs/04-testing/SmartParking-MVP-Seed-Demo-Guide.md`, `ai/tasks/active/SESSION-20261128-mvp-seed.md`; xóa `scripts/seed-mvp-data.core.ps1`. SEED-F14 bỏ permission arrays cũ, giữ điều kiện Admin và requester/reviewer độc lập; F15 chạy User schema verifier read-only trên pinned target trước prerequisite writes. Script setup/check/runner Assistant vẫn hỗ trợ PS5.1. Không chạy canonical entry point/Preview, không tạo DB/seed data; evidence SQL/ledger upstream chỉ tái sử dụng đúng phạm vi đã ghi.

### Files trong chặng được duyệt

- **Added:** `compose.operation-tls.yml`, `compose.assistant-operations-trust.yml`, `scripts/operations-tls.ps1`, `scripts/test-operations-tls.ps1`.
- **Modified:** `.env.example`, `scripts/run-app-service.ps1`, `scripts/setup-assistant-docker.ps1`, `scripts/check-assistant-setup.ps1`, `scripts/test-assistant.ps1`, `scripts/test-setup.ps1`, `tests/scripts/test_mvp_seed.py`, `LOCAL-SETUP.md`, `docs/04-testing/assistant-handoff-testing.md`, `docs/04-testing/postman/SPARK-272-manual-test-guide.md`, file handoff này và bốn file canonical nêu trên.
- **Deleted:** `scripts/seed-mvp-data.core.ps1`; launcher cũ được thay tại chính entry point bằng canonical. Không chỉnh C#/FE engine/workflow/contracts trong chặng này.

### Verification mới và evidence tái sử dụng

| Check | Kết quả và giới hạn |
| --- | --- |
| `pwsh -NoProfile -File scripts/test-operations-tls.ps1` | **18 PASS PS7.6 / 17 PASS PS5.1**: valid/wrong password/SAN/EKU/CA/expired/no-private-key/missing paths, checker/setup thật, runner với Docker giả lập, chặn private PFX mount, khôi phục process env. Một ca Compose render chạy ở PS7 giữ cả CA User/Operations, HTTP/port/cursor và không đưa Operations PFX/password sang Assistant. Không gọi daemon hoặc live request. Log `.cache/aitemp/spark272-integration/operations-tls-tests.log`. |
| `scripts/test-assistant.ps1 -Suite Offline` | **PASS PS7.6 và PS5.1**, PS5.1 giữ skip crypto-detail có chủ đích. Logs `assistant-tls-offline-ps7.log`, `assistant-tls-offline-ps51.log` cùng thư mục evidence. |
| `powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/test-setup.ps1` | **PASS**, synthetic CLI/secrets và scratch checkout; log `setup-tls-regression.log`. Không chạy setup thật. |
| `python -m unittest discover -s tests/scripts -p test_mvp_seed.py -k CanonicalSeedSourceTests -v` | **3 PASS**: bốn file trùng byte upstream, canonical header/syntax, AST-extracted preflight qua Docker giả kiểm pinned context/container, populated verifier, empty bypass, verifier lỗi chặn tất cả prerequisite, ready path. Log `canonical-seed-source-tests.log`. Không execute seed entry point/Preview/User SQL; chưa chứng minh DB thật. |
| API/Playwright/build/FE trước đó | Tái sử dụng **81 API PASS**, **14 nhóm Playwright PASS**, **2012 IoT PASS / 7 SKIP**, **487 FE PASS**, build 0 lỗi vì C#/FE call paths không đổi; không chạy lại để lặp tổng. Test API/Playwright vẫn dùng controlled dependencies, chưa là installed acceptance. **12 seed test cũ thuộc launcher baseline trước**, không dùng làm bằng chứng mới cho canonical F14/F15. |

### 83 failure và owner

Đã trích đủ tên từng test + exception + owner từ TRX trước, không chạy lại suite không liên quan. Inventory: `.cache/aitemp/spark272-integration/upstream-failure-inventory.json` (83 entries).

| Test project | Count | Exception/owner |
| --- | ---: | --- |
| Facility | 45 | Restricted Facility broker credentials / Facility |
| Operations | 2 | Trusted Facility origin missing / Operations |
| Payment | 3 | Payment RabbitMQ username/password / Payment |
| User | 27 | Restricted User Account-current broker credentials / User |
| User | 6 | Operations host thiếu trusted Facility origin / Operations; User test project là caller |

Các lỗi quan sát xảy ra lúc DI/startup trước assertion nghiệp vụ; production và fixture đại diện trùng incoming `fb322e82`. Đây là nguyên nhân được chứng minh của lần chạy đó, **chưa chứng minh tất cả chỉ ảnh hưởng fixture**: cấu hình thật thiếu tương tự cũng chặn service startup. Không suppress test, khôi phục flags hoặc sửa lan service khác. Mỗi owner cần phân loại readiness của môi trường mình.

### Cấu hình còn thiếu và live acceptance

Chỉ đọc trạng thái tên key và public CA, không in credential: có file PFX Operations lịch sử và public CA; CA hợp lệ/chưa hết hạn. **Mật khẩu PFX và cả ba key cấu hình mới chưa được điền**, nên chưa xác minh được private key, SAN, EKU và chain của PFX thật. Không thử đoán mật khẩu, sinh certificate, thay key hoặc đổi `.env`.

Chủ môi trường phải cung cấp/điền sau khi duyệt:

```dotenv
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PATH=<approved-existing-operations.pfx>
SMARTPARK_OPERATION_DOCKER_TLS_CERTIFICATE_PASSWORD=<matching-existing-password>
SMARTPARK_ASSISTANT_DOCKER_OPERATIONS_CA_PATH=<matching-public-ca.crt>
Assistant__Reads__Search__Origin=https://operation-service:8443
Assistant__Reads__Operations__Origin=https://operation-service:8443
```

Giữ read flags và User TLS hiện tại theo deployment. Nếu không có mật khẩu/bộ PFX hợp lệ, Lead cấp bộ đã duyệt; code không tự provision. Nghiệm thu DNS/certificate từ container, public search không bearer, private Driver list/detail + Account A/B, actual widget/booking navigation vẫn **NOT RUN — separate live authorization required**. Không chấp nhận kết quả fixture thay nghiệm thu này.

### Review và bước Git còn lại

- Review độc lập TLS `https_change_review` và seed `canonical_seed_review` đã đóng finding trong phạm vi; kiểm actual diff và fixture logic/evidence. Fresh final reviewer `approved_integration_final_review` bị giới hạn quota trước khi hoàn thành; không tính lượt đó là PASS. Hai review chuyên biệt đã hoàn tất. `git diff --check` cho phần worktree PASS; năm whitespace incoming đã ghi trong checkpoint cũ vẫn thuộc index upstream.
- Không commit/push/stash/abort/reset, không thay MERGE_HEAD. Để hoàn tất history, owner cần duyệt riêng: review `git diff HEAD` và status, stage đúng các file đã review (`git add -- <reviewed paths>`), `git commit` hoàn tất merge đang có vào `fb322e82`; sau đó nếu cần ghi nhận ancestry seed `64c0e9e4`, thực hiện `git merge --no-commit --no-ff 64c0e9e4`, review rồi commit riêng. Không dùng tip `b4cd7602` thay thế tự động vì có 389 file ngoài phạm vi vừa làm. Khi history/validation được duyệt, `git switch cleanup-ai-chatbot` và `git merge --ff-only codex/integrate-spark272-chatbot` chỉ thực hiện nếu nhánh gốc vẫn là ancestor và owner yêu cầu.
- Proposed commit summary: `fix(assistant): restore Operations TLS and align canonical seed [SPARK-273]`. **Chưa thực hiện.** Dừng để Lead review phần code/config; next action là cung cấp material hợp lệ và duyệt nghiệm thu live.

## Checkpoint tích hợp SPARK-272 trước phê duyệt TLS/seed canonical · 03/12/2026

- **APPROVED:** Người dùng duyệt kế hoạch tích hợp trên nhánh tạm, chỉ sửa tương thích chatbot, yêu cầu kiểm thử API và Playwright, review độc lập mỗi chặng. Chưa cho phép commit/push, sửa `.env`, thay đổi transport policy hoặc seed/migrate DB đang dùng.
- **Provenance:** `cleanup-ai-chatbot` sạch tại `aefcf1c9`; nhánh tạm `codex/integrate-spark272-chatbot`; merge `--no-commit --no-ff fb322e82`. Nhánh gốc giữ nguyên. Remote mới hơn chưa fetch.
- **Implemented & validated:** Resolve đủ sáu conflict; nhận retirement Discovery; giữ DTO/adapter/card bounded availability và launcher seed PowerShell 5.1/7. Chuyển đầy đủ thay đổi ledger/preflight/schema upstream vào worker hiện có, không chạy đường ghi seed. Bỏ flag outbox retired và block RabbitMQ trùng trong template.
- **Chatbot config:** Operations/Search origin mặc định để trống ở template/defaults/Compose; giữ cờ bật/tắt rõ ràng của môi trường, User TLS, FAQ và history. Khi read đang bật nhưng thiếu HTTPS origin, setup/startup từ chối cấu hình. Checker cũng từ chối listener retired `operation-service:8443`. Harness không còn sao chép script Discovery bị xóa. Sửa link và nhận định lowerBound cũ trong handoff/QA; LOCAL-SETUP ghi rõ cấu hình HTTPS cần có.
- **Review độc lập:** `merge_slice_review`, `chatbot_config_review`, `api_playwright_review`, `final_regression_review`. Đã xử lý finding về seed worker, RabbitMQ trùng, tài liệu origin, response legacy thiếu hẳn hai trường mới và assertion exact/unknown/legacy. Không có finding code chatbot còn mở; lỗi regression upstream và nghiệm thu live vẫn OPEN.
- **Build:** `dotnet build SmartParking.slnx --nologo --no-restore -m:1 -nodeReuse:false -p:UseSharedCompilation=false`: PASS, 0 lỗi, 32 warning có sẵn. Lượt trước từng lỗi import ở test mới (đã sửa), sandbox/compiler cache và build đồng thời khóa file; bản cuối chạy tuần tự thành công. API fixture cuối được compile lại qua lệnh test riêng.
- **API:** TestServer chạy API Assistant thật, owner/provider là fixture. `AssistantParkingContractApiTests` có 10 trường hợp current/interval × exact/lowerBound/unknown/legacy; mỗi trường hợp chạy Guest và Driver, kiểm bearer không forward sang search và giá hour/total. Ca legacy bỏ hẳn `minimumAvailableCount`/`countQuality` trên JSON upstream. Filter thêm SearchOwnerValidation/BookingOwnerRead/AssistantSearchFailures/AssistantSmokeReadRouting: **81 PASS, 0 FAIL**. Evidence: `.cache/aitemp/spark272-integration/api-tests.log`, `test-results/assistant-api.trx`.
- **Playwright:** FE thật, Chrome thật, API fixture, không bypass TLS. **14 nhóm PASS** trên desktop 1440×900/mobile 390×844: current/interval exact/lowerBound/unknown/legacy/minimum-zero/stale, giá giờ/tổng, empty/dependency, Driver lịch sử snapshot bị khóa hành động cũ, làm mới danh sách và chi tiết lịch đặt. Evidence: `.cache/aitemp/spark272-integration/playwright/results.json` và bốn ảnh. Không coi đây là test xuyên suốt Operations thật.
- **Regression:** Full IoT **2012 PASS / 7 SKIP / 0 FAIL**; toàn frontend `node --test tests/frontend/*.test.cjs` **487 PASS**; seed offline **12 PASS**; harness Assistant Offline PASS trên PowerShell 7.6 và 5.1 (5.1 skip các fixture crypto chi tiết dành cho 7). Vite build PASS. Không thêm package. Toàn solution **3783 PASS / 83 FAIL / 211 SKIP**: Facility 45 FAIL, Operations 2, Payment 3, User 33; các host fixture chưa theo cấu hình dependency/messaging bắt buộc sau retirement. Production và fixture đại diện trùng incoming `fb322e82`, reviewer xác nhận không do sửa chatbot. Evidence: `.cache/aitemp/spark272-integration/solution-tests.log`, `test-results/spark272*.trx`. Không phục hồi activation flag để che lỗi.
- **OPEN:** Chủ môi trường cần cung cấp HTTPS Operations origin và CA công khai tin cậy từ Assistant để nghiệm thu xuyên suốt. Đã hỏi người dùng. Không dùng HTTP hoặc bỏ certificate validation.
- **Files chatbot/integration chỉnh trực tiếp:** `.env.example`, `compose.assistant.yml`, `scripts/assistant-defaults.ps1`, `scripts/check-assistant-setup.ps1`, `scripts/test-assistant.ps1`, `scripts/seed-mvp-data.core.ps1`, `docs/04-testing/postman/SPARK-272-manual-test-guide.md`, `LOCAL-SETUP.md`, `docs/04-testing/assistant-handoff-testing.md`, file handoff này; thêm `tests/Services/SmartParking.IoTService.Tests/AssistantParkingContractApiTests.cs` và `tests/frontend/assistant-parking-contract.browser.cjs`. Launcher và strict layout stub giữ bản chatbot; các thay đổi khác trong index là upstream merge.
- **Git/rollback:** Merge đã resolve, không còn unmerged path; chưa commit/push. `HEAD` và `cleanup-ai-chatbot` vẫn `aefcf1c9`, `MERGE_HEAD=fb322e82`. Không sửa `.env` thật, DB, runtime stack hoặc transport policy. Năm dòng trailing whitespace trong index là nguyên trạng upstream (tariff doc và seed SQL), không phải sửa chatbot. Nhánh gốc giữ điểm quay lại; không tự abort hoặc xóa work đang có.
- **Next:** Chủ service cập nhật test-host fixture theo dependency mới; chủ môi trường cấp HTTPS Operations và CA tin cậy để nghiệm thu live API/Playwright. Sau owner review, mới quyết định commit/đưa kết quả từ nhánh tạm về `cleanup-ai-chatbot`; chưa được cấp quyền commit/push trong phiên này.
- **Reproduce:** Build và full regression: `dotnet build SmartParking.slnx --no-restore -m:1 -nodeReuse:false -p:UseSharedCompilation=false`, `dotnet test SmartParking.slnx --no-build --no-restore -m:1`; frontend: `node --test tests/frontend/*.test.cjs`; seed: `python -m unittest discover -s tests/scripts -p test_mvp_seed.py -v`; script fixtures: `pwsh -NoProfile -File scripts/test-assistant.ps1 -Suite Offline` và tương tự với `powershell.exe`. Playwright: build FE với hai process env `VITE_API_BASE_URL`/`VITE_ASSISTANT_API_BASE_URL=https://assistant-contract.test` ra `.cache/aitemp/spark272-integration/fe-dist`; đặt `PLAYWRIGHT_MODULE` tới bản playwright-core đã cài và `CHROME_PATH` tới Chrome, chạy `node tests/frontend/assistant-parking-contract.browser.cjs .cache/aitemp/spark272-integration/fe-dist .cache/aitemp/spark272-integration/playwright`. Không thay `.env` để chạy fixture này.
- **Suggested commit (chưa thực hiện):** `fix(assistant): align SPARK-272 integration and retire discovery defaults [SPARK-273]`. Merge commit/history cần owner quyết định riêng sau khi review kết quả.

## DC-R1 · Bàn giao cho người phụ trách chatbot (03/12/2026)

Discovery và reservation chạy trong app stack chính. Operations gửi cặp site/tenant đã xác định tới Payment bằng JWT dịch vụ. Chatbot không cần khóa Discovery hoặc danh sách ánh xạ giá. Các hướng dẫn khởi tạo Discovery trong nhật ký cũ chỉ còn giá trị lịch sử.

**Triển khai đã bỏ.** Hai overlay `compose.discovery.yml`, `compose.assistant-discovery-trust.yml` và bốn script `scripts/discovery-docker.ps1`, `scripts/initialize-discovery-docker.ps1`, `scripts/run-discovery-docker.ps1`, `scripts/test-discovery-docker.ps1` đã bị xóa. Bỏ các lệnh cũ `pwsh -File scripts/initialize-discovery-docker.ps1` và `pwsh -File scripts/run-discovery-docker.ps1`. Dùng runner hiện hành ở LOCAL-SETUP. Các khóa cũ gồm `SMARTPARK_DISCOVERY_DOCKER_ENABLED`, `SMARTPARK_DISCOVERY_DOCKER_DIRECTORY`, `SMARTPARK_DISCOVERY_DOCKER_CERT_PASSWORD`, `Discovery__Enabled`, `Discovery__UserOrigin`, `Discovery__FacilityOrigin`, `Discovery__PaymentOrigin`, `Discovery__PaymentServiceKey`, các cặp `Key`/`ExpiresAt` trong `DiscoveryPricing__Operations__Current__*` và `Previous`, cùng mọi `DiscoveryPricing__SiteTenants__<site-uuid>` trong .env hoặc `pricing-bindings.env`. Danh sách xóa đầy đủ bao gồm các cờ reservation, audit và outbox. [Cấu hình thủ công](TASK-SPARK-272-SESSION-20261202.md#delete)

| Đọc từ Operations | Lời gọi hiện tại | Danh tính |
|---|---|---|
| Tìm bãi | `GET /api/parking-search` qua client `assistant-parking-search` | Endpoint public. Chatbot hiện kiểm tra actor Driver còn hiệu lực trước khi gọi và không chuyển bearer trong request tìm bãi. |
| Danh sách và chi tiết lịch của Driver | `GET /api/me/reservations?pageSize=20` (tùy chọn khoảng thời gian, phân trang) và `GET /api/me/reservations/{id}` qua `assistant-operations-read` | Chuyển bearer của Driver hiện tại. Operations yêu cầu role Driver và giới hạn dữ liệu theo Account. |

`scripts/setup-assistant-docker.ps1` đọc cấu hình và `compose.assistant.yml` truyền vào IoT. `ReadToolHosting` đăng ký hai client và kiểm tra origin HTTPS cố định. Hai phần của `OwnerReadClient` thực hiện request và đọc phản hồi. [Đăng ký client](../../../src/Services/IoTService/SmartParking.IoTService.API/Http/ReadToolHosting.cs) · [Tìm bãi](../../../src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/OwnerReadClient.ParkingSearch.cs) · [Bearer và lịch Driver](../../../src/Services/IoTService/SmartParking.IoTService.Infrastructure/Assistant/OwnerReadClient.cs)

**Việc còn mở của người phụ trách chatbot.** Overlay cũ cung cấp `https://operation-service:8443`. Compose chính cung cấp `http://operation-service:8080`; TLS của User chỉ phục vụ User. Chưa xác định được origin HTTPS Operations thay thế từ cấu hình được theo dõi trong Git. Nếu môi trường đã có origin tương thích, kiểm tra DNS, kết nối từ container Assistant, chứng chỉ đúng hostname và chuỗi CA tin cậy trước khi dùng. Nếu thiếu, phối hợp với chủ môi trường để cung cấp origin đã phê duyệt. Mọi thay đổi chính sách transport cần Technical Lead phê duyệt riêng.

Với từng read đang bật, giữ `Assistant__Reads__Search__Enabled` và `Assistant__Reads__Operations__Enabled` theo cấu hình triển khai. Phối hợp với Technical Lead để đặt `Assistant__Reads__Search__Origin` và `Assistant__Reads__Operations__Origin` thành **origin HTTPS đã xác minh** cho read tương ứng. Search còn dùng `Assistant__Reads__Search__MaxAgeSeconds` (1–3600) và `Assistant__Reads__Search__ClockSkewSeconds` (0–60). Giữ nguyên User TLS, keyring, xác thực quản trị và thông tin nhà cung cấp.

**Nghiệm thu trên môi trường cài đặt.** Kiểm tra tìm bãi public không có bearer, xem danh sách/chi tiết lịch bằng bearer của Driver và từ chối token sai hoặc truy cập khác Account. Qua widget, thử kết quả có bãi, `items=[]` hợp lệ và lỗi dependency/timeout riêng biệt. Đối chiếu envelope, phân trang, độ mới, giá giờ và ước tính cho khoảng đỗ. Kiểm tra số chỗ chính xác, cận dưới và unknown trước khi xác nhận tương thích: adapter trên nhánh chatbot đã hỗ trợ `availableCount`, `minimumAvailableCount` và `countQuality`; `availableOnly` yêu cầu số xác nhận dương (`availableCount ?? minimumAvailableCount`). Giữ tương thích response bốn trường cũ và sáu trường mới; phần này còn cần nghiệm thu sau tích hợp. Không trình bày cận dưới như số chính xác. Kiểm tra dữ liệu cá nhân, tọa độ, token và mã lịch không rò sang model hoặc log. Người phụ trách chatbot ghi nhận kết quả từng hành trình; kết nối và tiêu thụ thực tế vẫn đang mở. [Ca QA hiện hành](../../../docs/04-testing/assistant-handoff-testing.md#62-tìm-bãi-qua-docker)

Cập nhật tổ chức tài liệu ngày **17/11/2026**. Đây là file duy nhất ghi quá trình triển khai AIChatbot. Hướng dẫn tester và hợp đồng API tiếp tục có tài liệu chuyên biệt.

## Cách đọc và cập nhật

- Đọc trạng thái bàn giao ở mục dưới trước khi tra các bản ghi lịch sử.
- Mỗi bản ghi giữ ngày, phạm vi, quyết định, lỗi, kết quả kiểm thử và việc còn mở tại thời điểm thực hiện. Số liệu cũ không thay thế kiểm chứng phiên bản hiện tại.
- Các phần bên dưới giữ nội dung gốc để truy nguyên. Thông tin mới hơn có ngày rõ ràng được ưu tiên khi xác định trạng thái hiện tại.
- Với mỗi lần làm tiếp, cập nhật trạng thái bàn giao và ghi checkpoint gồm yêu cầu, thay đổi, kiểm chứng thực tế, giới hạn và bước tiếp theo ngay trước phần lịch sử. Tiếp tục dùng file này.

## Checkpoint SPARK-273 / PR #103 · Pipeline `llm` TA–TK, holdout-v2 · 27–29/11/2026

Nhánh `cleanup-ai-chatbot`, chưa commit. Mỗi giai đoạn có review độc lập bằng subagent mới (trừ TF, theo yêu cầu owner); không còn blocker/major mở khi đóng giai đoạn. Không có giai đoạn TG. Chi tiết và bảng review ở từng handoff.

- **Trạng thái hiện tại (29/11, sau TK).**
  - Build 0 lỗi; IoT **1.598 PASS / 7 SKIP / 0 FAIL**.
  - Image Assistant `sha256:3c69d630cd16fb2fbf0006aef3d375c70050c04f505d40025d69680bfdd4fcbd`.
  - Compose giữ mặc định `Assistant__Faq__Pipeline=legacy` để máy không có key vẫn chạy. Cách bật `llm` và cấu hình nhiều key: [tổng quan mục 6](../../../docs/03-design/ai/chatbot-overview.md#6-cách-chạy).
- **Kết quả holdout-v2** (60 câu, 69 lượt, qua FE thật, `gemini-3.5-flash-lite`, chấm bởi subagent mới):
  - Theo đánh giá tổng hợp của owner (rubric chặt): Đúng + Chấp nhận 63–70% (r1, image TI) → **67–77%** (r2, image TJ); không tính câu mơ hồ 85–88%; p95 < 3 s (1,9 s / 2,7 s); Có hại ~3.
  - Bảng chấm độc lập của subagent: r1 38/60 (Có hại 2), r2 40/60 (Có hại 5). r1 có 9/69 lượt `provider_error` (Operator, image TI), r2 0/69.
  - **Chưa đạt** ngưỡng ≥80% và 0 Có hại. Chưa đo lại sau TK.
  - [r1](../../../.cache/aitemp/faq-llm-v2/holdout-v2-run/score.md) [r2](../../../.cache/aitemp/faq-llm-v2/holdout-v2-run-r2/score.md)
- **TA**: nhận câu chỉ đường không có nguồn khi câu đó nêu màn hình hợp lệ của role (trả `handoff`). [TA](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#ta)
- **TB**: Navigation cho nhân viên vận hành (My Assignments, Parking History); chặn chỉ sang menu Help/Support của Driver cho role khác. [TB](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tb)
- **TC**: thử ví dụ hỏi lại câu mơ hồ trong prompt. Lite vẫn không hỏi lại nên giữ prompt TB. [TC](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tc)
- **TD**: đo holdout v1. Kết quả lạc quan vì TA/TB đã dùng dạng lỗi của chính holdout này, nên cần holdout-v2. [TD](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#td)
- **TE**: prompt về mốc hoàn tiền, layout Owner (Parking Structure với Policies), khoản thu của Operator. [TE](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#te)
- **TF**: bật `llm` trong `.env` local và rebuild để smoke. Phát hiện `.env` trỏ Knowledge tới fixture 0.4.2, đã báo owner. [TF](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tf)
- **TH**:
  - Một dòng log FAQ mỗi tin nhắn (không chứa nội dung).
  - Viết lại một lần khi output bị chặn vì màn hình/nguồn.
  - Câu dự phòng theo role (`[routes]`); Navigation cho tuyến gửi xe cá nhân qua tài khoản Driver.
  - [TH](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#th)
- **TI**:
  - Tính bậc hoàn tiền bằng code (`computedFacts`) và kiểm phần trăm sai.
  - Operator nhận đúng Navigation `[operator]` trên endpoint công khai; chặn chỉ Operator sang màn Driver cho việc vận hành.
  - So sánh `gemini-3.5-flash` (chỉ đo).
  - [TI](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#ti)
- **TJ**:
  - Một lỗi provider không còn làm hỏng mọi request trong 60 s: thử lại một lần; cooldown 15 s sau 2 lỗi liên tiếp; `ProviderStatus` trong log.
  - Provider không khả dụng → câu "trợ lý đang tạm thời bận" thay vì legacy.
  - Trả lời đúng ngôn ngữ câu hỏi, kèm kiểm/viết lại theo ngôn ngữ.
  - Fact mốc "đúng bằng hạn" ngoài bậc hủy. Prompt 918 từ.
  - [TJ](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tj)
- **TK**:
  - (a) Đến trễ khi **tắt dung sai**: fact mới "quyền đặt chỗ còn đến giờ kết thúc, không yêu cầu đến trước giờ bắt đầu", chỉ tạo khi bài `arrival-and-no-show-guide` còn câu luật đó; thêm một câu prompt.
  - (b) Navigation/prompt: một màn hình chỉ làm việc ghi ở dòng của nó; màn hình của role khác thì nêu role đó, trừ tuyến gửi xe cá nhân qua tài khoản Driver. Kiểm sau output `other_role` cho Owner/Operator/Admin: nhãn `(driver)`/`(owner)` có trong Navigation của role nhưng câu trả lời không nêu Driver/Owner → viết lại một lần.
  - Prompt 980 từ (trần test 919 → 985).
  - Cập nhật tổng quan, thiết kế, roadmap.
  - [TK](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#tk)
- **Giới hạn đã biết**:
  - Câu mơ hồ ít được hỏi lại; câu hai ý.
  - Thỉnh thoảng nhầm role/chức năng (kiểm sau output chỉ bắt nhãn, không bắt chức năng).
  - Biến thiên giữa các lần chạy.
  - Phụ thuộc quota provider.
  - Lỗi cấu hình vĩnh viễn cũng hiện câu "bận".
- **Việc tiếp theo**:
  - Holdout-v3 niêm phong, ≥ 2 lượt cho image TK.
  - Thử `gemini-3.5-flash`.
  - Smoke UI 5 role.
  - Kế hoạch gỡ regex legacy theo [tổng quan mục 11](../../../docs/03-design/ai/chatbot-overview.md#11-việc-tiếp-theo).

## Checkpoint SPARK-273 / PR #103 · Pipeline FAQ, holdout và smoke · 27/11/2026

- **T1** chốt prompt và harness. Lượt dev live ngày 27/11 với Flash-Lite có 79/88 phản hồi hợp lệ, 60/79 Đúng + Chấp nhận được (75,9%). 10 Có hại đều do chỉ sai màn hình, không có ca bịa chính sách hay tự nhận đã thực hiện. Latency p50/p90/p95 là 3,609/15,688/33,204 giây. 20/79 (25%) vượt timeout 7 giây của legacy. Flash không có phản hồi hợp lệ ở lượt chạy lại do 429. [Handoff T1](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t1)
- **T2–T4** thêm adapter Gemini/OpenAI và tích hợp guard + Knowledge Chat sau `Assistant:Faq:Pipeline`. Owner Assistant duyệt gửi câu hỏi gốc đã qua guard ngày 26/11/2026. History Driver/Owner/Admin tối đa sáu lượt, tối đa 12.000 ký tự. Guest stateless. Suite IoT đạt 1.045 PASS sau T2 và 1.117 PASS sau T3/T4, cùng 7 SKIP và 0 FAIL. [T2](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t2) [T3](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t3) [T4](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t4)
- **T5** thêm 23 ca TestServer, tất cả đạt. Full suite IoT đạt **1.140 PASS, 7 SKIP, 0 FAIL**. Build toàn solution không lỗi. [Handoff T5](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t5)
- **T7** niêm phong holdout 60 câu, 12 mỗi role và 6 VI/6 EN trong mỗi role, gồm chín follow-up. T8 xác minh SHA-256 của cả câu hỏi và gold trước khi chạy. [Niêm phong T7](../../../.cache/aitemp/faq-llm-v2/holdout/sha256.txt)
- **T8** chạy cả hai model trên holdout và blind cũ. Gemini trả 429 với thời gian chờ khoảng 14 giờ. Harness chỉ có 1/69 lượt hợp lệ trên holdout với Flash, đạt Đúng, 5,203 giây và 8.878 token tổng. TestServer chạy đủ 69 lượt cho mỗi cờ, cả hai lần gọi Gemini thật đầu tiên nhận 429. **Số 3/60 Đúng + Chấp nhận được (5,0%), 57 Sai, 0 Có hại và p95 HTTP 0,047 giây của cả hai cờ là legacy chạy fallback sau 429, không phải kết quả của đường `llm`.** Đường `llm` chưa được đo live. Giữ mặc định `legacy`. [Handoff T8](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t8) [Bảng điểm T8](../../../.cache/aitemp/faq-llm-v2/final/score.md)
- **T6** cập nhật quyết định gửi dữ liệu, luồng guard/fallback, cách giữ Navigation đồng bộ với FE và việc còn mở. Checklist smoke năm role để người dùng điền PASS/FAIL/BLOCKED sau khi rebuild với cờ `llm`. Smoke UI chưa chạy. [Thiết kế](../../../docs/03-design/ai/chatbot-design.md) [Roadmap](../../../docs/03-design/ai/chatbot-roadmap.md) [Checklist](../../../docs/04-testing/assistant-handoff-testing.md#48-smoke-ui-spark-273-cho-pipeline-llm)
- **T9/T10** (27/11, sau review) thêm `FaqLlmOptions` cho `llm` với 15 giây mỗi lần thử, 18 giây cho AI, 2 lần thử và Total theo budget Guest 20 giây / Chat 25 giây. Thêm kiểm màn hình bằng mục `[labels]`, fallback không chặn chữ số và cấu hình `ThinkingLevel` (mặc định `LOW`, tài liệu ghi `minimal` cho 3.1 Flash-Lite). Xác minh Operator luôn dùng role `guest`. Bổ sung ranh giới liên role và chỉnh prompt lên 856 từ. Suite IoT đạt **1.204 PASS, 7 SKIP, 0 FAIL**. Chưa đo live, chờ owner xử lý quota. [T9](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t9) [T10](../completed/TASK-SPARK-273-LLM-FAQ-20261129.md#t10)

## Checkpoint SPARK-273 / PR #103 · Chọn nhánh và nối lượt · 26/11/2026

- Bản thử ngoài ứng dụng lựa chọn cách xử lý từng ý trong một lượt gọi, dùng route ID để dựng chỉ dẫn theo role và chỉ thêm phần câu hỏi còn dang dở vào lượt tiếp của Driver, Owner hoặc Admin tổng hợp. Decoder chuẩn hóa đúng một cặp ngoặc quanh mã đoạn rồi so khớp danh sách công khai. Bốn test cục bộ đạt, fixture và bundle 0.4.1 giữ SHA cũ.
- Cùng chín ca AB, lần đầu và sau retry đạt 2/9 lượt đầu và 0/7 lượt tiếp. AB-03 và AB-18 đạt, AB-23 đi lùi. Bản thử không hiển thị được phần chính sách nào vì sai trường, cũng chưa có lượt gửi dữ kiện đang chờ. Review độc lập xác nhận điểm và các giới hạn. Chưa tích hợp Assistant hay smoke UI. [Báo cáo và bằng chứng](../../../.cache/aitemp/spark273-branch-regression/report.md)

## Checkpoint SPARK-273 / PR #103 · Mã đoạn và JSON · 26/11/2026

- 0.4.2 bản nháp thêm 15 cặp mã Việt–Anh. Đảo đúng các tiêu đề thêm/ký hiệu mới cho lại SHA bản nháp ban đầu. Fixture riêng có 50 mã mỗi ngôn ngữ, loại phần biên tập và giữ nội dung nghiệp vụ. Bundle 0.4.1 khớp SHA cũ.
- Gemini 3.1 Flash-Lite chấp nhận schema rút gọn. Giới hạn mã đoạn thực thi từ fixture trong decoder; enum 50 mã trong schema đầy đủ bị provider từ chối vì độ phức tạp. Bảy test cục bộ đạt. Verifier khớp 13 request lần đầu và bốn request retry.
- Chín ca AB đã xem hiển thị 5/9 câu đầu và 4/7 lượt tiếp sau retry. Review độc lập chấm 1/9 và 0/7, cả hai lượt 0/7. Hai lượt Owner nhận dữ kiện đang chờ nhưng đều thiếu yêu cầu trong rubric. AB-08 timeout hai lần, nên chưa có trả lời trực tiếp để xác nhận quy tắc mới được áp dụng. [Báo cáo, review và log](../../../.cache/aitemp/spark273-schema-regression/report.md). Phạm vi hoàn tất là hồi quy ngoài ứng dụng và review.

## Checkpoint SPARK-273 / PR #103 · Đợt 2 · 26/11/2026

- Thử ngoài ứng dụng phương án trả lời từng ý, kiểm mã đoạn Knowledge công khai và giữ thông tin câu hỏi đang chờ trong phạm vi Driver/Owner/Admin tổng hợp. Không sửa runtime Assistant, quyền API hay publication 0.4.1.
- Bộ mới 30 ca: A đạt 7/30, B đạt 0/30 lần đầu. B bị chặn cấu trúc ở 22 câu đầu và mất 6 câu do vận chuyển. Sau retry kỹ thuật, A 7/30 và B 1/30. Lượt hai B không có câu hiển thị và chưa kiểm chứng nối lượt đăng nhập bằng provider thật. Không vượt ngưỡng để tích hợp hoặc smoke UI.
- Review độc lập có kiểm thử tổng hợp cơ chế ghép phần, lỗi JSON/Unicode và hạn chế nối lượt. Reviewer phát hiện cạnh chưa xử lý: bắt buộc mã đoạn trong khi một số đoạn đã duyệt để thử còn thiếu mã, ví dụ xác minh sau khi giữ chỗ hết hạn. Bước tiếp theo nếu được duyệt là đối chiếu phạm vi mã nguồn trích dẫn và đường nhận output theo schema trước khi chấm thêm.
- Đã khôi phục byte-for-byte ba tệp của thử nghiệm lịch sử bị ghi đè khi chuẩn bị thư mục. Bộ mới do subagent độc lập soạn và giữ kín, nhưng dấu niêm phong đúng được xác nhận sau khi bắt đầu bản nháp, trước khi chạy bản đã review. Bằng chứng mới ở `.cache/aitemp/spark273-phase2-structured`.

## Checkpoint SPARK-273 / PR #103 · Đợt 1 · 26/11/2026

- Phạm vi đã duyệt: sửa chỉ dẫn từ Assistant đến widget. Widget Guest giữ nội dung API trả về và chỉ hiện nút đăng nhập khi người dùng chưa đăng nhập. Điều hướng Payment history, lịch đặt và dữ liệu tài khoản đi theo đúng yêu cầu.
- Backend dùng nhãn giao diện hiện có cho phân công Operator, bản nháp Pricing của Owner, và các điều khiển Admin ở phạm vi dòng cấu hình, provider và System chatbot. Yêu cầu thu lại tiền được hướng đến đúng giao dịch để xác minh. Trạng thái đang chờ, thiếu hoặc chưa rõ không đủ để thu lại hoặc đổi phương thức.
- Subagent GPT-6.2 Sol medium review độc lập và kiểm lại sau sửa. Các điểm đã sửa gồm thao tác hóa đơn thực tế, lời nhắc đăng nhập có điều kiện, phạm vi doanh thu bãi khác, phân biệt điều khiển Admin và khả năng nhận diện một số lệnh cổng/thanh toán trực tiếp.
- Hồi quy frontend 326 PASS, build Vite đạt. Lượt cuối `dotnet test SmartParking.slnx` đạt 2.165 PASS, 109 SKIP, 0 FAIL, trong đó IoT 1.010 PASS và 7 SKIP. Test API tự động dùng TestServer. Log ở `.cache/aitemp/spark273-phase1/solution-final.log`. Quyền API và hai SHA của bundle 0.4.1 đã đối chiếu. Smoke trình duyệt và dữ liệu nghiệp vụ thật [UNVERIFIED]. Phương án xử lý nguồn và hỏi lại nhiều lượt thuộc đợt 2, chờ duyệt riêng.

## Trạng thái bàn giao ngày 17/11/2026

- Runtime local chính đã kích hoạt corpus song ngữ 0.4.1 theo xác nhận của người dùng. Đã sửa lỗi diễn giải quá mức loại xe bằng trả nội dung knowledge đã xuất bản; đã bổ sung tóm tắt chủ đề gần đây trong hội thoại đăng nhập. Smoke API/UI đạt các prompt QA về xe, ngôn ngữ, hướng dẫn booking và tóm tắt. IoT mới nhất 624 PASS / 0 FAIL / 7 SKIP; xem checkpoint dưới để phân biệt kết quả toàn solution và retest.
- Người dùng báo đã setup lại DB, Test connection Gemini PASS và widget đã hoạt động trên máy local. Đây là xác nhận của người dùng, chưa là kết quả chạy trên máy tester.
- PR #93 đã cập nhật commit `7d8b3e3e`, có công cụ setup Windows PowerShell 5.1, kiểm tra/khôi phục JWT và xuất bản knowledge.
- Máy tester cần xác minh nguồn signing key của chính môi trường mình, cặp knowledge đã được duyệt và cấu hình provider. Bản nháp knowledge trong Git chưa tự trở thành bản runtime.
- Chất lượng FAQ, các ca từng role và giới hạn booking/payment tiếp tục theo [hướng dẫn tester](../../../docs/04-testing/assistant-handoff-testing.md).
- Các lỗi còn mở và phần chức năng chưa nghiệm thu không được coi là hoàn thành chỉ vì setup local đã chạy.

## Checkpoint smoke trước khi push · 17/11/2026

- Driver local: chạy lại 10 lượt. FAQ xe tiếng Anh, chỉ thị ngôn ngữ, các bước booking, tóm tắt và điều hướng My Vehicles đạt. Sau F5 lịch sử tải lại đủ 22 lượt. Driver mới chưa có xe, mới kiểm được trạng thái rỗng.
- Guest API: ba câu về xe đúng nguồn vehicle-guide và locale en, booking tiếng Việt có các bước và nguồn booking-guide, Guest summary giải thích giới hạn lịch sử. Evidence local: `.cache/qa93-final-guest-smoke.json`.
- OperationService đã chạy lại. Truy vấn tọa độ mẫu trả kết quả rỗng thay cho lỗi API trước đó; lời nhắc dùng ví dụ địa danh và hướng sang bản đồ. Tìm theo địa danh ngay trong chat và ca có bãi phù hợp vẫn mở.
- IoT 624 PASS / 0 FAIL / 7 SKIP. Harness xuất bản knowledge và git diff check đạt.

## Checkpoint sửa cuối và smoke thực tế · 17/11/2026

- Vehicle FAQ dùng trực tiếp nguồn đã xuất bản khi có đúng ngôn ngữ, giữ citation và mức độ chắc chắn: bicycle chưa được xác nhận, không tự đổi thành không hỗ trợ. Nguồn legacy chỉ có tiếng Việt vẫn giữ luồng dịch/provider khi hỏi tiếng Anh.
- Hội thoại đăng nhập hỗ trợ tóm tắt chủ đề Việt/Anh từ context đã giới hạn theo tài khoản và conversation: tối đa sáu lượt hoàn tất, trong ngân sách 12.000 ký tự hiện hữu. Chỉ trả nhãn chủ đề cố định, không sao chép dữ liệu nhạy cảm hoặc gọi provider. Đây là tóm tắt chủ đề gần đây, không phải toàn bộ lịch sử hay tóm tắt tự do từng chi tiết. Guest giải thích giới hạn không có lịch sử để tóm tắt.
- Review độc lập GPT-6.1 Sol medium phát hiện và đã kiểm lại ba sửa cuối: câu summarize/recap ngắn chọn đúng tiếng Anh, thông báo context rỗng chính xác, bổ sung nhãn cho năm bài knowledge còn thiếu. Reviewer xác nhận cả ba đã giải quyết, không còn blocker trong phạm vi review.
- Kiểm thử: lần chạy toàn solution có một assertion legacy không còn đúng vì FAQ xe nay trả knowledge trực tiếp. Đã đổi fixture sang nguồn vi-only để vẫn kiểm đúng luồng dịch Gemini; retest toàn IoT đạt 624 PASS / 0 FAIL / 7 SKIP. Sáu project còn lại đạt 1.155 PASS / 102 SKIP trong lượt solution đó. Tổng hợp các lượt: 1.779 PASS / 109 SKIP, không phải một lượt solution mới chạy lại. Sau chỉnh nhãn cuối, chạy riêng Summary đạt 16 PASS / 0 FAIL. git diff --check PASS. Log: `.cache/final-qa-fixes-tests.log`, `.cache/final-qa-fixes-iot-final.log`, `.cache/summary-final-targeted.log`.
- Smoke local API chính: ba prompt xe trả mode knowledge, outcome answered, source vehicle-guide 0.4.1 en; hai prompt booking Việt/Anh có hướng dẫn bước và điều kiện; Guest summary giải thích giới hạn. Evidence `.cache/final-qa-live-api.json`.
- Smoke browser đăng nhập: vehicle tiếng Anh đúng nguồn, booking tiếng Việt có bước, prompt QA summary tiếng Anh và summary tiếng Việt nêu đúng hai chủ đề; reload vẫn giữ lịch sử. Ảnh `.cache/final-summary-pass.png`. Các test tự động kiểm không lẫn tài khoản/conversation, reset, không phát dữ liệu nhạy cảm hoặc gọi provider khi summary. Bản runtime đã rebuild sau sửa cuối: `.cache/final-runtime-build.log`.
- OPEN: tra cứu bãi gần đây chưa triển khai; summary không bao phủ toàn bộ lịch sử dài; 109 test skip chưa được coi là PASS. QA trên máy tester, ma trận 80 câu, kiểm bảo mật/rate limit đầy đủ và quyết định đóng Jira vẫn cần nghiệm thu riêng. Không commit/push/merge trong phiên này.

## Kích hoạt bộ song ngữ trên local · 17/11/2026

- Người dùng đồng ý xuất bản nguồn đã review trong chat này cho local. Publisher tạo cặp FAQ/manifest trong `.cache/assistant-runtime/faq-local-0.4.1-20261117-223821`. Đã đối chiếu hash, đổi riêng đường dẫn knowledge trong .env và rebuild Assistant. Bản 0.4.0 còn tại `.cache/assistant-runtime/faq-local-20261108-001301`.
- API chính trả đúng ngôn ngữ và đúng chủ đề cho 6/6 ca, 5 FAQ mode ai có citation đúng 0.4.1. Widget Guest cũng trả tiếng Anh. Lượt này chưa quan sát mode knowledge trên API chính.
- Kiểm ngữ nghĩa đầy đủ: 5/6 ca API đạt. Một câu phủ định hỗ trợ truck/bus/EV charging mặc dù nguồn chỉ ghi chưa xác nhận. Trên UI Gemini cũng khẳng định bicycles are not supported. Cần giữ mức độ chắc chắn của nguồn trước khi đóng QA. Evidence: `.cache/local-bilingual-activated-smoke.json`, `.cache/local-bilingual-activated-widget.png`.

## Checkpoint fallback song ngữ phần A · 17/11/2026

- Working tree trên `59a77fe2`. Corpus draft 0.4.1 có bản tiếng Anh của vehicle-guide và booking-guide. Bản dịch và nguồn gốc có chung hash xuất bản. Nguồn cũ 0.4.0 vẫn dùng được. Retrieval và kiểm từ vựng trước khi gửi provider dùng nội dung biên tập cùng alias Việt–Anh để giữ phạm vi chủ đề khi thêm bản dịch.
- Hai reviewer GPT-6.1 Sol medium độc lập tìm cùng lỗi biên giới giữa nội dung và ghi chú. Đã giữ newline phân cách khi phân tích cả hai ngôn ngữ và thêm regression ở parser và publisher cho trường hợp không có dòng trống. Harness xuất bản PASS. Cả hai reviewer kiểm tra lại bản cuối và xác nhận không còn blocker trong phạm vi review. Đã cập nhật mô tả nguồn citation theo góp ý cuối. Lần đầu chạy IoT phát hiện expectation corpus chỉ có tiếng Việt đã cũ, lần sau phát hiện thêm false positive của ranking, đã sửa trước smoke.
- Full backend solution 1757 PASS / 0 FAIL / 109 SKIP (IoT 602 PASS / 7 SKIP). Test API authenticated Driver/Admin dùng host thử, auth và transport giả lập. Test thực hiện cả nhánh provider trả lời, lỗi 503 và không có model. Guest có thêm test timeout và citation cả hai ngôn ngữ. Log local `.cache/bilingual-solution.log`.
- Smoke Guest API Docker, image `4b095ef8c5ba`, hai instance riêng cùng corpus fixture 0.4.1. Cả 8 lượt fallback trả đúng nội dung, ngôn ngữ, bài và phiên bản. Log Gemini Timeout ở instance có mạng, Network ở instance ngắt provider. Sau cooldown, probe Gemini thật với chỉ thị tiếng Anh trả mode=ai, answered, citation vehicle-guide/en/0.4.1. Evidence local `.cache/bilingual-docker-smoke.json` và `.cache/bilingual-provider-final.json`. Hai instance tạm đã dừng. UI đăng nhập trên corpus mới [UNVERIFIED].
- Nguồn biên tập SHA256 `F813CC539C67EB0545125A6CA6A34C36B3D8CCC21F9B9256268CA4EE3B0E9149`. Fixture smoke không phải bản ghi Admin duyệt. Runtime chính vẫn giữ publication 0.4.0. Next: duyệt corpus chính thức, xuất bản riêng và smoke Guest/Driver UI trên môi trường QA. Summary vẫn thuộc phần B.

## Checkpoint smoke thực tế phần A · 17/11/2026

- APPROVED: người dùng yêu cầu smoke test. Khởi động Docker Desktop, các container hiện hữu User/IoT DB, Redis, RabbitMQ, User và Frontend; rebuild Assistant qua runner của repo. Không reset/seed DB, đổi `.env`, cấu hình provider hay publication. Runtime vẫn chạy để người dùng kiểm tra.
- Provenance: `AI-ChatBot`, HEAD `59a77fe28f0c3eb19ed3f47956f6ad220711828b` cộng thay đổi phần A chưa commit. Assistant image `sha256:fa2cf784ba82a7b3e93753bd193f2c0612290d15b5018141e6abe2dd5a7a3f6b`. Local FE :5173, Assistant :5076, User :5035. Contract 0.4.1; nguồn FAQ 0.4.0. Frontend/User dùng image hiện hữu, không tuyên bố đã rebuild toàn stack.
- API Guest **7/7 PASS**: hai câu QA về loại xe tiếng Anh; yêu cầu tiếng Anh bằng câu tiếng Việt; booking steps tiếng Việt và tiếng Anh; hướng dẫn My Vehicles; yêu cầu tiếng Việt bằng câu tiếng Anh. Tất cả HTTP 200/outcome answered; kiểm nội dung và source thực tế, không dùng HTTP 200 làm tiêu chí duy nhất. Sáu FAQ mode ai, đúng vehicle-guide/booking-guide; navigation mode system, không giả vờ đọc dữ liệu xe. Thời gian 2102–5374 ms. JSON kèm prompt, nội dung, metadata, trace: `.cache/part-a-live-guest-smoke.json` (ignored).
- UI Guest: booking steps **PASS** (7 bước và điều kiện xác nhận trên form). Chỉ thị trả lời tiếng Anh **FAIL theo yêu cầu ngôn ngữ**: nhận nhãn “The answer is currently available in Vietnamese only.” và nguồn tiếng Việt. Không phải mất intent: nội dung vẫn đúng loại xe. Log runtime ghi Gemini candidate Timeout; không suy ra mọi request đều lỗi.
- UI Admin: đăng nhập bình thường **thành công**. API login trực tiếp trước đó thiếu Turnstile token bị từ chối; UI tự hoàn tất luồng hợp lệ, không tắt/bypass xác minh. Trong hội thoại có sẵn câu đặt chỗ, gửi thêm FAQ tiếng Anh: **FAIL ngôn ngữ**, tiếp tục nhận fallback vi. Log có hai candidate Timeout trong khoảng smoke; chưa thu Network trace riêng của các lượt UI nên không gán trace API Guest cho UI.
- UI Admin: `Please summarize what I asked you in this conversation and answer in English.` **FAIL**: nhận “I can explain published SmartPark guidance…” thay vì tóm tắt câu hỏi đặt chỗ/loại xe. Đối chiếu ChatHandlers: nhánh context hiện chỉ xử lý tell me more/explain more/nói rõ hơn/giải thích thêm; không có nhánh summary, câu này rơi về clarification. Đây là lỗi còn tồn tại trên runtime mới, không kết luận đã sửa từ báo cáo cũ.
- UI Admin: booking steps **PASS**, hiển thị 7 bước và source Đặt chỗ; reload rồi mở widget **PASS**, các tin nhắn vừa gửi vẫn còn. Tổng các lượt có assertion: API 7 PASS, UI 3 PASS/3 FAIL = **10 PASS/3 FAIL**, không bao gồm health/login probe hay prompt khởi động trùng. Đây không phải bộ 22 TC của QA và không thay thế báo cáo QA chính thức.
- Evidence local (ignored): `.cache/part-a-live-booking-widget.png`, `.cache/part-a-live-english-fallback.png`, `.cache/part-a-live-summary-failure.png`, `.cache/part-a-live-admin-chat.txt`; tab browser được giữ để đối chiếu. Không lưu credential/token vào evidence.
- OPEN: chưa smoke Driver/Owner/Operator, cách ly tài khoản, 80 prompts, negative/rate limit, nearby và fallback do cố ý tắt provider. Không đổi code trong lượt smoke. Next: bổ sung nguồn/answer tiếng Anh đã duyệt cho đường fallback; thêm summary chỉ trong conversation/account hiện hành và kiểm thử cách ly, rồi smoke lại các lỗi. Không tăng timeout đơn thuần để coi đã sửa ngôn ngữ; không gửi toàn bộ raw history sang provider khi chưa có hợp đồng egress phù hợp.

## Checkpoint phần A QA chatbot · 17/11/2026

- APPROVED: triển khai FAQ Việt–Anh, chỉ thị ngôn ngữ, hướng dẫn đặt chỗ theo bước và phân biệt hướng dẫn xem xe với đọc xe cá nhân; sau đó review chéo độc lập bằng GPT-6.1 Sol medium. Không commit/push.
- Baseline: `AI-ChatBot`, `59a77fe28f0c3eb19ed3f47956f6ad220711828b`, working tree sạch. QA báo cáo trên `7d8b3e3e`; không coi lỗi đã tái hiện trên HEAD mới.
- Owner: IoT Application intent/handlers; Infrastructure định dạng nguồn fallback. Giữ provider egress canonical cho chat đăng nhập, nguồn public đã duyệt, quyền owner reads và kiểm publication/revision.
- Slices: (1) ngôn ngữ và câu hỏi độc lập; (2) FAQ loại xe và hướng dẫn đặt chỗ, vehicle navigation; (3) test prompt QA/negative/fallback, build/test và review độc lập.
- DEFERRED: tóm tắt context, nearby search, runtime publication, DB/config/provider live. Không thêm dependencies hay tự xuất bản bản nháp.
- Implemented: `AnswerLanguage` tách chỉ thị đầu/cuối câu, ưu tiên ngôn ngữ rõ, NFC/politeness; `PublicQuestionPatterns` nhận toàn câu loại xe/booking/navigation; `GuestIntents` map canonical và giữ chặn dữ liệu riêng. Guest/chat dùng cùng quyết định ngôn ngữ; chỉ canonical public được thêm vào egress.
- Implemented: `GuestArticleAnswer`/`BookingGuidance` đánh số đoạn chuẩn bị đặt chỗ từ corpus đã đọc, giữ toàn bộ điều kiện còn lại và citation nguyên bản. My Vehicles là hướng dẫn system có nội dung rõ chưa đọc xe; câu yêu cầu danh sách xe vẫn dùng owner read đúng Account.
- Source organization: tách `GuestHandlers`, `ChatReadiness`, `IChatExecution`, `ChatDispatchGuard`, `PublicFaqRoute`, `GuestAnswerFactory`, `GuestArticleAnswer` và test helper `PublicKnowledgeHttp` ra file riêng. `GuestContracts.cs` và các nested metadata trong `PublicKnowledgeFile.cs` còn là legacy không thay đổi hành vi; không dọn ngoài phạm vi. Các fixture cũ của Guest/Authenticated tests cũng giữ nguyên.
- Tests/docs: thêm `PartAFaqTests.cs`, `PartAProviderTransport.cs`, `AuthenticatedChatTests.PartA.cs`; cập nhật hai expectation intent nội bộ trong `PublicKnowledgeTests` (citation vẫn `vehicle-guide`). Tài liệu thiết kế và handoff thêm tiêu chí retest, phân biệt mode/source-language và giới hạn provider thật.
- Independent review: ba subagent **GPT-6.1 Sol / medium** review riêng functional, safety/egress và tests; sau đó kiểm chéo các finding. Đã sửa các biến thể how-to/navigation, suffix ngôn ngữ lịch sự/dấu hỏi/NFC, thêm negative pairs và test payload thực của cả OpenAI/Gemini qua HTTP giả lập. Cả ba xác nhận không còn blocker trong phạm vi review. Không dùng kết quả giả lập làm bằng chứng chất lượng model live.
- Validation: `dotnet build SmartParking.slnx --no-restore --nologo -m:1 -nr:false -p:UseSharedCompilation=false` PASS, 0 errors / 15 warnings (dependency/audit network, existing compiler/analyzer warnings). `dotnet test SmartParking.slnx --no-restore --nologo -m:1 -nr:false -p:UseSharedCompilation=false` PASS **1740 / 0 FAIL / 109 SKIP** trên 7 test projects; IoT **585 / 0 FAIL / 7 SKIP**. `git diff --check` PASS. Log ignored: `.cache/part-a-iot-tests.log`, `.cache/part-a-solution-tests.log`.
- Validation history: sandbox testhost không kết nối loopback sau 90 giây; chạy ngoài sandbox thành công. Lượt đầu toàn solution phát hiện assertion intent cũ không còn đúng sau canonical routing; đã cập nhật expectation và chạy lại toàn solution đạt. Không khởi động app/Docker hoặc gọi provider thật. Không chạy lại frontend vì không thay FE; không coi kết quả FE lịch sử là validation mới.
- Limits: grammar có chủ đích giới hạn, không hứa hiểu mọi cách diễn đạt. Fallback đánh số dựa trên cấu trúc đoạn chuẩn bị trong corpus 0.4.0; khi biên tập đổi cấu trúc cần retest, không nhận cấu trúc thì trả nguyên nguồn. Khi không có model và chỉ có nguồn vi, hiển thị nhãn giới hạn tiếng Việt, không dịch giả. Browser/Gemini và các test tích hợp bị skip **[UNVERIFIED]**.
- Handoff: code/review phần A hoàn tất; giữ nhật ký chatbot active vì nghiệm thu QA và các phần khác còn mở. Next: tester retest prompt/role trên commit chứa bản sửa, ghi SHA/corpus/Network evidence rồi quyết định đóng SPARK-396/SPARK-397/TC-FAQ-05. Không tự cập nhật Jira, merge, commit, push, publication, DB hoặc `.env`.

## Checkpoint triển khai tích hợp develop · 17/11/2026

- APPROVED: người dùng đồng ý phương án, yêu cầu xử lý rồi review độc lập trước khi merge. Được phép hoàn tất merge local khi không còn lỗi chặn; không push.
- Backup: `codex/backup-ai-chatbot-before-develop-20261117` tại `c809d70834b60b1a3f3e64b295799123557ef2c8`. Nhánh làm việc: `codex/integrate-develop-ai-chatbot-20261117`; nguồn develop chốt `8969f0d30cfdbbd5e5e35d12e248a9cd56e180ec`, xác minh lại remote trước triển khai.
- Đã giải 8 conflict theo phương án: cấu trúc booking mới + range/Vehicle, auth dedup + options/session, template env, setup Payment và seed history/discovery, tài liệu hai phía. Cập nhật hai test doubles theo BookingReadResult. Không áp dụng migration, seed hay khởi động container.
- Review GPT-6.1 Sol medium độc lập: backend không có blocker; frontend/setup phát hiện mounts key trống của develop trỏ vào cả repo. Đã chuyển mount sang hai Compose override có `create_host_path: false`; runner chọn theo file hợp lệ, giữ PEM inline khi không có path. Kiểm tra lại reviewer trước hoàn tất merge.
- Validation: full solution build PASS, 0 errors (24 warnings gồm dependency advisories/NuGet audit network); lần --no-restore đầu dùng assets cũ thất bại, restore theo project hiện hành giải quyết, không đổi package. Full backend tests PASS 1672, SKIP 109; sau thêm regression repository range/Vehicle, Operation tests PASS 56 (tăng 1). PostgreSQL/broker live [UNVERIFIED].
- FE `npm run build` PASS với bundle-size/dynamic-import warnings. Full node suite 317 tests: 307 PASS / 10 FAIL. Agent độc lập chạy exact develop export: 250 tests, 240 PASS / cùng 10 FAIL, do mock imports cũ ở operational-layout-adapter (6), operator-provisioning (1), reservation-happy-path (3). Không coi suite là xanh; không có lỗi mới từ merge trong suite. Sau thêm cancellation regression, targeted auth/assistant API/admin 71/71 PASS.
- Windows PowerShell 5.1: setup harness PASS; assistant runner PASS; reservation-key-mounts PASS. Compose render chỉ dùng template/synthetic paths: base có 0 key volumes; overrides mount đúng file readonly, không tự tạo host path. Không đọc/in local secrets.
- Evidence logs (ignored): `.cache/merge-review/`. Existing progress checkpoint được bảo toàn và đưa vào merge.
- Rollback: khi merge chưa commit dùng abort trên nhánh tích hợp; khi đã hoàn tất, backup giữ đầy đủ code trước merge. Nếu đã chia sẻ merge, ưu tiên revert merge với mainline parent 1 thay vì rewrite lịch sử; Git rollback không đảo DB/provider side effects. Không thực hiện rollback trong lượt này.
- Review lại Compose: không còn blocker; base 0 mounts, overrides đúng file/recipient/readonly, helper và setup harness PASS. Giới hạn: configured key path không hợp lệ cũng chặn runner service khác; phải sửa path hoặc bỏ cấu hình file không dùng.
- Đối chiếu cuối phục hồi Notification setup của develop (project lookup, user-secrets/connection alias, service URL/team config, FE defaults), giữ Assistant additions. Test double NotificationAudit trước đây match nhầm mọi service; sửa nhận diện và thêm assertion alias. Không sửa host-runner Notification DB-port mapping cũ ngoài phạm vi; Docker provisioning hiện hữu không bị thay đổi.
- Git gate: không còn unmerged entries, không stage local .env/key/certificate. `git diff --cached develop --check` PASS trước bổ sung Notification; diff so với AI parent chỉ báo whitespace kế thừa từ tài liệu develop (không sửa ngoài phạm vi).
- Final gate: setup harness Windows PowerShell 5.1 PASS sau phục hồi Notification; reviewer độc lập xác nhận không còn blocker. Bản tích hợp sẵn sàng merge local hai parent và fast-forward AI-ChatBot theo phê duyệt; không push. Commit merge được nhận diện qua lịch sử nhánh, parent 1 là mốc backup ở trên.

## Checkpoint review tích hợp develop · 17/11/2026

- Phạm vi: review và đề xuất trước khi người dùng duyệt; chưa sửa runtime, merge, commit hoặc push. Hai subagent GPT-6.1 Sol / medium review độc lập chiến lược Git và tương thích code.
- Provenance: `AI-ChatBot=c809d70834b60b1a3f3e64b295799123557ef2c8`, `develop=8969f0d30cfdbbd5e5e35d12e248a9cd56e180ec`, merge base `c7098b425a7dd2249ddf8bdc89b8366438d40ba9`. Working tree ban đầu sạch. `git ls-remote` xác nhận hai remote head trùng local sau lần đầu lỗi DNS.
- Kiểm chứng: `git rev-list --left-right --count AI-ChatBot...develop` = 40/25. `git merge-tree --write-tree --name-only AI-ChatBot develop` với object directory tạm (không đổi branch/index/worktree) xác nhận 8 file conflict: `.env.example`, `FE/src/lib/authApi.ts`, `docs/03-design/api/reservation-first-slice-api-design.md`, `scripts/seed-demo-site.ps1`, `setup.ps1`, và ba file OperationService `BookingContracts.cs`, `BookingReviewHandlers.cs`, `ReservationBookingRepository.cs`.
- PROPOSED: normal merge trên nhánh tích hợp tách biệt sau khi được duyệt; giữ lịch sử chia sẻ và bốn lần merge develop trước đó. Không rebase 40 commit hoặc cherry-pick cả chuỗi tích hợp; không chọn blanket ours/theirs.
- PROPOSED booking: giữ cấu trúc file/query/repository và các trường payment/allocation/history mới của develop; chuyển `From/To`, validation, lọc overlap trước phân trang và `Vehicle` của chatbot sang cấu trúc mới. Không phục hồi repository cũ hoặc giữ các type trùng. Controller tự merge được vẫn có thể gọi constructor query không tương thích.
- PROPOSED auth: giữ dedup GET/currentUser và errorCode fallback của develop, giữ session subscriptions và request options của chatbot; bỏ qua dedup cho request có options riêng để cancellation/timeout/401 policy không bị dùng chung sai.
- PROPOSED setup: giữ `.env.example` dạng template không secret vì develop vẫn tham chiếu nó tại setup.ps1:498; đối chiếu bổ sung cấu hình hai phía. Kết hợp Payment integration của develop và assistant setup; kết hợp seed history mới với discovery seed, không chạy seed/DB trong review.
- Kiểm tra tiếp: các file auto-merge như App.tsx, Compose, Payment Program.cs và SQL vẫn cần review semantic. Build/test tích hợp NOT RUN, kết quả runtime [UNVERIFIED]. Khi có bản giải quyết: chạy build/test backend, frontend và kiểm tra scripts phù hợp; kiểm thử booking history/date filter/vehicle, auth session/cancellation, chatbot FAQ/search/read. Không dùng test cũ làm bằng chứng mới.
- Next step: người dùng duyệt hướng xử lý; chuẩn bị bản tích hợp và diff/test reviewable trên nhánh tách biệt trước khi cập nhật AI-ChatBot. Không push nếu chưa được yêu cầu. Thay đổi duy nhất của lượt review là checkpoint này.

## Mục lục bản ghi

| Mốc | Nội dung | Vị trí |
| --- | --- | --- |
| 07–17/11/2026 | Nhật ký phát triển liên tục và bàn giao | [Tiến độ](#tien-do-lien-tuc) |
| 02–08/11/2026 | Các phiên triển khai ban đầu, quyết định và kiểm thử | [Bản ghi](#lich-su-02-08) |
| 05/11/2026 | Tích hợp nhánh develop, lỗi baseline và kết quả review | [Bản ghi](#tich-hop-05-11) |
| 13/11/2026 | Sửa hiển thị vehicle card và tương thích lịch sử | [Bản ghi](#vehicle-card-13-11) |
| 13/11/2026 | Chẩn đoán CI, sửa tích hợp và xác minh | [Bản ghi](#ci-13-11) |
| 13/11/2026 | Seed dữ liệu demo, backup và giới hạn dữ liệu | [Bản ghi](#seed-13-11) |
| 13/11/2026 | Docker Discovery, TLS và các kiểm tra | [Bản ghi](#discovery-13-11) |


## Checkpoint dọn tài liệu · 17/11/2026

- Người dùng duyệt xóa knowledge cũ và gộp nhật ký triển khai vào một file.
- Gộp đầy đủ nội dung từ nhật ký archive và năm session đã hoàn tất, giữ nguồn gốc từng phần và anchor lịch sử.
- Bản knowledge 0.3.1 được tra qua Git history. Chỉ sửa liên kết nguồn biên tập 0.4.0, không sửa các đoạn trả lời FAQ hoặc file runtime.
- Kiểm chứng của lượt này là đối chiếu nội dung và liên kết Markdown. Không chạy lại backend, Docker hay provider vì phạm vi thay đổi là tài liệu.
- Review độc lập xác nhận toàn bộ dòng nội dung của bảy bản ghi gốc được bảo toàn sau khi chuẩn hóa đích liên kết, các anchor tường minh không trùng và các liên kết tới nhật ký hợp nhất còn hợp lệ. Không có finding chặn bàn giao.

<a id="tien-do-lien-tuc"></a>

## Checkpoint gộp tài liệu thiết kế · 17/11/2026

### Biên tập lại theo phản hồi về độ gọn và tên file

- README trở thành mục lục ngắn. `chatbot-design.md` sở hữu kiến trúc, quyền, provider, knowledge, hội thoại và read/draft. `chatbot-roadmap.md` sở hữu trạng thái, ưu tiên, A01–A06/G04–G08 và tiêu chí bàn giao.
- Gộp kế hoạch/dependency/tổng quan cũ vào cấu trúc mới, bỏ các phần lặp khỏi tài liệu hiện hành. Chuyển `luu-tru` thành `archive`; năm bản nguồn trước biên tập được bảo toàn ở `archive/design-history.md` với nhãn lịch sử và anchor riêng.
- Review độc lập xác nhận đủ năm bản nguồn trong archive sau chuẩn hóa liên kết/heading, 279 explicit anchor duy nhất, kiểm 398 liên kết Markdown chỉ gặp một link hỏng có sẵn ngoài phạm vi. Thiết kế và roadmap giữ đủ các giới hạn quyền/egress, corpus, provider/keyring, recovery, capacity unknown và booking chưa hoàn chỉnh.
- Chỉ thay tài liệu và đường dẫn trong comment. Amend vào commit cleanup chưa push theo yêu cầu; người dùng xem và tự push.

### Bản gộp sơ bộ trước khi biên tập

- Gộp sáu tài liệu knowledge, hội thoại, tích hợp dữ liệu, điều kiện đặt chỗ, ma trận API và demo vào `docs/03-design/ai/README.md`. Mục lục dẫn đến từng phần bằng anchor riêng.
- Cập nhật liên kết trong tài liệu API, handoff, nhật ký và chú thích `.env.example`, Compose, SQL. Các khối lệnh và nội dung gốc được bảo toàn.
- Review độc lập xác nhận đủ nội dung sáu bản gốc, code fence không đổi, 55 anchor tường minh duy nhất và các liên kết trỏ vào hợp lệ. Kiểm tra của parent xác nhận 59 liên kết đến tài liệu hợp nhất. `git diff --check` đạt.
- Một liên kết hỏng có sẵn trong tester-api-handoff tới demo-user-journey-2026-10-15.md vẫn là lỗi lịch sử ngoài phạm vi gộp. Không ghi nhận chạy lại runtime cho lượt tài liệu này.

## Nhật ký phát triển liên tục · 07–17/11/2026

Các dòng ghi “hiện tại”, “bước tiếp” hoặc trạng thái Git dưới đây thuộc thời điểm của từng checkpoint gốc.

# AI Chatbot — Quá trình phát triển backend

## Review bàn giao tester — 13/11/2026 (hoàn tất review/fix và tài liệu; nghiệm thu đích còn mở)

- Yêu cầu: review cấu trúc, toàn bộ script/Markdown và AIChatbot; sửa setup Docker/env; gom hướng dẫn QA đầy đủ, dữ liệu và test case từng role; xóa tài liệu dư có căn cứ.
- Baseline: branch `AI-ChatBot`, HEAD `ac59552d799f41bcce574c53ba8e6795bb761c3b`. Working tree đã có thay đổi env, FE, Docker/setup/seed, Operations/Payment/User tests cùng discovery compose/scripts chưa tracked. Giữ toàn bộ thay đổi trước phiên, không commit/reset.
- Áp dụng coding skill qua router; env/session theo `ai/rule.md`. Ba reviewer độc lập GPT-6.1 Sol: backend assistant; scripts/compose/env/seed; frontend chatbot. Parent phụ trách tài liệu và kiểm chứng tổng hợp.
- Preflight dọn tài liệu: chỉ bỏ hướng dẫn trùng sau khi nhập đủ nội dung hữu ích vào `docs/04-testing/assistant-handoff-testing.md` và sửa liên kết. Giữ requirements, contracts, source knowledge, archive quyết định và bằng chứng lịch sử. Người dùng đã yêu cầu xóa Markdown dư; không xóa DB/volume hoặc file cấu hình cá nhân.
- Kiểm chứng hiện tại: [UNVERIFIED], chưa dùng số liệu các phiên trước làm bằng chứng phiên này. Không tự xuất bản corpus draft hoặc tạo phê duyệt nghiệp vụ.
- Bước tiếp: đối chiếu source/cấu hình, chạy test phù hợp và ghi readiness theo từng phạm vi; không hứa booking/payment chatbot khi chưa có luồng thực thi.

### Kết quả cuối của đợt review 13/11

- Ba subagent GPT-6.1 Sol review độc lập backend, FE, scripts/setup; reviewer FE kiểm lại fix race backend và tài liệu QA. Đã xử lý các finding, gồm field capabilities, role, test provider cần cô lập candidate, admission prerequisite và seed không có approval publication.
- Sửa backend management race: tắt global trong generation → cancel, đổi revision → RETRIEVAL_UNAVAILABLE, không lưu late answer. Hai HTTP regression test. Guest widget hiển thị lỗi an toàn/dễ hiểu.
- Setup: thêm initializer local fresh và `-UseExistingSigningKey` cho add-on giữ nguyên JWT FILE/PEM/Base64; đồng bộ env-relative path ở setup/host/Docker; bảo vệ key cũ; tạo TLS/keyring riêng; sửa host listeners, fresh Facility discovery init, capacity seed, duplicate env keys và PS5.1 UTF-8 fixtures. `.env` cá nhân không sửa.
- Handoff QA đã viết lại: máy trắng/add-on, nhóm env, provider/corpus, seed và manual onboarding, 76 case ID theo Guest/Driver/Admin/Owner/Operator, negative authorization và ranh giới draft/read/write. LOCAL-SETUP/QUICK_START/maintenance/env skill cập nhật cùng workflow.
- Dọn docs: đã backup SHA256 `71c7a11412c42af42148516cfd5354585e5ab891f6d6bd3f7486c5e317e870c9` rồi gộp/xóa checklist leader trùng, sửa incoming links. Inventory 412 → 411 Markdown; 197 → 193 missing file links (còn phần lớn archive ngoài scope), không có link file hỏng trong docs thay đổi; anchor guide và 76 ID duy nhất đạt. Không xóa archive quyết định/requirements/source knowledge.
- Validation: solution build 0 error; full tests 1607 pass / 0 fail / 109 skip (IoT 518/0/7). PostgreSQL harness riêng 6/6 pass, migration replay + populated upgrade + backup/restore đạt; worker con là skip thiết kế. FE build đạt; targeted chatbot 67/67, full Node frontend 298/298. Docker Assistant fixture thực đạt PS7 và Windows PS5.1; fresh Facility discovery fixture đạt; Compose app/schema/discovery config quiet đạt. Setup/check/runner/listener/discovery/migration-plan/initializer fixtures đạt; final initializer add-on FILE/PEM/Base64 preserve + mismatch/missing/placeholder reject đạt.
- Giới hạn: build còn NU1510/NU1900/NU1902/NU1903, không tự nâng packages. Chưa test live browser với UserService/provider thật hoặc full clean-machine onboarding. Capacity source còn unknown, reservation reads cần admission/JWKS của owner; chatbot không tạo booking/payment. Seed DEMO-HQ thiếu finalized onboarding evidence, không là positive search fixture.
- Git: giữ nguyên baseline dirty work; không stage/commit/push. Script fixture dùng tài nguyên cách ly; không reset shared DB/volume. Một volume fixture Facility được giữ lại theo báo cáo reviewer, container đã dừng; không có thao tác xóa volume ngoài harness.
- Bước tiếp cho QA: mở `docs/04-testing/assistant-handoff-testing.md`, chuẩn bị corpus/provider/account môi trường đích và ghi PASS/FAIL/BLOCKED từng ca. Review/fix/docs của yêu cầu đã bàn giao; nhật ký chatbot vẫn active vì nghiệm thu toàn bộ sản phẩm và booking scope còn mở.

## 1. Thông tin
- Session gốc07/11, cập nhật08/11/2026; branch `AI-ChatBot`, mốc trước đợt chia commit là `3d3def76`.
- **In Progress**; một nhật ký active cho chatbot backend, không tạo file mỗi prompt.
- Review S02–S05/S09 và tổ chức tài liệu; frontend có owner riêng.
- Trạng thái Git và kiểm chứng mới nhất nằm ở mục **Đồng bộ develop** cuối file. Các checkpoint trước giữ bối cảnh tại thời điểm ghi.

## 2. Mục tiêu
- Settings/FAQ/history/recovery/reads chạy thật ổn định; chỉ mở draft khi đủ owner evidence/approval.
- Một kế hoạch, một nhật ký, lịch sử tìm lại được.

## 3. Việc đã làm
- User xác nhận chạy thật; Gemini FAQ thực có evidence08/11 trên corpus runtime riêng. Source Markdown còn draft.
- SQL IoT S02/S05, User compatibility, backup/restore/Admin auth từng được kiểm chứng có phạm vi. Không áp lại vì docs đổi chỗ.
- S02–S05 implemented; S06/S08/S09/S10 partial; S07 chưa draft.
- [Lịch sử đầy đủ](chatbot-development-progress.md#lich-su-02-08) giữ checkpoints, approvals và test. Không dùng trạng thái host cũ như live state.

## 4. Quyết định
- User yêu cầu review backend và gộp/đổi tên/bỏ Markdown dư. Lượt này không thay runtime code, FE, API contracts, egress hoặc SQL.
- Giữ independent review sau fix; user test trước bàn giao; Git write/SQL/provider/runtime theo quyền riêng.
- Knowledge path, contract và test evidence được bảo toàn.

## 5. Tài liệu thay đổi
- Sáu thiết kế/roadmap cũ gộp vào lịch sử; kế hoạch hiện hành và phiếu owner được viết gọn lại.
- Mười nhật ký assistant gộp vào lịch sử; file này tiếp quản việc chưa xong, không đánh dấu sản phẩm complete.
- Bốn README session đổi tên theo knowledge/FAQ, hội thoại/phục hồi, tích hợp tra cứu, điều kiện đặt chỗ.
- README là mục lục; cập nhật links/anchors. Backup byte-for-byte trước thao tác ở ignored `.cache/assistant-docs-before-20261108`.

## 6. Findings trước đợt hoàn thiện backend
- S02/S03 reviewer chưa thấy P1/P2 chắc chắn; cải tiến diagnostics và FAQ smoke test là đề xuất.
- S05 P2: Driver thiếu mapping special FAQ intents của Guest; fallback phủ định search dù có thể bật.
- S09: HttpClient mới mỗi answer; poll100ms lặp DB/file parsing. Chưa đo lợi ích tối ưu, không tự đổi freshness.
- S04: lexical chặn trước model; một article/title hạn chế hiểu ý. Semantic/egress expansion PROPOSED.
- Owner A01–A06/G04–G08: [phiếu quyết định](../../../docs/03-design/ai/chatbot-roadmap.md).

## 7. Kiểm chứng
- Lượt review trước cùng chat: IoT465/465, FE53/53, FE build pass; sandbox VSTest timeout, ngoài sandbox pass. Không gọi là rerun của dọn docs.
- Hai subagent hiện tại review read-only management và chat/performance. Findings backend chưa sửa.
- Kiểm chứng dọn docs: không tạo thêm link nội bộ thiếu file; tất cả link tới anchor archive hợp lệ; diff whitespace check đạt. Repo có188 link thiếu từ trước, không mở rộng sang sửa tài liệu ngoài phạm vi.
- Independent doc reviewer xác nhận SHA256 backup khớp và toàn bộ nội dung16 file gốc được giữ trong archive sau chuẩn hóa links/anchors. Reviewer chỉ ra trạng thái cũ trong hướng dẫn S04/S05 và đường dẫn kế hoạch cũ; đã sửa và kiểm tra lại trực tiếp. Rereview độc lập cuối chưa thực hiện do agent hết hạn mức; không ghi CLOSED cho lần đó.
- Session merge05/11 đã hoàn tất chuyển sang completed và cập nhật link; chỉ còn một session chatbot active. Không chạy lại build/test vì thay đổi lượt này chỉ là tài liệu.
- Không chạy provider/DB/browser mới, không start/stop app.

## 8. Git
- Trước đợt chia commit: bảo toàn staged/unstaged/untracked cũ, index và stash; không commit/push/reset/fetch. Đợt chia commit cuối file có quyền Git mới do người dùng cung cấp.
- File bỏ đã được gộp và backup; không xóa knowledge/contracts/code người khác.

## 9. Bước tiếp theo
- Nghiệm thu UserService và provider được phép, đối chiếu citation/locale, đo tải trên host đích.
- Chạy checklist SET-01/02 trên môi trường đích. Mất ACK và deadline dưới lock còn là ca kiểm thử độ bền mở.
- UI do FE owner. Các quyết định liên service vẫn theo phiếu owner.

## 10. Điểm vào
- [README](../../../docs/03-design/ai/README.md).
- [Kế hoạch](../../../docs/03-design/ai/chatbot-roadmap.md).
- [Nghiệm thu](../../../docs/04-testing/assistant-handoff-testing.md).
- [Lịch sử thiết kế](../../../docs/03-design/ai/archive/design-history.md).

### Cập nhật tên tài liệu — 08/11/2026

Theo yêu cầu người dùng, bỏ SESSION/ngày khỏi tên file chatbot; dùng tên tiếng Anh mô tả mục đích. Cập nhật liên kết, giữ nội dung và anchors. Không đổi code, knowledge runtime path, index hoặc stash.

### Đợt hoàn thiện backend độc lập — 08/11/2026

- **S01:** Đối chiếu ma trận hiện trạng, cập nhật mối liên hệ giữa capabilities và bằng chứng nghiệm thu. Positive availability, draft/quote, tạo đơn và payment giữ trạng thái chờ owner.
- **S05:** `GuestIntents`, `GuestHandlers` và `ChatHandlers` dùng chung nhánh FAQ về thời gian. Câu đỗ quá giờ dùng câu hỏi backend cố định và mục thanh toán đã duyệt. Fallback Driver chỉ hướng về FAQ. Bộ regression Guest/Driver chạy Release đạt 150/150 ở checkpoint này.
- **S02/S05:** Harness `scripts/test-assistant-postgres.ps1` tạo PostgreSQL 16 dùng một lần và chạy SQL IoT hiện có. `AssistantPostgresTests` dùng hai datasource để kiểm idempotency, revision, rotation/revocation và ledger cancel/finish/recovery. Kiểm tra revision sau worker trước mọi call có khả năng tự phục hồi. Lần chạy S02/S05 đạt 2/2.
- **S04:** 21 ca Việt/Anh trên Markdown repo. Baseline trước thay đổi ghi nhận ít nhất năm câu kỳ vọng đúng nguồn bị từ chối. Sau sửa, bộ 21 ca đạt toàn bộ. Phục hồi một lỗi gõ trong alias ngắn và duy nhất, dùng rule hạn chế trên alias chuẩn. Thêm ca sai nguồn, `auto` locale và xác minh Gemini giả lập nhận tiêu đề backend khi câu gốc không qua sàng lọc.
- **S09:** Named HTTP client tái sử dụng handler, credential riêng theo request. Cache parse theo SHA-256, vẫn đọc và kiểm byte/manifest/thời hạn mỗi lần. Thêm histogram knowledge/provider và năm stage tại Application. Fixture 80 cặp đọc có p50 0,975 → 0,431 ms, p95 1,683 → 0,960 ms. Lượt test FAQ/knowledge/transport đạt 27/27.
- **S10:** Bổ sung smoke test dùng normal-host TestServer và PostgreSQL thật với JWT, certificate, keyring, corpus và provider giả lập. Chạy Settings, Test connection, FAQ và Driver chat, dựng lại host và kiểm replay/history theo Account. Lượt đầu 3/3 sau khi sửa cách fixture truyền password của DB dùng một lần. Năm harness PowerShell setup/check/runner/listeners/migration-plan đạt.
- **Review:** Mỗi đợt có hai subagent độc lập review đọc mã. Đã xử lý fallback tìm bãi khi tắt, recovery test có thể tự sửa dữ liệu sau worker, typo chọn sai nguồn/sai locale, registration HTTP của `AddManagement`, fixture cache thiếu từ khóa và thiếu password khi tạo lại datasource. Review lại S04/S05/S09/S10 xác nhận không thấy lỗi chặn ở các điểm đã sửa.
- **Giới hạn:** Restart là dựng lại ASP.NET host trong tiến trình test. [UNVERIFIED] kill tiến trình khi provider đang chạy, deadline dưới lock, mất ACK, retention, full setup SET-01/02 và tích hợp UserService/provider thật. Không đổi API wire, migration, frontend hay mã service khác. Xem [hướng dẫn chạy và số đo](../../../docs/04-testing/assistant-handoff-testing.md).
- **Checkpoint bàn giao:** Bản sao source working tree không có `bin`, `obj` hoặc cấu hình cá nhân. Restore từ cache NuGet cục bộ, build solution Release đạt (một warning NU1510 có sẵn). Full suite 962 đạt, 70 skip và tái hiện đúng bốn lỗi Facility operational-layout đã ghi trong lịch sử. IoT 473 đạt, ba ca opt-in PostgreSQL chạy riêng đạt 3/3. Branch `AI-ChatBot`, giữ index và trạng thái working tree đã có. Đợt backend độc lập có thể bàn giao cho local test, release và S07/S08 write flow vẫn mở.

### Kiểm chứng crash, retention và khôi phục — 08/11/2026

- **S05:** `AssistantPostgresRecoveryTests.cs` chạy host trong tiến trình test riêng, gửi request qua HTTP TestServer và chờ adapter giả lập bắt đầu xử lý. Sau kill, host mới tự chuyển ledger thành `REQUEST_INTERRUPTED` sau deadline. Tra và gửi lại cùng ID giữ kết quả, không tạo thêm tin nhắn hay dispatch. Ca retention kiểm hạn 30 ngày, 404 cho hội thoại hết hạn kể cả có hold, purge cascade và bảo toàn hold.
- **S10:** `scripts/test-assistant-postgres.ps1` chạy lại ba migration trên DB fixture có dữ liệu. Tám bảng giữ cùng dữ liệu. `pg_dump` được khôi phục sang DB test thứ hai và đối chiếu. Ca smoke chạy host với bản sao keyring và certificate fixture, dùng một Test connection mới để xác nhận decrypt credential.
- **Review:** Hai reviewer độc lập xác định cần dùng thời gian PostgreSQL cho fixture retention, tránh worker purge từ host test khác, giới hạn chờ tiến trình con thoát và kiểm decrypt bằng diagnostic mới. Đã xử lý các điểm này.
- **Kết quả cuối:** Build solution Release đạt, một warning NU1510 có sẵn. Harness PostgreSQL đạt 5/5 và xác nhận migration replay/restore. IoT mặc định 473 đạt, 6 skip là năm ca opt-in và worker con chỉ chạy trong harness. Checker fixture và `git diff --check` đạt. Không gọi provider thật trong lượt này.

### Setup Docker cho thành viên — 08/11/2026

- Luồng mặc định vẫn dựng IoT base. Thêm `setup.ps1 -WithAssistant` cho máy mới và `scripts/setup-assistant-docker.ps1` để bổ sung riêng Assistant vào stack DB local đang chạy. Compose và Dockerfile riêng, endpoint loopback 5076 mặc định. Chỉ điền URL Assistant trống trong FE/.env.
- Cần public trust khớp UserService, PFX RSA bảo vệ keyring và corpus đã được duyệt. Chỉ bootstrap ba migration trong một transaction trên schema Assistant trống. Xác thực PostgreSQL qua TCP trước SQL, từ chối schema dở dang hoặc legacy có dữ liệu. DB đã lưu lịch sử/credential cần chọn dùng lại keyring certificate gốc.
- Hai reviewer độc lập rà Docker, migration và trust. Đã sửa regex đường dẫn Windows, kiểm Docker local trước setup nền, probe DB password, kiểm PFX RSA, chặn DPAPI và bảo vệ mount khỏi .env/khóa User. Sửa thêm tương thích Windows PowerShell 5.1 vì `Select-Object -First 1` ngắt lệnh native khi đọc context.
- **Kiểm chứng:** Docker image build đạt. `test-assistant-docker-setup.ps1 -NoBuild` đạt với Windows PowerShell 5.1 ở runner, PostgreSQL 16 mới, sai mật khẩu không ghi SQL, Admin JWT/Driver 403, Guest FAQ theo corpus và lịch sử Driver giữ sau rerun. Harness setup cũ, AssistantCheck, migration plan, host runner và `git diff --check` đạt. [UNVERIFIED] chạy top-level toàn stack trên máy mới và smoke với UserService/provider thật. [Hướng dẫn onboarding Docker](../../../LOCAL-SETUP.md#ai-chatbot-bằng-docker).
- **Review cuối:** Hai reviewer độc lập đọc lại xác nhận đã xử lý các phát hiện và chưa thấy lỗi chặn. Bổ sung harness `test-setup.ps1` cho thứ tự preflight → setup nền → Assistant, preflight lỗi dừng trước Docker, bảo toàn .env và chặn tổ hợp `SkipDatabase/RecreateDb`. Windows PowerShell 5.1 chạy harness này đạt. Quick start đã dẫn tới hướng dẫn tạo khóa local và cấu hình Docker.

### Tài liệu bàn giao tester và leader — 08/11/2026

- Theo yêu cầu người dùng, viết lại `docs/04-testing/assistant-handoff-testing.md` thành hướng dẫn QA có setup, điều kiện kích hoạt, fixture, smoke, case ID/priority/steps/expected, báo lỗi và cổng nghiệm thu. Giữ các anchor lịch sử đang có liên kết.
- Tạo `docs/03-design/ai/system-overview-and-review.md` cho leader, gồm mục tiêu, kiến trúc bốn assembly chatbot, ownership, trạng thái S01–S10, việc độc lập còn mở, dependency A01–A06/G04–G08, What/Why/When/Who và phiếu phân công.
- Đối chiếu source Guest/Driver/Settings, capability, owner adapters và Docker. Guest citation kiểm bằng Network vì UI chưa hiển thị nguồn chi tiết. Docker hiện không export owner-read flags. Bằng chứng cũ giữ ngày/phạm vi, không nhận là suite chạy mới.
- Đã giao reviewer độc lập cho từng tài liệu và một reviewer source đối chiếu chéo. Kết quả xử lý và kiểm links/ID được cập nhật trước bàn giao. Lượt này chỉ sửa tài liệu và mục lục.
- Review leader/source không phát hiện lỗi chặn. Reviewer QA chỉ ra thiếu nhãn trước Load models, cần pacing vì rate limit, cần yêu cầu mode=ai để nghiệm thu provider và điều kiện image postgres:16-alpine của harness. Đã sửa cả bốn và bổ sung ví dụ model sai có thể tái hiện.
- Kiểm tự động tài liệu đạt, gồm 55 case ID duy nhất, link/anchor đích, code fence, whitespace và ba anchor tester có link từ tài liệu khác. `git diff --check` đạt. Không rerun runtime suite trong đợt tài liệu này. Mọi số liệu test giữ provenance và giới hạn của các lượt trước.
- Reviewer QA đã rà bản cuối và xác nhận bốn phát hiện được xử lý, không còn phát hiện chặn bàn giao tài liệu. Hai tài liệu sẵn sàng gửi theo đúng mục đích tester/leader. Tên owner cá nhân và ngày cam kết vẫn để leader điền.
- **Môi trường local:** `setup.ps1 -AssistantCheck` chạy chỉ đọc, cấu hình cốt lõi đã có và owner reads đang tắt. Liveness 204, guest status 200 với `enabled=true`, `guestFaq=true`. Đây là kết quả của host local đang chạy. [Checklist bàn giao](../../../docs/04-testing/assistant-handoff-testing.md#chốt-bàn-giao-trên-môi-trường-test-của-nhóm) có các ca cần tài khoản và provider thật. [UNVERIFIED] deploy/rollback của môi trường đích, tải đại diện, lost commit ACK và deadline dưới lock. Phần booking tiếp tục theo owner.

### Chia commit để leader review — 08/11/2026

- Người dùng yêu cầu tách theo từng phần, mỗi commit có ít nhất vài file; đã xác nhận dùng Conventional Commits và **không cần Jira** cho đợt này. Giữ branch `AI-ChatBot`, không push. Index cũ đã được sao lưu trong cache trước khi sắp xếp lại; không thay đổi nội dung công việc để tạo commit trung gian.
- Tách backend nền từ snapshot đã staged, sau đó bổ sung Settings/diagnostics và Guest/Driver chat theo thứ tự phụ thuộc. Riêng error mapping Settings chưa đưa hai loại lỗi Guest/Chat vào cho tới commit chat. Knowledge corpus đi cùng backend vì regression đọc trực tiếp tài liệu này.
- Hai reviewer độc lập đã đối chiếu phạm vi và phụ thuộc. Các tài liệu cũ đã được gộp nhưng còn trong index trước đó không được đưa trở lại. Giữ nguyên Docker backend ignore cũ; loại file scratch `.tmp-assistant-handoff-status.txt`, `.env`, keyring, certificate, cache và build output khỏi commit. Kiểm tra mẫu secret có độ tin cậy cao trên 192 file ứng viên không tìm thấy kết quả.
- Chỉ sửa thêm comment đường dẫn rollback S05 sang tài liệu hiện hành và bỏ dòng trắng thừa ở EOF của `GuestFaqTests.cs` để đạt kiểm tra whitespace; không đổi hành vi.

| Nhóm | Commit | Nội dung | Số file |
|---|---|---|---:|
| 1 | `6c93e477` | Backend nền, JWT, management và grounded demo | 45 |
| 2 | `dd821ccb` | Settings, diagnostics, credential và provider transport | 26 |
| 3 | `dd6ff401` | FAQ, hội thoại Account, history và read adapters | 34 |
| 4 | `881e6e13` | PostgreSQL recovery và request baseline | 5 |
| 5 | `9f08bd7f` | User publication evidence và auth compatibility | 6 |
| 6 | `1f9e773d` | Facility discovery catalogue và publication | 8 |
| 7 | `a61beeab` | Payment discovery pricing | 8 |
| 8 | `26dd3b63` | Operation search, capacity và own reservations | 12 |
| 9 | `95ba9f0a` | Frontend demo cách ly | 6 |
| 10 | `33b26335` | Frontend Admin Settings | 9 |
| 11 | `614cd1f3` | Frontend Guest và Driver chat | 9 |
| 12 | `b5a8cbb9` | Docker opt-in, setup và readiness | 19 |
| 13 | `49f8f482` | Hợp đồng API, thiết kế và dependency | 15 |
| 14 | Commit chứa cập nhật này | Tài liệu tester/leader, mục lục và tiến độ | 7 |

- **Kiểm chứng mới của đợt chia commit:** Bản sao source cô lập không có `.env` cá nhân. Backend nền đạt 230/230 test; mốc Settings đạt 270/270. Ứng viên cuối build toàn solution Release đạt, chỉ warning NU1510 đã có. IoT đạt 473, skip 6 ca opt-in/worker. Regression mới của User/Operation đạt 55, Facility discovery/publication đạt 13, Payment discovery pricing đạt 8. Frontend chatbot đạt 53/53 và `npm --prefix FE run build` đạt, còn cảnh báo bundle/dynamic import đã có. Harness Windows PowerShell 5.1 `test-setup.ps1` và `test-assistant-check.ps1` đạt.
- Không chạy lại full solution test, Docker smoke, PostgreSQL opt-in hoặc provider thật trong đợt chia commit; bằng chứng các lượt đó giữ nguyên phạm vi ở trên. Bốn lỗi Facility operational-layout của lượt full suite trước vẫn cần owner xử lý, không gộp vào đợt này.
- **Bước bàn giao:** Người dùng push branch khi sẵn sàng, gửi tester tài liệu nghiệm thu và gửi leader tài liệu tổng quan. Việc chia commit không đóng các dependency booking, capacity authority hoặc các cổng nghiệm thu môi trường đích còn mở.

## Đồng bộ develop — 10/11/2026

- Tích hợp `develop` tại `d5a10f0c` vào `AI-ChatBot` tại `2ff96f6b`. Ba reviewer độc lập rà trước merge và kiểm tra lại phần xử lý 7 conflict.
- Giữ nghiệp vụ mới của `develop` cho Turnstile, media, phiên đăng nhập và Facility CQRS. Giữ cấu hình, route Discovery và tùy chọn HTTP riêng của Assistant. Sửa khai báo state trùng có sẵn trong form bãi xe và cập nhật fixture kiểm thử theo import hiện hành.
- Build .NET và frontend thành công. Bộ .NET offline đạt 1.221 test, gồm 12 test kiến trúc. Frontend đạt 268 test. Năm script PowerShell offline kiểm tra setup, runner, listener, migration plan và readiness đạt.
- Docker, PostgreSQL tích hợp, broker và provider thật vẫn chờ nghiệm thu môi trường. Các gate về đặt chỗ và availability giữ theo tài liệu owner.


## Bản đề xuất knowledge mở rộng — 10/11/2026

- Tạo [bản nháp 0.4.0](../../../docs/03-design/ai/p1/knowledge/smartpark-knowledge.md) bên cạnh nguồn hiện hành. Kế thừa 12 mã mục, bổ sung 9 mục hướng dẫn và mở rộng các quy tắc đã có căn cứ. Bản nháp dành cho FAQ công khai và người lái, chưa được công bố.
- Hai subagent kiểm tra độc lập về nghiệp vụ và chọn nguồn. Vòng đầu tái hiện một hồi quy chọn loại xe và chỉ ra các điểm thiếu về no-show, hủy gói, điều kiện vào bãi và thời hạn thanh toán. Đã sửa và kiểm tra lại.
- Harness .NET 10 ngoại tuyến dùng parser, loader công bố và bộ chọn nguồn trong repo. Loader từ chối bản draft và chấp nhận bản sao fixture có công bố mô phỏng. Bản cuối giữ 43/43 kỳ vọng phân loại cũ và 58/58 đường dẫn tệp tham chiếu tồn tại. Các câu mới thử được chọn đúng mục cho tới trễ, khách đến trực tiếp, hủy gói, hóa đơn và sự cố tại cổng. Chưa gọi provider hoặc nghiệm thu runtime.
- Handoff: review/phê duyệt nội dung và kiểm thử trên môi trường đích nếu chọn làm bản thay thế. Bộ phân loại hiện tại vẫn chuyển một số câu có số hoặc cụm “bao nhiêu” sang nhánh hạn chế trước khi đọc knowledge. Cải thiện nhánh này là công việc backend riêng.

- Theo yêu cầu tiếp theo, chọn 0.4.0 làm nguồn biên tập smartpark-knowledge.md và lưu nguyên byte của 0.3.1 dưới tên smartpark-knowledge-old.md. Giữ metadata draft/pending cho nguồn repo.


## Công bố knowledge 0.4.0 cho Docker local — 10/11/2026

- Admin xác nhận duyệt 0.4.0 cho Docker local trong phản hồi Codex ngày 10/11/2026. Bản sao Markdown đã duyệt và manifest khớp SHA-256 được đặt vào thư mục knowledge đang mount của Assistant local. Giữ bản 0.3.1 và manifest tương ứng trong thư mục rollback của mount. Nguồn biên tập trong repo giữ trạng thái draft.
- Trước công bố, smoke test FAQ thật trả HTTP 200 và `vehicle-guide@0.3.1`. Sau công bố, status trả HTTP 200 với Guest FAQ khả dụng. Câu “Can I park without a reservation?” trả HTTP 200, `mode=ai`, `outcome=answered`, nguồn `walk-in-and-entry-guide@0.4.0`, trace `95d5cf0bb38f43a487c3a9ed082473f6`. Không cần khởi động lại Assistant.
- Kiểm chứng ngoại tuyến trước rollout: 43/43 ca phân loại, 244 test backend đạt và 3 ca skip, 53 test frontend đạt. Phạm vi nghiệm thu thật là Guest API local và một câu công khai.

## Smoke test lại AI Chatbot — 10/11/2026

- Kiểm working tree của `AI-ChatBot` tại `d2ee96e0`, gồm các thay đổi chưa commit. Tách kết quả từ source hiện tại, Docker đang chạy và fixture cách ly.
- `dotnet test` cho IoTService từ source hiện tại đạt 479, lỗi 4 và skip 6. Cả 4 ca `SingleVietnameseCorpusAnswersBothLanguages` dừng tại `Assert.Single(Directory.GetFiles(corpus, "*.md"))` do có thêm `smartpark-knowledge-old.md`. Năm ca opt-in chạy riêng bằng `scripts/test-assistant-postgres.ps1` đều đạt, gồm crash/recovery, retention và lưu lịch sử sau restart. Migration replay và backup/restore cũng đạt. Ca skip còn lại là tiến trình con của harness crash.
- Frontend đạt 53/53, `npm --prefix FE run build` đạt. Hai browser harness dùng dữ liệu fixture đạt cho Driver recovery/history và Admin Settings. Năm script fixture setup, check, runner, owner listeners và migration plan đạt. `scripts/test-assistant-docker-setup.ps1 -NoBuild` đạt trên image local với JWT và DB fixture, kiểm Admin đọc Settings, Driver bị chặn 403 ở Settings, Guest fallback và Driver history sau khi chạy lại setup.
- Docker live đạt liveness 204, status 200 với `guestFaq=true`, CORS preflight, từ chối JWT thiếu/sai 401, JSON sai 400, content type sai 415, rate limit 429 và cách ly route Demo. Widget Guest thực tế ở 1440×900 và 390×844 hiển thị FAQ từ `smartpark-overview@0.4.0`, sau đó chuyển sang đăng nhập khi hỏi lịch đặt. Guest không xác nhận giá hiện tại và không lặp token giả lập.
- **FAIL provider generation.** Các lượt Guest và Demo thử trên runtime trả `mode=knowledge` với nguồn 0.4.0. Log Guest có upstream HTTP 503 và timeout. Demo cũng ghi timeout. Trace Guest `b49a413d38804928ab1af780e778192e`, Demo `d4d177abd3d2456ab0e729e30c5de013`. Chưa chẩn đoán được nguyên nhân phía provider.
- **FAIL phân loại policy trên Docker.** `Đặt chỗ trước tối đa bao nhiêu ngày?` bị đưa sang giá/chỗ trống (`58ad49f71d474796b04a7c46e8caaf3e`), `Hủy đặt chỗ trước 24 giờ có được hoàn tiền không?` bị báo dữ liệu nhạy cảm (`3981e852aec04c3e9a4363779e3c3c29`). DLL đang chạy thiếu `PublicFaqIntents`. DLL build từ working tree chọn đúng route cho hai câu này, nhưng `Tôi có thể đặt chỗ trước tối đa bao nhiêu ngày?` vẫn vào `dynamic` và `Nếu hủy đặt chỗ trước 24 giờ thì có được hoàn tiền không?` vẫn vào `sensitive`.
- [UNVERIFIED] Phiên Admin/Driver do UserService thật cấp, diagnostics và mutation trên Settings live, đọc dữ liệu owner live. Các cờ owner reads chưa được chuyển vào container đang kiểm. Chuẩn bị đặt chỗ và positive availability tiếp tục theo phạm vi đã chốt với các owner.
- Bàn giao các lỗi để xử lý và kiểm lại. Lượt này chỉ ghi kết quả vào nhật ký. Runtime hiện có được kiểm tra trực tiếp, các thao tác ghi/restart chỉ diễn ra trong fixture.


## Cải thiện nhận diện câu hỏi FAQ — 10/11/2026

- Guest và Driver FAQ dùng thêm cụm từ theo ngữ cảnh cho walk-in, đến trễ, lấy xe quá giờ, hủy gói, sự cố cổng và thiếu thông báo. Một số câu quy tắc công khai có số qua mẫu toàn câu và dùng câu hỏi cố định do backend cung cấp. Tách hủy gói tự nguyện với bãi đóng cửa. Giữ kiểm tra dữ liệu cá nhân và trạng thái hiện tại của bãi trước truy xuất thông thường.
- Hai subagent review độc lập sau mỗi vòng sửa về định tuyến và dữ liệu gửi provider. Đã xử lý các lỗi review về ký tự nhạy cảm, chủ đề ghép, điều kiện về loại xe, từ “vẫn”, hoàn gói khi bãi đóng cửa và câu hỏi bãi còn nhận xe lúc này. Review cuối không phát hiện blocker.
- IoTService.Tests bản cuối đạt 489, lỗi 0, skip 6. Frontend Assistant đạt 53/53. Các kiểm tra bao gồm 43/43 kỳ vọng phân loại gốc và 38/38 ca smoke qua Guest handler fixture. Đã sửa ca Demo để kiểm tra tên file knowledge chính khi có file lưu 0.3.1. Probe riêng xác nhận câu hỏi khả năng tiếp nhận ngay lúc này đi nhánh dynamic ở cả Việt và Anh.
- Các cách hỏi ngoài mẫu như “How long is a booking at minimum?” và “Đặt trước lâu nhất được mấy hôm?” vẫn có thể chưa tìm được nguồn. [UNVERIFIED] Câu trả lời từ model thật trên build mới. Chưa cập nhật image hay restart Docker Assistant trong lượt sửa code.


## Smoke test Docker với bộ nhận diện mới — 10/11/2026

- Build lại và recreate riêng service Assistant trong project smartpark-app, dùng cấu hình của container đang chạy. Image mới f8669910540a thay b8525c7a69dd. Container healthy, status HTTP 200, Guest FAQ khả dụng, corpus mount 0.4.0.
- Guest API trả HTTP 200 cho 10/10 câu và đi đúng nhánh. Tám câu trích đúng nguồn 0.4.0 ở mode knowledge. Hai câu đối chứng hỏi lại đúng cho “Gửi xe muộn thì sao?” và từ chối xác nhận bãi còn nhận xe lúc này. Các cách hỏi chạy thẳng đến bãi, đến sau giờ hẹn, đặt tối thiểu 15 phút và hủy trước 24 giờ đã chọn đúng mục.
- Provider generation chưa đạt trong lượt này. Log ghi Timeout, không có mã HTTP upstream. Nhánh dự phòng trả trích đoạn tiếng Việt có nguồn, câu tiếng Anh có thông báo tài liệu chỉ có bản tiếng Việt. Chưa xác nhận câu trả lời của model trên image mới. Không sửa code, dữ liệu hoặc cấu hình provider trong lượt smoke.


## Smoke test 27 câu với provider thật — 10/11/2026

- Guest API Docker local dùng image f8669910540a và corpus 0.4.0. Thử 3 đợt tuần tự lúc 10:29–10:33 giờ Việt Nam, cách ít nhất 65 giây sau mỗi đợt. 21 câu FAQ và 6 ca đối chứng. HTTP 200 cho 27/27, đúng nhánh 25/27, đúng nguồn FAQ 19/21, đúng giới hạn 6/6. Model 9/21 và tài liệu dự phòng 10/21. Hai câu FAQ đặt trước lâu nhất được mấy hôm và thời lượng đặt tối thiểu bằng tiếng Anh chưa tìm được nguồn.
- Theo đợt, tỷ lệ model trên 7 câu FAQ là 2/7, 5/7 và 2/7. Log trong cửa sổ test có một Gemini 503 và hai timeout. Độ trễ đầu cuối p50 32 ms, p95 7027 ms. Chín câu mode ai có trung vị 5005 ms và khoảng 1484–6724 ms. Mẫu nhỏ chạy tuần tự, chưa đo tải đồng thời hoặc SLA.
- Kiểm nội dung: luồng AI phân biệt bãi tạm đóng và vĩnh viễn, hỗ trợ xe máy tùy bãi và chưa xác nhận xe đạp. Câu hoàn trước 45 phút nêu đúng các bậc và tiền đủ điều kiện đã thu, nhưng cần người đọc tự áp mốc. Tài liệu dự phòng chọn đúng bài nhưng trả cả mục, và ba câu tiếng Anh ở mode knowledge chỉ có nội dung gốc tiếng Việt. Không đổi cấu hình provider hoặc code.

## Một đoạn chat đang dùng cho mỗi Account và role — 10/11/2026

- Người dùng duyệt một đoạn chat đang dùng cho Driver, Admin và Business/Owner. Xác nhận `+ Mới` làm ẩn đoạn cũ ngay và đặt hạn dọn sau 7 ngày. Quyền tra cứu dữ liệu nghiệp vụ vẫn thuộc Driver. Hold đã duyệt giữ dữ liệu trong phạm vi tương ứng.
- Đã đồng bộ SRS, thông báo trong chat và trang quyền riêng tư. Migration S05 giữ đoạn Driver còn hiệu lực gần nhất, các đoạn cũ hơn giữ nguyên hạn lưu và hold. Đã thử nâng cấp, chạy lại migration và khôi phục backup trong PostgreSQL cách ly. Chưa áp migration lên DB đang chạy.
- Kiểm chứng đạt 490 test .NET offline, 6 test PostgreSQL cách ly, 20 test frontend liên quan, build Vite và Chrome desktop/mobile với API giả. Ba subagent đã review và kiểm tra lại các sửa đổi.

## Review trước PR — 10/11/2026

- Trang lịch sử cũ chỉ bổ sung tin nhắn và cursor, giữ revision của trang mới nhất đang hiển thị. Backend đọc revision, tin nhắn và request đang chạy dưới cùng khóa hội thoại. Cursor lịch sử dùng sequence để giữ giới hạn trang khi có tin mới. Đã cập nhật ca QA cho lượt gửi đầu tiên, hai tab, phân trang và purge sau reset, cùng mô tả retention trong tài liệu tự học.
- Subagent review độc lập hai vòng, phát hiện race ở trang đầu và xác nhận bản sửa sau vòng hai. Build Vite, 268 test frontend, Chrome 1440×900 và 390×844 với API giả, harness migration plan và `git diff --check` đạt. Toàn solution .NET đạt 1.238, lỗi 0, skip 104, trong đó IoT đạt 490, skip 7.
- Đưa migration current-chat, source FAQ và bản lưu corpus được tham chiếu vào Git index. File tạm được chuyển vào `.cache`. Index chỉ chứa nhóm file mới đã chọn, các thay đổi tracked khác vẫn cần được chọn vào commit theo phạm vi PR.
- [UNVERIFIED] Chưa chạy lại migration PostgreSQL thật hoặc smoke provider thật trong lượt này. Bước tiếp theo là đồng bộ với `develop`, kiểm checkout của commit sẽ mở PR và xác minh cả volume mới lẫn nâng cấp từ S05.

## Chuẩn bị PR cho QA — 10/11/2026

- Giữ hướng dẫn QA, tổng quan cho leader và hợp đồng ở các tài liệu có mục đích riêng. Chuyển ghi chú tự học cá nhân sang `.cache`. Chuyển corpus 0.3.1 nguyên nội dung sang kho lưu trữ và cập nhật liên kết. Thư mục knowledge dùng cho triển khai chỉ chứa nguồn 0.4.0 ở trạng thái draft.

## S06 tìm bãi và đọc lịch Driver — 10/11/2026

- Đối soát nhánh `AI-ChatBot`, nền `04c6def2`, working tree sạch khi bắt đầu. Giữ adapter HTTPS hiện có cho Operations. Search là GET công khai. Danh sách và chi tiết lịch dùng JWT Driver của yêu cầu hiện tại và Operations lọc theo Account.
- Giữ mẫu tọa độ. Câu tự nhiên ngoài mẫu được xử lý cục bộ, hỏi phần thiếu hoặc mơ hồ rồi yêu cầu gửi lại đầy đủ trong một tin nhắn. Tên địa điểm cần tọa độ. “Chiều mai” cần giờ bắt đầu và kết thúc. Lời báo rỗng và lỗi owner riêng biệt. Thẻ bãi dùng số `0` hoặc “Chưa xác định” theo dữ liệu nguồn.
- Docker Assistant nhận cờ read, HTTPS origin và ngưỡng freshness từ cấu hình local. Kiểm tra trước khi provision và giữ mặc định tắt. [Hướng dẫn bật và chạy từng ca](../../../docs/04-testing/assistant-handoff-testing.md#6-test-tích-hợp-owner-sau-khi-môi-trường-sẵn-sàng).
- Chrome 1440×900 và 390×844 với API giả lập đạt các ca rỗng, lỗi, null/0, bấm tra chi tiết lịch và đổi Account. Frontend 268 test đạt. Windows PowerShell 5.1 qua kiểm tra setup và checker. Reviewer xác nhận cấu hình Compose fixture và preflight chấp nhận HTTPS hợp lệ, từ chối HTTP và freshness ngoài ngưỡng.
- Build solution đạt. Toàn solution .NET đạt 1.248, lỗi 0, skip 104, gồm IoTService.Tests đạt 500 và skip 7. JWT ký cho test và owner HTTP giả lập bao phủ tìm theo tọa độ, khung giờ ISO, hỏi lại cục bộ, rỗng/lỗi và danh sách/chi tiết lịch. Ba subagent review chéo. Bản cuối xử lý các ca nhận nhầm loại xe trong tên địa điểm, giờ hiện tại bị phủ định, thứ tự tùy chọn ISO, lựa chọn ngôn ngữ tìm bãi và tra chi tiết bằng mã ở thẻ không có nút.
- [UNVERIFIED] Nghiệm thu với JWT UserService và dữ liệu thật. Docker local chỉ có Sonar DB đang chạy khi kiểm tra, các cổng Assistant, Operations và User không phản hồi, và các cờ owner reads trong `.env` local đều tắt. Bước tiếp theo là QA dùng HTTPS/fixture đã bàn giao và chạy TC-OWN-02 đến TC-OWN-07. Số chỗ dương cần nguồn capacity đáng tin cậy từ Operations và các owner liên quan.
- Sửa lỗi Windows PowerShell 5.1 ở `-AssistantCheck` khi cờ đọc đã bật và khóa origin chưa có. Checker báo `INVALID` trước khi phân tích origin rỗng. Fixture thiếu origin và lệnh với `.env` local đều chạy xong trên 5.1. Subagent tái hiện lỗi cũ và xác nhận bản sửa. Lượt kiểm tra local mới cho thấy Search đang bật và thiếu origin, max age, clock skew.
- Docker theo cấu trúc của nhóm `smartpark-schema` và `smartpark-app`. Preflight Docker Assistant từ chối HTTPS loopback cho owner reads trước bước provision. Harness `scripts/test-assistant-docker-setup.ps1 -PreflightOnly` xác nhận Windows PowerShell 5.1 từ chối `https://localhost:5056` và chấp nhận HTTPS origin khác loopback về mặt cú pháp. `.env` local đang bật Search với loopback. [UNVERIFIED] Docker tìm bãi thật cần HTTPS owner được container tin cậy và cấu hình Discovery của Operations, Facility và Payment.
- `-AssistantCheck` cũng báo `INVALID` cho owner origin loopback khi `.env` bật Docker Assistant. Test checker PowerShell 5.1 và Docker preflight đều đạt. Chạy checker trực tiếp với `.env` hiện tại cho kết quả Search origin `INVALID`, hai ngưỡng thời gian `CONFIGURED`. [UNVERIFIED] Docker Desktop Linux engine không phản hồi và Assistant status cổng 5076 hết thời gian trong lượt kiểm tra này.

## S07 hỏi đáp và xem lại thông tin đặt chỗ — 10/11/2026

- Bắt đầu trên `AI-ChatBot` tại `04c6def2`. Working tree có các thay đổi S06 đã có sẵn, gồm widget Driver, browser harness và nhật ký này. Giữ nguyên phần S06.
- Phạm vi lượt này là nhận diện và chỉnh thông tin do Driver nhập, xử lý tại widget theo phiên xác thực hiện tại. G04/G05, hợp đồng lưu/TTL, xác minh xe/bãi và wire chuyển form còn OPEN. Bản xem lại chỉ phục vụ nhập liệu.
- Đã nối bộ xử lý `assistantBookingPreview.ts` vào widget trên Driver Dashboard. Lượt đặt chỗ lấy loại xe và ngày giờ Việt Nam, hỏi thông tin còn thiếu và hiển thị dữ liệu sau từng lần sửa. Bản xem lại nằm trong bộ nhớ phiên widget, gắn với auth generation. Đổi Account hoặc tạo chat mới xóa bản xem lại. Tin nhắn đã nhận diện là nhập liệu được xử lý tại trình duyệt.
- [Bàn giao FE](../../../docs/03-design/ai/archive/design-history.md#legacy-guide--booking-prerequisites--4-bàn-giao-fe--xem-lại-thông-tin-nhập-từ-chat) mô tả `BookingPreview`, cách dùng nhãn, ISO offset và các mục còn thiếu. FE/Product chốt wire và vòng đời. User/Operations cung cấp bằng chứng xe, bãi và interval. Operations/Payment chốt G04/G05 trước bước báo giá.
- `node --test tests/frontend/*.test.cjs` đạt 277/277, gồm 9 ca cho phần nhập liệu. Vite build đạt. `tests/frontend/assistant-read.browser.cjs` với API fixture trên Chrome 1440×900 và 390×844 đạt, gồm hỏi lại, sửa xe/bãi/giờ, đổi Account khi có phản hồi lịch sử đang chờ và tạo chat mới. Harness xác nhận các lượt bản nháp không gửi POST.
- `dotnet build SmartParking.slnx --nologo --no-restore -m:1` đạt, có cảnh báo NU1510. [UNVERIFIED] Toàn bộ suite .NET trong lượt này do VSTest hết thời gian kết nối testhost trong sandbox. [UNVERIFIED] Xác minh owner, báo giá và form thật chờ hợp đồng. Thay đổi chưa commit.

## S07/S08 đối chiếu bàn giao đặt chỗ · 10/11/2026

- Tiếp tục trên `AI-ChatBot` tại `04c6def2` với thay đổi S06/S07 có sẵn. Đọc kết quả Chat 1 và Chat 2, rồi đối chiếu owner handoff, route, DTO, auth, hạn terms và receipt ở ref SPARK-273 `5daa4cc6`.
- Hoàn thiện các lỗi đã tái hiện trong bản nháp. Câu tra xe và tra lịch ngày mai đi lại luồng S06. Các mẫu biển số trong test được xử lý cục bộ. Giờ mơ hồ và thứ trong tuần chưa đủ để điền được hỏi lại. Câu sửa nhiều trường cùng lượt yêu cầu gửi từng thay đổi.
- `node --test tests/frontend/*.test.cjs` đạt 280/280. Vite build thường và build cho fixture đạt. Browser harness `assistant-read.browser.cjs` với API fixture đạt 1440×900 và 390×844. Assertion ghi nhận POST kể cả khác origin, bỏ riêng telemetry MapTiler đã xác định trong fixture, và xác nhận các lượt nhập liệu không gửi POST nghiệp vụ hoặc chat.
- Ba subagent review độc lập về nhập liệu, hợp đồng owner và nghiệm thu. Đã sửa các mẫu biển số có đuôi lịch sự, câu ghép thiếu động từ vế sau và cách nhận diện khung giờ chỉ có một cách hiểu hợp lệ trong cùng ngày. Review lại 12 ca unit và sáu probe trực tiếp đạt. Ghi chênh lệch `TERMS_STALE` với `TERMS_CHANGED_OR_EXPIRED` và bổ sung ca recovery/cùng key/đổi Account trong ma trận.
- **BLOCKED theo owner.** Ref SPARK-273 có preview, terms, admission và receipt, nhưng các route đó chưa có trên `AI-ChatBot`. Producer giá/capacity/Facility chưa sẵn sàng. S06 own reads và SPARK-273 trùng route với DTO khác. Form chưa có giao diện nhận `BookingPreview`, submit thật và phục hồi receipt. [Ma trận owner, mapping và ca nghiệm thu](../../../docs/03-design/ai/archive/design-history.md#legacy-guide--booking-prerequisites--5-đối-chiếu-bàn-giao-spark-273--10112026).
- [UNVERIFIED] Hết hạn/đổi giá, mất chỗ, timeout/retry/lookup của booking và thanh toán thật. Phục hồi Assistant chat đã được chạy bằng fixture, độc lập với receipt booking. Bước tiếp theo là nhận wire prefill và bản tích hợp Operations/Facility/Payment, thống nhất own reads và chạy lại theo ma trận trên.
- [UNVERIFIED] Lượt chạy chọn lọc test .NET cho S06 build được project IoT, nhưng VSTest không kết nối testhost sau 90 giây. Không tính lượt này là backend test pass.

## Smoke test Docker và hướng dẫn bàn giao · 10/11/2026

- Chạy `pwsh -NoProfile -File scripts/test-assistant-docker-setup.ps1` từ source hiện tại. Docker build và stack PostgreSQL cách ly đạt các ca schema, chạy lại setup, JWT Admin/Driver, FAQ mẫu, lịch sử và reset. Container và volume fixture đã được dọn.
- Xác nhận `setup.ps1` và runner `run-app-service.ps1` của nhóm đã gọi setup Assistant. Bổ sung đường chạy smoke cách ly và preflight stack nhóm trong `LOCAL-SETUP.md`. [UNVERIFIED] Tìm bãi và tra lịch với API thật cần HTTPS origin và dữ liệu QA của owner.
- Rà trước commit trên working tree. Suite IoT đạt 500, skip 7 ca opt-in và worker, frontend đạt 280/280. Đồng bộ trạng thái S06/S07 và Docker trong tài liệu tổng quan hiện có. Bàn giao cần kèm hai file mới `assistantBookingPreview.ts` và `assistant-booking-preview.test.cjs`.

## Đối chiếu tích hợp UserService theo SPARK-273 · 11/11/2026

- Kiểm tra trên `AI-ChatBot` tại `f40bfc97`, working tree ban đầu sạch. Ref SPARK-273 cục bộ tại `5daa4cc6`, chưa fetch remote trong lượt này.
- Assistant đã có xác thực RS256 bằng public PEM, actor từ claims, adapter `GET /api/vehicles` và isolation theo Account/role. Git ghi nhận các phần này ở commit của Dang Tuan Kiet (`6c93e477`, `dd6ff401`, `5941c72a`), cùng wiring owner reads `20e1be11` và test `a54873bc`. Các commit UserService của Quangthm về JWT/JWKS (`aa341d7f`) và xe (`62a87917`) đã nằm trong lịch sử nhánh hiện tại.
- Commit admission/Account-current `0a2383bd` của SPARK-273 chưa là ancestor của HEAD. Ref SPARK-273 có Account-current và bổ sung `CanonicalPlate` vào vehicle binding. Không áp riêng các thay đổi này lên nhánh Assistant vì cần tích hợp workflow và đối chiếu contract cùng Operations/UserService. Assistant dùng public PEM theo contract hiện tại, không tự chuyển sang JWKS hoặc thêm Saga vào luồng đọc.
- Kiểm tra local bằng checker hiện có với Windows PowerShell 5.1 và `-ExecutionPolicy Bypass`. Cả User/Operations/Search reads đang tắt. Issuer/audience Assistant trong `.env` khác effective defaults của User runner/Compose khi các biến User không được cấu hình. Chưa đối chiếu cấu hình tiến trình thực tế hoặc khóa đang phát token, nên giữ nguyên cấu hình local.
- Docker Desktop Linux pipe không tồn tại. Các probe User health/JWKS cổng 5035, Assistant Docker status cổng 5076 và Assistant host theo URL local đều không truy cập được. [UNVERIFIED] JWT UserService thật qua Assistant, đọc xe thật, hai Account/xe test và Account-current xuyên service. Cần runtime sẵn sàng, HTTPS owner origin và hai Driver test trước khi nghiệm thu.
- Test chọn lọc IoT cho `AssistantHttpContractTests|AuthenticatedChatTests` đạt 135, skip 3 sau khi chạy ngoài sandbox. Lượt UserService build được project test, VSTest timeout kết nối testhost sau 90 giây, không có kết quả pass. Người dùng sau đó yêu cầu lấy Docker đang dùng làm môi trường nghiệm thu chính.
- Phạm vi thay đổi hiện tại là nhật ký đối chiếu. Không sửa source UserService/Operations/Assistant, cấu hình local hoặc lịch sử Git trong lượt này.

### Kiểm trực tiếp stack Docker đang dùng · 11/11/2026

- Theo yêu cầu người dùng, khởi động Docker Desktop và kiểm chính các container `smartpark-app-*` cùng DB hiện có. Docker Engine 29.9.3 hoạt động. Các lệnh inspect/HTTP local cần chạy ngoài sandbox vì named pipe và localhost bị sandbox chặn.
- UserService thật cổng 5035 phát token có issuer `SmartParking.UserService.Demo`, audience `SmartParking.Postman.Demo`, trùng cấu hình Assistant cổng 5076. Nguồn hai giá trị phía User là `appsettings.Development.json` trong image đang chạy. Kết luận so với runner defaults ở bước static phía trên không phải lỗi trust giữa hai container thực tế.
- Đăng nhập bằng Admin và Owner được cấu hình sẵn trong container theo lựa chọn người dùng. Cả hai login, `/api/auth/me`, Assistant `/capabilities` và GET `/conversations` đều HTTP 200. API `/api/vehicles` trả 403 `FORBIDDEN` cho hai role này. Token thật bị sửa chữ ký trả 401 `INVALID_TOKEN` ở Assistant. Đã logout các phiên smoke sau kiểm tra, HTTP 200. Không ghi token/password hoặc dữ liệu cá nhân vào kết quả.
- GET `/.well-known/jwks.json` của User Docker trả 404 `NOT_FOUND`. Image User hiện tại là `7fb7046fbdb6d406bc10973f5150cd834f5f2efd6d245609316dc201a3295d60`, tạo 08/11/2026. Image chứa cấu hình Development khác source checkout hiện tại. Các kết quả này chứng minh hành vi deployment đang chạy, chưa xác nhận image được build từ HEAD `f40bfc97`.
- Admin inventory qua API xác nhận có một Driver, nhưng không có tài khoản demo `driver@gmail.com`. Login demo nhận 401 `AUTH_FAILED`. `.env` và cấu hình container có tài khoản test Admin/Owner, không có thông tin đăng nhập Driver test. Browser inventory không có tab hoặc phiên Driver sẵn để tiếp tục.
- History Admin/Owner đang rỗng nên ca đọc hội thoại chéo Account chưa chạy. [UNVERIFIED] Driver thật qua Assistant, dữ liệu xe positive/empty, hai Driver A/B, TOKEN hết hạn và REQUEST Account-current xuyên service. Cần phiên Driver test hợp lệ, HTTPS owner origin được container tin cậy và đối chiếu/rebuild image từ source được giao trước nghiệm thu các ca này. Các cờ reads trong `.env` vẫn ở trạng thái tắt khi kiểm tra.
- Script chẩn đoán local nằm trong `.cache/assistant-user-docker-diagnose.ps1` bị Git ignore. Script giữ credential/token trong bộ nhớ và chỉ xuất mã HTTP, code cùng metadata công khai.

### Rebuild và kiểm lại Docker hiện có · 11/11/2026

- Người dùng yêu cầu build lại rồi test trực tiếp trên stack Docker đang dùng. Build User bằng `docker compose --project-name smartpark-app --env-file .env -f compose.app.yml build user-service` đạt. Chạy lại User bằng runner repo với `-Service User -NoBuild -NoLogWindow`. Image mới `cf1a73fc5ef77c0339175b408181421078b7c48af8a003e02405bd249bc674bb` healthy.
- Chạy `scripts/run-app-service.ps1 -Service Assistant -NoLogWindow` để build/cập nhật Assistant. Image mới `d05e553105d180cf03d8974a33c569fc4e63e209f011bf52c47a48f582b8f592` healthy. Runner dùng DB, public key, PFX và host keyring hiện có. Đối chiếu public key từ khóa ký User với public PEM local và PEM Assistant đang chạy đều khớp. Tên keyring host/container khớp. Metadata User đã có `last_refreshed_at` và `legacy_onboarding_complete`.
- Cấu hình local bổ sung `SMARTPARK_JWT_ISSUER` và `SMARTPARK_JWT_AUDIENCE` theo bộ trust Demo đang chạy. Đồng bộ public `VITE_TURNSTILE_SITE_KEY` đã có từ `FE/.env` sang root `.env`, rồi cập nhật frontend bằng runner `-Service Frontend -NoBuild -NoLogWindow`. Docker frontend trước đó nhận site key rỗng trong khi User bật Turnstile. Giao diện sau cập nhật hiện Cloudflare Success. UserService mới từ chối login thiếu token bằng 400 `BOT_VERIFICATION_REQUIRED`; người dùng đã đăng nhập Driver qua giao diện thật để tiếp tục test.
- User JWKS sau rebuild trả 200, đúng một key, modulus/exponent khớp public PEM Assistant. Assistant status `enabled=true`, `guestFaq=true`. Gửi một FAQ công khai thật trả 200, `mode=knowledge`, `outcome=answered`, một source. Đây là pass cho knowledge fallback, chưa chứng minh provider generation. Assistant thiếu JWT trả 401 `INVALID_TOKEN`.
- Driver thật mở được chat và lịch sử. Gửi `Xe của tôi` trả `Công cụ tra cứu này chưa được kết nối` do User reads đang tắt. Reload trang/mở lại widget vẫn thấy đúng câu hỏi và câu trả lời đã lưu. [UNVERIFIED] Hai Driver A/B, positive owner-read data và REQUEST Account-current.
- Màn hình My Vehicles ban đầu lỗi. Log Docker đã lọc xác định PostgreSQL 42703 `column v.binding_revision does not exist`. Metadata xác nhận bảng vehicles cũ thiếu đúng cột đã có trong schema gốc SPARK-243. Soạn migration `scripts/database/migrations/20261111_user_vehicle_binding_revision.sql`. Người dùng duyệt rõ `Duyệt sao lưu và áp migration` trước khi thay DB hiện có.
- Backup User DB custom-format tại `.cache/user-docker-backups/user-before-binding-9654c35a12c843638f73db46ccc4802b.dump` (85.655 byte), kiểm được catalogue archive. Áp migration và chạy lại đều đạt. Cột mới `bigint NOT NULL DEFAULT 1`, có check dương. Đối chiếu count users/accounts/vehicles/vehicle_registration_claims trước và sau khớp. Chỉ kiểm catalogue backup, chưa thực hiện restore rehearsal trong lượt này.
- Refresh My Vehicles trên phiên Driver đang đăng nhập đã hết lỗi và hiển thị `No vehicles yet`. Không có xe mẫu để nghiệm thu positive vehicle card. Kết nối Assistant→User vẫn cần HTTPS origin được container tin cậy rồi bật `Assistant__Reads__User__Enabled`; source read contract hiện yêu cầu HTTPS trong khi app stack đang cung cấp HTTP nội bộ.
- Thay đổi tracked gồm migration nâng cấp User và nhật ký này. Các điều chỉnh `.env` cùng script chẩn đoán/backup nằm local bị Git ignore. UserService/Assistant được build từ source HEAD `f40bfc97`; migration xử lý tương thích DB hiện hữu phát hiện khi chạy thực tế.

### Tiếp tục HTTPS User reads và review độc lập · 11/11/2026

- Người dùng yêu cầu tiếp tục và tạo subagent review độc lập sau mỗi phần. Working tree đầu lượt giữ migration và nhật ký từ lượt trước. Review migration trước đó không thấy blocker với schema đã quan sát, ghi giới hạn kiểm schema drift khi gặp default/constraint khác chuẩn.
- Thêm overlay `compose.user-tls.yml` cho HTTPS `user-service:8443` trong mạng Docker, và `compose.assistant-trust.yml` để cài thêm public CA mỗi lần Assistant khởi động. Runner User/All kiểm PFX TLS và dùng overlay khi opt-in. Setup Assistant kiểm public PEM còn hạn và dùng overlay trust khi được cấu hình. Khai báo mẫu `.env.example` và hướng dẫn trong LOCAL-SETUP.
- Review độc lập wiring phát hiện TLS preflight chặn service ngoài User/All và process environment có thể ghi đè PFX/password đã kiểm từ `.env`. Đã scope validation/overlay vào User/All, bridge hai giá trị TLS trong từng `Invoke-Docker` và restore trong finally. Reviewer đọc lại không thấy blocker mới.
- Tạo CA local và server TLS certificate riêng, SAN `user-service`, thời hạn server 90 ngày. CA public và PFX nằm trong `.cache` bị ignore, password chỉ lưu `.env` local. Khóa CA private chỉ tồn tại trong bộ nhớ lúc ký. Bật User TLS, CA trust và `Assistant__Reads__User__Enabled=true`, origin `https://user-service:8443`. Các key signing JWT và keyring tiếp tục dùng bộ đã đối chiếu trước đó.
- Chạy hai runner bằng Windows PowerShell 5.1 với image hiện có. User và Assistant healthy sau recreate. Curl từ Assistant trước trust bị từ chối certificate (exit 60). Sau trust, `/health` trả 200, `/api/vehicles` thiếu JWT trả 401, hostname sai vẫn exit 60. Trust và read flag được cấp qua Compose, không chỉ thay đổi bằng docker exec trong container.
- Qua widget trên phiên Driver thật, câu `Xe của tôi` đã đi qua HTTPS và trả kết quả owner. Danh sách hiện rỗng, nhưng nội dung cũ chỉ nói câu giới thiệu chung. Sửa ReadTools để nói rõ không tìm thấy xe được phép xem theo locale vi/en và giữ outcome empty/cards như contract.
- Subagent review phần sửa empty response phát hiện test đọc sai `history.messages` thay vì `history.items`. Lượt test đầu tái hiện đúng lỗi đó ở 2 case. Đã sửa test và reviewer kiểm lại không thấy finding mới. Test chọn lọc JWT/actor/owner/history đang chạy lại trước khi build image chứa phản hồi mới.
- Chờ dữ liệu xe positive và Driver B để nghiệm thu runtime hai Account. Các test fixture của own-read không thay thế bằng chứng Docker thực tế này.
- Người dùng xác nhận `Hiện chỉ kiểm được Driver này`, nên phạm vi runtime hiện tại là Driver đang đăng nhập và tập xe rỗng. Giữ positive vehicle cards và hai Driver A/B là UNVERIFIED.
- Chạy lại bộ `AssistantHttpContractTests|AuthenticatedChatTests` đạt 137 pass, 3 skip (các ca PG opt-in/worker), 0 fail. Hai ca empty vi/en kiểm cả replay và `history.items`. Build toàn solution `--no-restore --nologo -m:1` đạt 0 error, một warning NU1510 đã có.
- Kiểm hồi quy trực tiếp Docker/Windows PowerShell 5.1 với process env cố tình chỉ PFX/password khác: runner dùng giá trị đã kiểm trong `.env`, User tiếp tục healthy, process overrides được khôi phục sau lệnh. Đây là kiểm lại finding về precedence đã sửa.
- Rebuild Assistant bằng runner repo, image mới `764e537fce9be243b88f7f04e2ea590884e121f4ba1246563b57fd6a815593c4`. Container recreate và healthy, overlay CA được cài lại qua entrypoint. Qua widget Driver thật, lượt `Xe của tôi` mới trả `Không tìm thấy xe được phép xem cho tài khoản hiện tại.`. Reload/mở lại widget vẫn giữ phản hồi đó. Các câu cũ trong history giữ nội dung lúc xử lý ban đầu.
- Reviewer cuối độc lập kiểm toàn delta, tự kiểm Docker read-only và xác nhận hai container healthy, PFX chỉ ở User, Assistant nhận public CA, HTTPS health 200, xe thiếu JWT 401 và hostname sai exit 60. Không phát hiện blocker mới. Reviewer phân biệt đúng kết quả tự kiểm với suite/build/phiên Driver/recreate do main thực hiện. Các review trước bao gồm migration, wiring HTTPS và empty response; findings đã được sửa và review lại.

### Chuẩn bị Driver vehicle card và khóa Docker preflight · 12/11/2026

- Bổ sung seed demo idempotent cho Driver `driver@gmail.com`: vehicle `51A-123.45`, UUID cố định `e0000000-0000-4000-8000-000000000001`, không yêu cầu media storage. Seed không sửa quyền sở hữu khi UUID đã tồn tại; kiểm tra sau seed yêu cầu đúng Driver Account, UUID và biển số.
- `run-app-service.ps1` hiện kiểm tra PFX User Docker có private key, còn hạn và DNS SAN `user-service`. `setup-assistant-docker.ps1` yêu cầu CA public khi bật User read và chặn origin `https://user-service:8443` nếu TLS overlay chưa bật. LOCAL-SETUP ghi lại thứ tự chạy trên máy leader.
- Review chéo độc lập vòng 1 phát hiện hai lỗi seed ownership/verification; đã sửa. Review vòng 2 đang chờ kết quả.
- Validation: PowerShell parse ba script pass; `git diff --check` pass; `dotnet build SmartParking.slnx --nologo --no-restore -m:1` pass 0 error (warning NU1510); `node --test tests/frontend/*.test.cjs` pass 280/280. `dotnet test` filtered trong sandbox trả exit 1 không có output, chưa tính là pass. Docker Compose runtime config chưa xác nhận vì lệnh bị auto-review timeout.
- Review chéo độc lập vòng 1 đã tìm và mình đã sửa hai P2: seed không còn `ON CONFLICT DO UPDATE` đổi ownership; verification yêu cầu đúng UUID/biển số/Driver Account. Vòng 2 đã được tạo nhưng agent không trả kết quả trong thời gian chờ; giữ kết quả vòng 1 làm bằng chứng và tự chạy lại static checks.
- Chạy lại PowerShell parse, `git diff --check`, và `scripts/test-assistant-docker-setup.ps1 -PreflightOnly -NoBuild`: pass. `scripts/test-setup.ps1` không pass trong process hiện tại vì fixture phát hiện signing variables kế thừa vào child consumer; không liên quan thay đổi task và chưa coi là pass.

### Bổ sung parser booking tự nhiên trước demo · 12/11/2026

- Tái hiện ba mẫu P0 trong source hiện tại: hai mẫu `tại/ở Bitexco ... ngày mai ...` bị gộp ngày/giờ vào tên bãi; mẫu `Tôi muốn đặt chỗ tại bãi Bitexco ...` không có loại xe nên không được suy ra CAR.
- Sửa `assistantBookingPreview.ts` để tách timing nằm sau site label. Bổ sung hai test hồi quy; kết quả đúng cho hai mẫu CAR và giữ `vehicleType=null`/missing fields cho mẫu không nêu loại xe.
- Review chéo độc lập sau sửa không phát hiện lỗi. `node --test tests/frontend/*.test.cjs` đạt 282/282; bộ parser đạt 14/14. Runtime Docker positive vehicle card vẫn [UNVERIFIED] vì chưa chạy được Docker API trong sandbox; seed script đã sẵn sàng cho máy leader.

### Xác minh setup và checklist máy leader · 12/11/2026
- Chạy lại test-setup.ps1 bằng Windows PowerShell 5.1.26100.9818: exit 0, toàn bộ fixture PASS. Lỗi trước ở PowerShell 7 do khác biệt xóa biến môi trường null thành empty; chưa có bằng chứng lộ signing value. Review độc lập xác nhận; đã bỏ hai sửa đổi suy đoán trong runner/JWT helper.
- Docker Assistant PreflightOnly: PASS. Docker runtime hiện UNVERIFIED: pipe dockerDesktopLinuxEngine không tồn tại, không có bằng chứng container healthy ở lượt này.
- Thêm docs/04-testing/assistant-leader-demo-checklist.md: setup/build đúng máy mới, kiểm card/history/A-B/parser, giới hạn seed-demo-site và giữ booking/payment thuộc owner khác.

### Chỉnh hướng dẫn theo phản hồi tester — 13/11/2026

- Viết lại mục setup thành các bước copy/chạy, thêm khối dotenv giá trị local đầy đủ cho máy mới và khối riêng cho máy đã có JWT.
- Tách rõ mật khẩu tự sinh phải giữ nguyên, provider key nhập UI, Turnstile local smoke và cặp key QA cần tự điền. Không sửa `.env` thật.
- Chuyển bảng cấu trúc kỹ thuật xuống cuối tài liệu. Giữ test cases và giới hạn tính năng; kiểm link/fence/case ID và `git diff --check`, không chạy lại runtime vì chỉ đổi tài liệu.

### Review chéo bộ câu hỏi từng role và API — 13/11/2026

- Yêu cầu mới: giữ đầy đủ 80 câu hỏi user đưa, có expected rõ theo role và hướng dẫn setup/API copy được. Ba subagent độc lập `questions_audit`, `api_setup_audit`, `role_faq_audit` rà code/corpus/contracts và review chéo bản Markdown.
- Thêm 4.6: 80 câu nguyên văn, chia chung 11 / Driver 18 / Admin 14 / Owner 18 / Operator 19; giữ 76 TC trước đó. Phân biệt mong đợi FAQ, đọc thật, draft FE, thiếu nội dung và kiểm giới hạn; không coi safe refusal là hoàn thành nghiệp vụ.
- Thêm 2.6: Postman environment, status/Guest JSON, Bearer đúng role, GET current trước create, history/revision/send/lookup/replay, Admin settings read và lỗi phổ biến. Provider keys vẫn nhập qua UI, không chép secrets vào docs.
- Reviewer chạy probe .NET offline với classifier/retrieval source hiện tại và 31 câu FAQ trên corpus repo; parent chạy lại binary để đối chiếu. Kết quả tại 4.7 ghi unknown và wrong-source (đăng ký tài khoản → partner, đổi giá → allocation, thiếu mã booking → pass cancellation). Đây là phát hiện GAP chất lượng, không provider/API/runtime evidence.
- Không sửa code, quyền nghiệp vụ, corpus publication hoặc cấu hình local trong lượt này. Full suite trước đó không nhận là rerun lượt docs. Cross-review sửa token environment/Vault syntax ambiguity và hướng dẫn sinh UUID bằng PowerShell.
- Handoff còn cần QA môi trường thật và phát triển retrieval/knowledge/tool theo phạm vi được duyệt; tài liệu không hứa tất cả câu hiện đã hoạt động.

### Pre-commit readiness review — 13/11/2026

- Rechecked current dirty candidate without staging/committing. Initializer (fresh and existing FILE/PEM/Base64) and discovery fixture rerun PASS; full Node frontend 298/298 PASS; diff whitespace and guide links/fences/JSON PASS. Changed/untracked text scan found no private-key payload/provider-token patterns; local `.env`, `.env.bak` and `.cache` are not tracked. Pattern scan is not a comprehensive secret audit.
- Prior current-code solution build/test and Docker/PG evidence remains as recorded; no backend edits since those runs, no unnecessary broad rerun. This review does not replace target-machine UI/provider acceptance.
- Verdict: GO for QA candidate with known gaps, NOT full 80-question functional acceptance or production release. FAQ unknown/wrong-source issues remain in guide 4.7; tester must receive approved corpus, provider access and QA account setup. All new compose/helper/initializer/test scripts must be included in the eventual user commit; tracked-file-only commit would omit required dependencies. No Git write action performed.

### Handoff sau phản hồi tester PR #93 — 17/11/2026

- Bổ sung quy trình Windows mới, kiểm nguồn JWT trước full setup, khôi phục khóa cũ và kiểm kết nối Gemini khi chưa có corpus. Ba reviewer đối chiếu signing, publication và toàn bộ luồng setup. Sửa thứ tự để người copy lệnh có thể dừng kiểm fingerprint trước initializer.
- Chạy fixture inspector, exporter, initializer và publication thành công. Kiểm JWKS dùng dữ liệu mô phỏng. Bộ đọc PublicKnowledgeFile thực tế chấp nhận cặp publication do script tạo từ dữ liệu thử. Không dùng khóa hay publication của môi trường tester.
- Chờ tester xác minh Test connection bằng Gemini key QA. Sau khi có corpus được duyệt, kiểm riêng FAQ và từng role theo mục 4.

### Windows PowerShell 5.1 cho tester — 17/11/2026

- Inspector/export, initializer JWT/TLS, xuất knowledge và Discovery setup chạy trực tiếp từ Windows PowerShell 5.1. Phần PEM dùng SDK .NET 10 sẵn có của dự án qua stdin UTF-8. Cập nhật lệnh trong handoff.
- PASS trên 5.1.26100.9818: khởi tạo mới, dùng lại signer, đọc/khôi phục user-secrets tại đường dẫn Unicode, publication tiếng Việt và Discovery fixture. Fixture signing, initializer, publication và Discovery cũng được kiểm bằng PS7. Không thay đổi Docker hoặc cấu hình QA.
- Trên checkout hiện tại, inspector xác nhận nguồn FILE đã cấu hình. JWKS localhost:5035 chưa trả tập khóa hợp lệ lúc kiểm. Không ghi nhận đối chiếu khóa live hay Test connection Gemini PASS.


---

<a id="lich-su-02-08"></a>

## Các phiên triển khai ban đầu, quyết định và kiểm thử · 02–08/11/2026

Nguồn trước khi gộp: `ai/tasks/archive/chatbot-implementation-history.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Chatbot — Nhật ký triển khai 02–08/11/2026

Lưu trữ theo yêu cầu gộp tài liệu ngày 08/11/2026. Nội dung dưới đây là lịch sử, không phải trạng thái hiện tại hoặc phê duyệt mới. Các công việc chưa xong vẫn theo dõi ở [nhật ký đang làm](chatbot-development-progress.md).

- [SESSION-20261102-assistant-reintegration.md](#nhat-ky-1)
- [SESSION-20261105-assistant-s06.md](#nhat-ky-2)
- [SESSION-20261107-assistant-delivery.md](#nhat-ky-3)
- [SESSION-20261105-assistant-s01-contract.md](#nhat-ky-4)
- [SESSION-20261105-assistant-s01-post-merge.md](#nhat-ky-5)
- [SESSION-20261105-assistant-s02.md](#nhat-ky-6)
- [SESSION-20261105-assistant-s03.md](#nhat-ky-7)
- [SESSION-20261105-assistant-s04.md](#nhat-ky-8)
- [SESSION-20261105-assistant-s05.md](#nhat-ky-9)
- [SESSION-20261108-assistant-progress-audit.md](#nhat-ky-10)

<a id="nhat-ky-1"></a>

## Bản gốc: ai/tasks/active/SESSION-20261102-assistant-reintegration.md

<a id="nhat-ky-1-session-review--2026-11-02"></a>

# Session Review — 2026-11-02

<a id="nhat-ky-1-delivery-planning-handoff--2026-11-05"></a>

### Delivery planning handoff — 2026-11-05
- User confirmed guest FAQ, own-account reads, conversational reservation draft/form confirmation, grouped Gemini/OpenAI settings with discovery/test/ordering and customer UI without provider metadata; requested separate-session implementation plan.
- Read current router/coding/FE/session rules, AI SRS/business rules and affected code; baseline branch AI-ChatBot, HEAD 78336604fbe1adc3c3a685e0165a5253c3deca6c with existing modified/untracked work preserved. driverData forwards booking operations to lib/store; future work must verify authoritative APIs, not count local UI booking as backend integration.
- Added docs/03-design/ai/assistant-delivery-plan.md and index link: S01–S10 scope/dependencies/prompts/acceptance and handoff tracking. All implementation sessions NOT STARTED; new architectural details remain proposed until approved. No product code/config/DB/runtime/provider changes; no build/test/live claim. Next: user creates a new chat with S01 prompt; reconcile actual tree before work.

<a id="nhat-ky-1-1-session-information"></a>

## 1. Session Information
- Session ID: SESSION-20261102-assistant-reintegration.
- Branch: AI-ChatBot; HEAD 78336604fbe1adc3c3a685e0165a5253c3deca6c (unchanged).
- Recovery: recovery/ai-chatbot-stash-20261030 @ a9b8c8ef3abe353044bfeafabc097c65639193b8, read-only source.
- Status: In Progress — isolated demo host and simulated chat UI implemented, validated and cross-reviewed (2026-11-03). R1 production integration remains partial and awaits B-02 decision. R2–R4 not implemented.
- Jira: OPEN. Remote freshness UNVERIFIED (no fetch).
- Source chat read: 01a19bb0-036d-7c51-bee6-93537cf62c55; source/docs govern continuation.

<a id="nhat-ky-1-2-objectives"></a>

## 2. Objectives
- [x] R0: selective recovery plan + P0 B + two medium reviews.
- [x] R1 independent slice: Account actor, JWT verification registration, error pipeline, disabled capabilities, real HTTP tests.
- [x] Approved demo milestone (2026-11-03): isolated executable, mock status interface, health, CORS, error/connection tests and run guide; further actor/revenue work deferred.
- [x] Approved conversation demo: message API, fixed reply generator, isolated React UI, pending/retry/reset and browser checks; no real model or server persistence.
- [ ] R1 completion: leader B-02 decision, executable production host/config bridge/health/CORS/request logging, acceptance + two medium reviews of final host.
- [ ] R2: conversations/storage/recovery.
- [ ] R3: knowledge/provider.
- [ ] R4: FE/integration.
- R5 Admin management separately scoped; not silently included in FAQ.

<a id="nhat-ky-1-3-work-completed"></a>

## 3. Work Completed
- Reconciled original five R0 Markdown changes against unchanged HEAD before R1; preserved them and unrelated active sessions.
- Read router, shared coding/session/env skills, architecture/guardrails, P0, plan, relevant SRS, current User token issue/validation and selective recovery host/envelope/capabilities/middleware.
- Inventoried package versions before editing. User explicitly approved JwtBearer 10.0.12, MediatR 14.2.0 and TestHost 10.0.12; references added only to their IoT layers.
- On 02/11 added API project as a library while production policy was pending; on 03/11 converted it to executable Demo-only host. Production composition is still not implemented.
- Implemented JwtBearer registration with explicit trusted issuer/audience/public PEM arguments. RS256-only, RSA >=2048, no private PEM, no fallback keys, zero skew, exp equality rejection; validates raw signed JSON to reject ambiguous duplicate or non-string identity/role claims. No User DB/HTTP dependency.
- API adapts validated identity into inward ICurrentActor (AccountId owner, UserId correlation, AccessTokenId, role, expiry). Application is HTTP-independent.
- Controller -> IMediator -> capabilities handler; requires authenticated driver in API and Application. All feature flags and enabled remain false; no storage/corpus/provider readiness is fabricated.
- Replaced recovery custom catch-all direction with UseExceptionHandler + registered IExceptionHandler, safe mappings and shared formatter for auth/MVC/status producers. Framework diagnostics filtered; one sanitized unexpected-error log owner. No-store and server correlation headers.
- Added real RSA-signed JWT HTTP TestServer tests, framework error tests, safe logging and response-started propagation checks. Test-only probe routes are confined to test assembly.
- Per user's later explicit request, created one leader decision Markdown file for unresolved B-02, linked from P0/plan/AI index. No separate reviewer reports.

<a id="nhat-ky-1-4-technical-decisions"></a>

## 4. Technical Decisions
- [Plan](../../../docs/03-design/ai/archive/design-history.md#tai-lieu-2) owns migration sequence; [P0](../../../docs/03-design/api/iot-assistant-p0-api-design.md) owns Driver API contract.
- User initially approved packages only; after explanation replied “theo hướng b” to accepting token stale until exp (current access lifetime 900 seconds). B-01 recorded as confirmed by user, no immediate revocation guarantee.
- User did not choose B-02 and explicitly requested leader review. [Leader decision](../../../docs/03-design/ai/archive/design-history.md#tai-lieu-3) compares fail-start versus liveness + 503 and single-key restart versus overlap. Recommended options are PROPOSED, not approved.
- AddAssistantAuthentication accepts explicit trusted inputs and rejects invalid arguments; it does not choose production startup behavior. Caller/configuration lifecycle is deliberately not wired until leader decision.
- Existing disabled ChatbotCoordinator scaffold and Infrastructure remain unchanged and are not exposed as live FAQ.
- No commit/push/stage/branch switch, deployment, Docker startup, DB migration, real provider calls, private key access or publication. TestServer plus one user-authorized demo-only Kestrel smoke on loopback, stopped after checks (2026-11-03).

<a id="nhat-ky-1-5-files-changed"></a>

## 5. Files Changed
| File / scope | Change | Reason |
| --- | --- | --- |
| SmartParking.slnx | One IoT API project entry | Build integration |
| src/Services/IoTService/SmartParking.IoTService.API/SmartParking.IoTService.API.csproj | New executable, JwtBearer and IoT Infrastructure references | Demo entry point; production host still deferred |
| IoT API/Authentication/{AssistantAuthentication,AssistantTokenClaims,HttpCurrentActor}.cs | New | JWT verification and trusted inward actor |
| IoT API/Controllers/AssistantController.cs | New | Capabilities route via IMediator |
| IoT API/Http/{AssistantEnvelopes,AssistantErrors,AssistantHttpExtensions}.cs | New | Uniform safe HTTP responses |
| IoT Application/SmartParking.IoTService.Application.csproj | MediatR reference | Existing team convention |
| IoT Application/Assistant/{AssistantApplicationDependencyInjection,GetAssistantCapabilities}.cs | New | DI/query/handler and disabled readiness |
| IoT Application/Assistant/Authorization/{CurrentActor,AssistantAccessException}.cs | New | Inward identity and access failures |
| tests/Services/SmartParking.IoTService.Tests/SmartParking.IoTService.Tests.csproj | API reference + TestHost | Real HTTP coverage |
| tests/Services/SmartParking.IoTService.Tests/{AssistantErrorTests,AssistantHttpContractTests}.cs | New | Unit and signed JWT HTTP checks |
| docs/03-design/ai/assistant-r1-jwt-decision.md | New, explicitly requested | Leader approval options |
| docs/03-design/ai/assistant-reintegration-plan.md; docs/03-design/api/iot-assistant-p0-api-design.md | R0 files updated | Accurate partial state and decision links |
| docs/03-design/ai/README.md; docs/03-design/api/README.md | R0 indexes, AI index adds decision link | Discoverability |
| IoT API/{AssistantDemoHost,Program}.cs | New | Opt-in executable demo and safe completion logs |
| IoT Application/Assistant/Demo/GetDemoAssistantStatus.cs; IoT Infrastructure/Assistant/Demo/DemoAssistantStatusProvider.cs | New | Inward demo fixture port/query/handler and mock implementation |
| tests/Services/SmartParking.IoTService.Tests/AssistantDemoHostTests.cs | New | Demo gates, CORS, health, errors and route isolation |
| docs/03-design/ai/chatbot-scaffold.md; LOCAL-SETUP.md; .env.example | Updated existing files | Demo command/config instructions; no actual .env edit or setup/Compose bridge |
| IoT Application/Demo/SendDemoMessage.cs; Infrastructure/Demo/DemoReplyGenerator.cs; API/Http/DemoMessageEndpoint.cs | New | Bounded message API and explicit canned replies |
| FE/src/main.tsx; FE/src/lib/assistantDemoApi.ts; FE/src/components/chat/demo/; FE/.env.example | Updated/new | Isolated development chat and transport |
| tests/Services/SmartParking.IoTService.Tests/AssistantDemoMessageTests.cs; tests/frontend/assistant-demo.test.cjs | New | Message API and transport regression |
| This session | Updated in place | Sole progress/review record |

<a id="nhat-ky-1-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- B-02 awaits leader: behavior when config missing/invalid, single-key rotation or overlap, trusted distribution and operational owner. Do not implement recommendation as an approved production policy.
- API is now executable for opt-in Demo only, with health/CORS/completion logging. Production composition, trusted JWT environment bridge and production readiness remain deferred. No mock actor or further ICurrentActor/revenue implementation in this milestone.
- 503 AUTH_CONFIGURATION_UNAVAILABLE acceptance cannot be claimed before production host policy is approved and wired.
- B-03–B-08 remain as in P0; no deployment/key distribution/DB/provider/browser acceptance.
- HTTP 413/415/429 infrastructure formatting tested via probe routes. No production POST/body-budget/rate policy exists yet; rate defaults remain unapproved.

<a id="nhat-ky-1-7-validation-results"></a>

## 7. Validation Results
- Initial API build succeeded; original focused IoT suite 9/9.
- One sandbox solution build exited 1 with no diagnostics; rerun with approved SDK/cache access succeeded. No source failure inferred from the silent sandbox result.
- Initial expanded HTTP suite failed at startup because IExceptionHandler registration alone lacked ExceptionHandler delegate; added propagation fallback. Rerun passed 48/48.
- Added log-redaction and started-response integration assertion; passed 49/49. Fixed two xUnit assertion-style warnings.
- Final `dotnet build SmartParking.slnx --nologo --no-restore`: PASS, 0 warnings/errors (before final test-only additions; subsequent solution test rebuilt them).
- Final `dotnet test SmartParking.slnx --nologo --no-restore --verbosity quiet`: PASS, IoT 49/0 skipped, Payment 88/0, User 218/55, Facility 112/13. Total 467 passed, 68 skipped, 0 failed. DB/broker tests skipped by existing suite conditions; no claim of those integration passes.
- IoT coverage: correct RSA token/DI/actor, wrong key/alg/issuer/audience, missing/duplicate/invalid claims, exp equality/nbf, non-driver 403, missing token 401 + Bearer, safe 400/404/405/413/415/429/500, Allow/Retry-After, no-store/correlation, strict numeric binding/unknown JSON, HEAD/204, cancellation, safe logs, started response failure propagation.
- Two medium reviewers r1_security/r1_behavior inspected source/tests/decision doc independently, no actionable findings in partial slice. An intermediate retry hit usage limits; subsequent reviews succeeded. They inspected tests but did not independently rerun them. Both reviewers re-reviewed final logging/started-response tests and reported no actionable findings.
- Final git diff --check: PASS; six Markdown files scanned, zero missing local link targets (heading anchors not checked).
- R0 reviews remain historical documentation evidence only; no reuse of recovery pass reports.

<a id="nhat-ky-1-8-git-status"></a>

## 8. Git Status
- HEAD/branch unchanged. All changes uncommitted and unstaged.
- Original five R0 documentation files preserved and evolved; only IoT source/test, one solution entry and user-requested decision note added.
- FE changes are confined to demo entry/page/transport and example configuration. No UserService, shared auth, Compose, actual .env, Python, unrelated session or database changes.

<a id="nhat-ky-1-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- Current demo is usable: run both terminals from chatbot-scaffold.md and open /demo/assistant. Replies are fixed simulations; server-side history and real knowledge/model integration remain future work.
- Existing frontend VM harness failures remain outside this change; do not report the full frontend suite as passing.
1. Give leader `docs/03-design/ai/assistant-r1-jwt-decision.md`; record the chosen config failure behavior, key rotation policy and approver evidence there and in P0/session.
2. Complete production AssistantHost/Program, environment-owned CORS/config bridge/health and safe completion logging according to approval. Keep the existing executable demo isolated; add production composition without mock fallback.
3. Run production-like host HTTP tests including missing/invalid config, health, CORS and startup policy; retain existing JWT/actor/error tests. Add scoped request body/rate limits only when corresponding contract is approved.
4. Two medium reviews of final host, fix/re-review, update this session; only then mark R1 complete and start R2.

<a id="nhat-ky-1-documentation-clarification--2026-11-02"></a>

### Documentation clarification — 2026-11-02
- User requested a simpler leader note organized by reasons, tasks and needs met. Rewrote the existing decision note in plain Vietnamese, added ownership/deliverables and a decision form. Used X1/X2 for config failures and K1/K2 for rotation to avoid confusing them with JWT option B. Approval status unchanged; no source/config changes in this follow-up. Both medium reviewers checked the rewritten note and found no actionable issues. Local links/whitespace and git diff --check passed; code tests not rerun for documentation-only edits.

<a id="nhat-ky-1-leader-facing-terminology-correction--2026-11-02"></a>

### Leader-facing terminology correction — 2026-11-02
- User clarified that neither they nor the leader can remember phase/option codes. Removed R1/R2, X1/X2, K1/K2 and option-B shorthand from the visible leader decision note; replaced them with full task and option names. Kept the existing file path and links stable. Decisions and implementation scope unchanged.

<a id="nhat-ky-1-demo-host-milestone--2026-11-03"></a>

### Demo host milestone — 2026-11-03
- User explicitly approved isolated API demo implementation, interfaces/mock, health, capabilities, HTTP errors and frontend connection checks; deferred further ICurrentActor and revenue work. No new reports requested.
- Added executable AssistantDemoHost/Program with double opt-in (environment Demo + Enabled), separate /api/demo/assistant route, static status provider interface/Infrastructure fixture, no real controllers/actor/auth/DB/provider registrations. Production mode refuses to start this demo executable; this is not a decision on production JWT failure policy.
- API project now executable and references IoT Infrastructure. Existing actor/JWT code remains unchanged and tested separately.
- Added configuration examples to .env.example (not auto-loaded), command-line demo guide in existing chatbot-scaffold.md, LOCAL-SETUP link and P0 demo contract appendix.
- Demo build PASS; IoT tests 68 passed, 0 failed/skipped. Full solution build PASS, 0 warnings/errors. Final `dotnet test SmartParking.slnx --nologo --no-restore --verbosity quiet`: PASS; IoT 68, Payment 88, Facility 112 (+13 skipped), User 218 (+55 skipped): total 486 passed, 68 skipped, 0 failed.
- Both medium reviewers inspected demo source/tests/docs and reported no actionable findings. Security reviewer returned a complete findings message; final notification later hit capacity. Behavior reviewer identified only lack of manual Kestrel smoke evidence; closed by running documented command on loopback.
- Manual smoke: live 204, ready 200/demo-api-only, capabilities 200/isDemo=true/enabled=false, X-Assistant-Mode demo and allowed-origin header verified. Host stopped with Ctrl+C; no background demo left running. Existing MediatR development-license warning observed; no package changes or warning suppression added.

<a id="nhat-ky-1-conversation-demo-milestone--2026-11-03"></a>

### Conversation demo milestone — 2026-11-03
- User explicitly approved message API -> mock reply -> frontend chat, pending/errors, in-tab memory, and cross-review after implementation. No further actor/revenue/live AI scope.
- Added SendDemoMessage Application command/handler/IDemoReplyGenerator, Infrastructure deterministic fixtures, bounded UTF-8 JSON POST endpoint under /api/demo, POST CORS. No extra packages.
- FE agent r1_behavior implemented isolated DEV+flag /demo/assistant branch, no normal App import/auth activity, explicit API URL, no credentials, deadline/manual retry, reset/abort/stale guard and plain text UI.
- Current checks: 14 new HTTP/handler tests pass; 5 frontend transport tests pass; FE production build pass (existing large-chunk/mixed dynamic-import warnings). UI inspector 0 FAIL at 1440/768/390; dev-server warning accepted because page intentionally excluded from production build. Source style lint 0 FAIL/WARN. Kept Be Vietnam Pro/SmartPark neutral-green palette; framed-sheet direction adapted to one conversation without invented sidebar/history.
- Browser live API reply, manual retry after injected 500, pending/reset stale-result rejection, escaped HTML text and reload clearing memory passed. Screenshots/tools stayed in external visualization workspace, not repo reports.
- Two initial backend tests failed because ConfigureTestServices did not replace generator in this factory; fixed registration to TryAddSingleton and direct callback DI. Tests then pass. No production behavior bypass added.
- Full FE suite: 107 pass / 31 fail out of 138; failures are existing VM harness unexpected imports (uiToast, UntitledIcon, react-dom, LotManagement, BackupCapacityPanel) in unchanged auth/operator/owner modules. No unrelated harness fixes made; entire FE suite is not green. Final full .NET regression PASS: IoT 82, Payment 88, Facility 112 (+13 skipped), User 218 (+55 skipped); total 500 passed, 68 skipped, 0 failed. Sandbox no-build rerun exited 1 without diagnostics; approved SDK/cache rerun of dotnet test SmartParking.slnx --nologo --no-restore --verbosity quiet completed successfully. Solution build passed with 0 warnings/errors. Final git diff --check passed.
- Review: r1_security independently reviewed backend+FE, no findings; r1_behavior independently reviewed backend (did not self-certify own FE), no findings. Additional independent reviewer chat_review hit capacity twice. Both successful reviewers inspected source/tests without independently rerunning tests. Browser/API demo processes were stopped after verification; no demo process intentionally left running.

<a id="nhat-ky-1-optional-docker-demo-overlay--2026-11-03"></a>

### Optional Docker demo overlay — 2026-11-03
- User approved one removable overlay with minimum effect on working team setup. Added compose.assistant-demo.yml and extended the existing chatbot-scaffold.md run/cleanup guide; no shared Compose/Dockerfile/setup/env files changed in this milestone.
- Adds only assistant-demo (existing backend Dockerfile, Demo opt-in, loopback 5095, built-in bridge, no volumes/dependencies) and two frontend environment entries. Uses existing smartpark-app project and frontend. Frontend recreation briefly interrupts local UI; other services are untouched by targeted commands.
- Cleanup targets assistant-demo only, restores frontend using base Compose, optionally removes dedicated image without force. No down/prune/remove-orphans/volume deletion. Docker build cache is shared and intentionally not cleaned.
- Validation: Docker Compose 5.6.0 parsed base+overlay. In-memory normalized comparison PASS: four existing backends identical; frontend differs only by two demo variables; networks/volumes identical. No resolved config/secrets printed. git diff --check PASS.
- Actual .env validation blocked by existing missing SMARTPARK_RABBITMQ_PASSWORD. Comparison used child-process-only validation placeholders for required variables; no env file changed and no container built/started/stopped. Image build and Docker runtime smoke remain UNVERIFIED; prior host smoke does not prove Docker runtime.
- Two medium cross-reviewers completed static review: security no findings; behavior no functional findings, identified stale wording about Compose support. Corrected wording to base Compose only and explicitly documented required root-env validation/failure. Neither reviewer ran Docker runtime. Existing production decisions/scope remain unchanged.

<a id="nhat-ky-1-standalone-overview-requested-by-user--2026-11-03"></a>

### Standalone overview requested by user — 2026-11-03
- User explicitly requested one comprehensive self-contained Markdown explaining what/why/where, current status, necessary decisions and full path to completed chatbot; no links to supplementary/existing Markdown.
- Added docs/03-design/ai/assistant-overview-and-roadmap.md in existing AI design directory. This is the requested overview, not a reviewer report or a new implementation approval.
- Consolidates chosen local JWT semantics, Driver FAQ first scope, actor meaning, Account ownership, existing mock vs real provider gap, six ordered milestones, decision owners, acceptance and minimal-impact Docker explanation. Production proposals remain unapproved; no new provider choice made in that documentation turn. Correction below restores existing dual-provider choices from recovery; no live calls or source/config changes.
- Records historical validation with limitations, including frontend harness failures and unverified Docker runtime. Clarifies standalone 5174 proposal was not implemented and broker is not a FAQ dependency.
- Two medium reviewers completed accuracy/completeness review. Security: no findings. Behavior: qualified an overly absolute duplicate-model-call acceptance claim; document now explicitly excludes an exactly-once provider charging guarantee across crash/network unknown outcomes. Behavior reviewer re-read and confirmed correction; finding closed. No separate reports. Self-contained-reference/fence checks and git diff --check PASS; no code tests rerun for documentation-only changes.

<a id="nhat-ky-1-correction-existing-provider-and-knowledge-decisions--2026-11-03"></a>

### Correction: existing provider and knowledge decisions — 2026-11-03
- User corrected assistant's inaccurate claim that provider/model and knowledge had not been chosen/prepared. Read referenced threads 01a19bb0-036d-7c51-bee6-93537cf62c55 and 01a182b4-7f14-73e1-9149-7c1f5df8cd12, plus recovery a9b8c8ef source/session.
- Recovery SESSION-20261028-chatbot-p7-a-resume records explicit user requirement for BOTH Google AI Studio/Gemini and OpenAI on 29/10; GeminiFaqModel/OpenAiFaqModel exist. Historical supported model mapping: gemini-3.8-flash and gpt-5.4-mini-2026-03-17 (Gemini constant, ManagementContracts allowlist, leader report line58). This is recovered configuration evidence, not current provider availability/live acceptance.
- Knowledge exists in recovery: 20 articles, 10 subjects × vi/en, 72 evaluation JSONL cases; p1 README records user content approval28/10, also confirmed in referenced prior chat. Publication metadata remains draft; do not conflate existing content approval with production publication.
- Retrieval/generation code exists (HeadingKnowledgeRetriever, KnowledgeCorpusLoader, FaqGeneration). Restore selectively against baseline; no need to ask user to choose providers or create knowledge again.
- Corrected the requested standalone overview in place. Latest user steering prioritizes meaningful FAQ demo with retrieval/provider/sources before production host/storage completion, without waiving production gates. No implementation/provider calls initiated in this correction.
- Two medium reviews: security clear; behavior found step numbering still reflected old priority. Reordered detailed steps provider before host/storage and removed duplicate future model hookup wording. No new reports. Whitespace and self-contained doc checks performed.

<a id="nhat-ky-1-real-provider-faq-demo-reintegration--2026-11-03"></a>

### Real-provider FAQ demo reintegration — 2026-11-03
- User explicitly instructed continuation after recovery decision correction. Restored 20 original knowledge articles byte-exact; kept draft metadata. Did not restore report files/management/storage or shared auth.
- Added inward grounded reply/source interface and isolated Infrastructure corpus/provider implementation. API selects explicit mock/provider mode; no provider-error fallback. Recovery ideas reused selectively: Content-only loading, locale retrieval, server-owned source IDs, structured responses, fixed official endpoints and no failover. Current retrieval ranks up to3 whole article Content sections lexically; not embedding/vector search or production publication.
- Both adapters implemented (OpenAI Responses store=false, Gemini generateContent/LOW). Official model pages fetched: https://developers.openai.com/api/docs/models/gpt-5.4-mini (exact gpt-5.4-mini-2026-03-17) and https://ai.google.dev/gemini-api/docs/models/gemini-3.8-flash (redirects to Google AI Studio). OpenAI structured-output docs fetched. Gemini structured-output page fetch initially failed; official https://ai.google.dev/api/generate-content fetched successfully, confirming responseFormat.text APPLICATION_JSON/schema. Aligned with recovery REST shape and added request-shape assertions;97tests pass. No live acceptance claimed.
- Backend guards: 20s deadline/128KiB provider-body/2048 output tokens, 2 concurrent dispatches no queue; API provider mode10POST/min process-wide. Simple credential-pattern redaction (not DLP), no cookies/redirects/retries, validated citation IDs. Missing config/upstream failure safe503, unknown mode startup error; no match no provider call. Anonymous demo remains loopback/testing only.
- FE adds explicit reply mode/provider metadata and plain-text source details; 30s timeout, old reset/abort guards preserved. Compose overlay adds backend-only config and read-only knowledge mount; no Dockerfile/shared Compose modifications. Run guide explains secure key entry and mock-vs-provider behavior. No actual .env/key read or provider call; no Docker runtime/build execution.
- Current checks: IoT97 passed; 7FE transport tests passed; FE build passed (existing chunk/mixed-import warnings). One actual-corpus test initially expected 'Cancellation' but real title is 'Cancelling'; assertion corrected, rerun pass.
- Reviews: backend implementation by r1_security, FE/corpus by r1_behavior; r1_security subsequently hit usage limit. Independent backend review r1_behavior and independent backend/FE boundary review chat_review found nonASCII locale heuristic defect; fixed VI-specific detection, actual20article ENcurly/emoji+VI/accentless tests. Model label overflow wrap fixed. Both re-reviewed and closed code findings; tests inspected, not rerun independently. Final config/docs review found missing direct-dotnet key-variable cleanup; added that command beside Docker variable cleanup. No separate reports.
- Final Compose config --quiet PASS using process-only placeholders (no env mutation), git diff --check PASS. Updated existing run guide, API demo appendix and standalone overview current status. No new report. Remaining: Live provider key/quota/data run and browser with real model remain UNVERIFIED; historical frontend full-suite31harness failures are not fixed by this milestone. No database/migration/production auth or revenue scope added.

<a id="nhat-ky-1-10-context-for-next-session"></a>

## 10. Context for Next Session

<a id="nhat-ky-1-admin-settings-integration-checkpoint--2026-11-03"></a>

### Admin Settings integration checkpoint — 2026-11-03
- User approved PostgreSQL IoT + encrypted credentials and JWT option B for Admin. Explained that last-Admin deletion safeguards do not revoke an already-issued JWT; maximum15minute token exposure still applies. No additional permission request needed for this implementation.
- Added Admin-only Settings tab without replacing Account/Interface/Security flows. Supports chatbot enabled/maintenance, Gemini/OpenAI model/enabled/priority and key add/update/rotation/enable/revoke. Uses existing bearer-auth transport, public metadata projection, revision/mutationId, stale-result guards and reload on uncertain write. No credential localStorage or read-back.
- Application management contracts/handlers own authorization and validation; managed generator resolves settings/credentials for each request. Persistence project with baseline Npgsql10.0.3 owns transactional singleton state, credentials and receipts; encrypted secret purpose includes credential version. Additive SQL prepared at scripts/database/migrations/20261103_iot_assistant_management.sql, NOT applied.
- API exposes authenticated GET settings and POST mutations only under opt-in Demo managed mode. Invalid required startup config fails closed. Anonymous demo FAQ remains separate; main dashboard chat widget is not wired to this runtime. No production startup/key-rotation decision implied. Already admitted provider calls may finish after disable/revoke; no automatic failover/retry.
- Data Protection key ring persisted; Windows DPAPI or Linux private certificate required. Overlay adds dedicated key volume and management configuration placeholders, retaining existing shared Compose/Dockerfile. No actual env/secrets read or changed; no DB migration, Docker runtime or provider call executed.
- Files: FE DashboardNavbar/AssistantSettings/assistantAdminApi and scoped CSS/tests; Application Assistant/Management; Infrastructure Assistant/Management; new IoT Persistence project; API management hosting/error/demo integration; solution, project references, env examples and demo overlay. Updated existing scaffold run guide, API appendix and standalone overview. No separate review report.
- Two cross-reviews: r1_behavior reviewed backend and fixed FE maintenance mismatch; chat_review reviewed backend and FE, added8 management tests. Findings fixed: strict JSON numeric handling, UTF-8 media validation, required single-line maintenance input. Test helper naming initially failed CS0542; renamed ActorSource and reran successfully.
- Validation: IoT105pass; focused FE12pass and FE build pass (agent execution, existing bundling warnings). Parent full solution build PASS (one NU1510 redundant baseline DI.Abstractions warning from added framework reference); full solution tests PASS: IoT105 + Payment88 + Facility112 + User218 =523passed,68skipped,0failed. git diff --check PASS with line-ending notices. Prior full FE harness failures remain historical/unfixed; focused passes do not certify all FE.
- [UNVERIFIED] PostgreSQL migration/real transactional concurrency, persistent-key restart/decryption, managed browser end-to-end, live provider key/quota and latest Docker overlay runtime. No claim these were verified with doubles/static review. Next: provision reviewed IoT DB, correct issuer/public key and protected key ring, then smoke Admin save/reload/restart and managed chat/maintenance. Preserve DB/key volume on rollback. Production conversation ownership/storage and main chat widget remain future scope.

- Resume this same session; do not redo R0, restore whole recovery or open separate report files.
- The extra leader decision file is a later explicit user request, an exception to the original no-extra-Markdown constraint.
- Production policy is not approved merely because registration helpers/tests compile or reviewers find no defect.
- Use recovery SHA read-only; one writer per working tree. No commit/deploy/runtime/DB/provider permission implied.
- Keep session active until whole recovery scope is complete.

<a id="nhat-ky-1-local-setup-assistance-interactive-paste-failure--2026-11-03"></a>

### Local setup assistance: interactive paste failure — 2026-11-03
- User reported step 2 failures: interactive `else` submitted separately and Windows PowerShell missing PEM APIs; subsequent screenshot shows the pasted block in reverse line order with continuation prompts. This does not establish successful JWT provisioning.
- Added ignored local helper `.cache/assistant-jwt-local.ps1` to run the previously supplied step 2 from a file in a persistent PowerShell 7.2+ session. Captures Compose config without printing it; reuses/imports the configured key or creates a local key only when absent; refuses mismatched saved/configured keys and never overwrites an existing key file. Exports JWT settings and initializes `assistantDir`/`compose` for subsequent steps. No shared source, env, Compose or auth implementation changed.
- Validation: PowerShell parser PASS; isolated execution with mocked Compose and disposable generated keys PASS for new-key export, reuse, mismatch rejection and original-file preservation. Scratch key/files removed. Actual user JWT/certificate, Docker runtime, DB migration and provider connectivity NOT exercised. No .NET/FE tests rerun for this local PowerShell helper.
- Next: user cancels incomplete input with Ctrl+C and launches bundled PowerShell with `-NoExit -File` pointing at the helper; after `STEP 2 OK`, continue certificate setup in the same session. Keys/config remain local and secrets are not written to the session log.

<a id="nhat-ky-1-local-setup-step-3-certificate-helper--2026-11-03"></a>

### Local setup step 3: certificate helper — 2026-11-03
- User asked to continue step 3. Added ignored `.cache/assistant-certificate-local.ps1` for one-line invocation in the existing PowerShell 7 session. Requires step 2 environment, prompts for hidden certificate password (confirmation for a new file), creates RSA3072 self-signed PFX outside the repo only if absent, verifies private key/password before exporting the password to the current process, and initializes `certFile` for the later Docker copy. Existing certificates are reused; wrong passwords fail without replacing the file. Certificate import uses ephemeral key storage, without Windows certificate-store installation.
- Validation: parser PASS; isolated disposable certificate checks PASS for create, RSA encryption/decryption round trip, unchanged-file reuse, wrong-password rejection/file preservation and unchanged password environment on failure. Scratch files removed. No actual user certificate provisioned, no Docker/DB/provider calls; Linux/Data Protection runtime remains UNVERIFIED. No shared app/config changes or .NET/FE tests needed for this ignored helper.
- Next: user runs the certificate helper, keeps the chosen password and terminal, checks `STEP 3 OK`, then proceeds to the IoT database step. Actual certificate is copied into the Docker key volume at the later provisioning step, not by this helper.

<a id="nhat-ky-1-local-setup-step-5-managed-configuration-helper--2026-11-03"></a>

### Local setup step 5: managed configuration helper — 2026-11-03
- After providing step 4 DB/migration instructions, user requested continuation. No actual migration result was supplied or independently verified. Added ignored `.cache/assistant-managed-config-local.ps1` for step 5: requires prior JWT/certificate environment, captures schema Compose configuration in memory, uses resolved IoT credentials/published port (including shell overrides), builds a safely quoted connection string for Docker Desktop `host.docker.internal` with public search path, and exports managed mode/current-process variables. Validates combined app/overlay with `config --quiet`; rolls back the three changed environment values if validation fails. No containers, DB, env files or shared app configuration changed by helper creation/testing.
- Validation: parser PASS; isolated mocked Compose checks PASS for custom published port, special-character password round trip, managed settings and restoration after configuration failure. Initial harness assertion failed because PowerShell adapted `builder.ConnectionString = value` as a dictionary entry; corrected harness to invoke the .NET setter explicitly, rerun PASS without helper changes. Scratch files removed; user credentials not read. Actual Docker connectivity/DB/provider remain UNVERIFIED; no .NET/FE tests rerun.
- Next: user runs helper in the same terminal, confirms `STEP 5 OK`, then builds Assistant and provisions certificate into its persistent Docker key volume (step 6).

<a id="nhat-ky-1-setup-troubleshooting-userservice-exited-while-user-db-was-stopped--2026-11-03"></a>

### Setup troubleshooting: UserService exited while user-db was stopped — 2026-11-03
- User reported login failure and Docker screenshot showing stopped UserService. Read-only Docker diagnostics initially required escalation for named-pipe access; approved log/state/network reads succeeded. UserService log shows Npgsql DNS failure `Name or service not known` for `user-db:5432`, during Development DataSeeder startup. Actual inventory: user-db stopped for ~2h, UserService exited139, Assistant healthy, shared schema network exists and user-db is absent from its active endpoints. This failure does not establish a JWT problem.
- Earlier instructions omitted verifying the existing UserService DB dependency before app startup. Safe next action for user: start the existing `smartpark-schema-user-db-1`, wait for its health, then start existing `smartpark-app-user-service-1` to retain the currently provisioned JWT configuration. No recreate/reset/migration or credential changes required for this observed DNS failure. No containers started/stopped or DB data queried by the agent during diagnosis. Full login remains UNVERIFIED until DB/UserService restart and browser retry.

<a id="nhat-ky-1-bug-fix-assistant-settings-401-erased-the-application-session--2026-11-03"></a>

### Bug fix: Assistant Settings 401 erased the application session — 2026-11-03
- User reports opening Admin Settings / AI Chatbot redirects to landing and loses session. Confirmed actual Assistant logs repeatedly returning401 on GET `/api/assistant/admin/settings`. Traced real client path: assistantAdminApi uses authApi.request, which cleared access/refresh/expiry and dispatched `sp-auth-expired` for a protected401; AppContext then clears identity and navigates to landing.
- Fixed narrowly: shared request accepts optional `expireSessionOnUnauthorized` (default behavior unchanged); Assistant opts out for its own response only. UserService refresh failures still invalidate the login, refresh/generation guards remain, failed mutations are not retried. Assistant401 now displays a verification error without asserting the application's session expired. Files: FE/src/lib/authApi.ts, FE/src/lib/assistantAdminApi.ts, FE/src/roles/admin/setting/AssistantSettings.tsx, tests/frontend/assistant-admin.test.cjs, existing scaffold guide and this session.
- Read-only runtime diagnosis: RSA keys match; actual UserService Development issuer/audience match Assistant. Running UserService IMAGE was built2026-10-27, Assistant IMAGE2026-11-03. Copied only Infrastructure assembly to ignored `.cache/user-runtime.Infrastructure.dll`; UTF16 literal inspection shows no `account_id` in that old assembly, while current token generator emits it and Assistant requires it. No live user token decoded or synthetic credential sent to running services. Outdated token-issuer image is the identified contract mismatch to correct; rebuild/recreate UserService under the already configured JWT terminal, then re-login. Updated existing guide with these steps and healthy user-db prerequisite. No runtime container restarted, user credentials printed or DB data queried.
- Regression tests now execute Assistant with the REAL shared auth transport: read/mutation401/403/503 preserve storage/events with one dispatch; successful refresh then Assistant401 retains rotated login; UserService refresh401 still clears; late success from a replaced login is rejected. Focused frontend63PASS (admin14, auth42, demo7). FE build PASS with existing chunk/mixed-import warnings.
- Broader auth-context harness initially failed9 at pre-existing missing uiToast mock; temporary mock compatibility probes exposed missing history/useCallback and stale sign-in-vs-landing expectations. Reverted all probe edits: no final auth-context diff or unrelated AppContext behavior change. Existing harness debt remains. No claim entire frontend suite passed.
- .NET build first default invocation failed without diagnostic; retry `dotnet build SmartParking.slnx --no-restore --disable-build-servers -m:1 --nologo` PASS with existing NU1510 warning. Sandboxed full tests hit testhost IPC timeout; stopped that run and reran same no-build/no-restore single-worker command with approved escalation. Full .NET tests PASS: Facility112+IoT105+Payment88+User218=523passed,68skipped,0failed. git diff --check PASS with existing line-ending notices.
- Next: user hard refreshes frontend, builds and recreates only UserService in the same configured PowerShell session, then signs in again and opens AI Chatbot. [UNVERIFIED] live browser after fix, rebuilt UserService against local existing schema, Admin save/provider calls. Do not equate static/image inspection and transport regressions with completed live acceptance.

<a id="nhat-ky-1-pre-flight-rebuilt-userservice-blocked-by-legacy-userdb-schema--2026-11-03"></a>

### Pre-flight: rebuilt UserService blocked by legacy UserDB schema — 2026-11-03
- User rebuilt/recreated UserService; Docker reported Started but process exited139. Latest logs now prove successful DB connection followed by PostgreSQL42703 `column a.role_code does not exist` during DataSeeder startup; user-db health is healthy. This differs from the earlier stopped-DB/DNS error. Prior rebuild instructions lacked schema-compatibility preflight; corrected existing scaffold guide to require read-only canonical verifier before updating runtime and explain healthy != compatible.
- Inspected canonical runner/base/docs read-only: current accounts require direct role_code; base01 is fresh-install only; runner refuses incompatible existing User schema instead of guessing/backfilling roles. No supported automatic legacy migration found in current checkout. Never replay base SQL on existing tables or use global setup -RecreateDb for a User-only repair.
- User preference response: data is disposable test data, may recreate only UserDB AFTER scope confirmation. This is not yet approval to delete/reset. Verified exact target via Docker metadata: container smartpark-schema-user-db-1, database smartpark_user, named volume smartpark-schema_user-schema-data, project smartpark-schema, service user-db. UserService is stopped; other DBs and Assistant key ring must be preserved. Reset loses UserDB users/accounts/sessions and associated test records; IDs referenced by other service fixtures may become stale.
- Concrete proposed scope for confirmation: back up UserDB, replace only the verified UserDB data volume, initialize base01+05.13+05.14+05.15 via canonical Compose init, then start the existing newly built UserService container (preserve JWT configuration) and verify health/login. No schema/data query, backup, reset, stop/start or deletion has been executed by agent. Await explicit confirmation under ai/AGENTS.md destructive-operation rule. No new code/package changes; docs/session only.

<a id="nhat-ky-1-simplest-user-operated-userdb-repair--2026-11-03"></a>

### Simplest user-operated UserDB repair — 2026-11-03
- User asks for the easiest way after clarifying that deleting only a container preserves legacy data and global setup -RecreateDb resets six DBs. Prepared ignored `.cache/reset-userdb-local.ps1` as a one-command, user-operated procedure; no real reset has been run by the agent. Script displays exact data-loss scope and requires typed `RESET USERDB` before any runtime mutation, meeting the pending scope-confirmation gate inside the user's terminal rather than asking another chat question.
- Guards: exact project/service/container labels, verified named UserDB volume only, exclusive volume reference, resolved Compose credentials matching retained UserService config, and immediate target-ID/mount recheck before removal. Captures configuration only in memory. Stops the User API, archives UserDB with pg_dump custom format, verifies archive listing and nonempty local copy outside repo under LOCALAPPDATA/SmartPark/AssistantLocal/Backups BEFORE removing the old container/volume. Canonical User-only up initializes schema, read-only verifier checks it, existing User API container is started to retain JWT settings, and health is polled. Failures stop the procedure; no automatic repeated reset/restore. Old User IDs referenced by other service fixtures can become stale; disclosed before confirmation.
- Added ignored `.cache/check-reset-userdb-local.ps1`: all Docker calls mocked and local backup fixture isolated under workspace then removed. Parser PASS; safety checks PASS for plan/cancel without mutation, wrong-volume rejection, failed-backup rejection, backup-before-removal ordering, exact User-only removal targets and health-success path. Actual backup restore, Docker init, UserDB repair and browser login remain UNVERIFIED. No .NET/source/config/package changes and no full application test rerun for this local helper.
- Next: user runs helper in PowerShell7, reviews scope, types RESET USERDB only if approving test-data deletion, waits for USERDB REPAIR OK, then hard refreshes and signs in again. Keep backup/certificate files. Do not run setup -RecreateDb or prune/down-v.

<a id="nhat-ky-1-demo-faq-failure-diagnosis-current-maintenance-switch--2026-11-03"></a>

### Demo FAQ failure diagnosis: current maintenance switch — 2026-11-03
- User shares demo-page generic failure for the discovery question. Read actual Assistant logs/status with approved escalation: UserDB/UserService/IoTDB/Assistant are healthy; admin settings reads/mutations succeeded200. Earlier message attempts show503 followed by429 after repeated manual sends. Logs sanitize known exception details, so those earlier503s were not individually attributed.
- Sent one approved diagnostic POST with the same non-sensitive FAQ question to localhost5095, received503 `ASSISTANT_MAINTENANCE` with the configured default maintenance message. This proves chatbot is disabled at the time of diagnosis; no provider request was reached by that diagnostic call. Do not infer provider-key/model health from it. Instruct user to enable desired key/provider and Accept new FAQ requests, Save configuration, then wait for any rate-limit window and send once. Do not toggle Admin settings on the user's behalf or fabricate an Admin token.
- No code/config/runtime changes or DB access by agent. Current source already displays recognized maintenance503 messages; generic screenshot may reflect an earlier429/other error. Browser/provider acceptance remains UNVERIFIED until user enables chat and tests again.

<a id="nhat-ky-1-enabled-gemini-faq-safe-provider-diagnostics-and-observed-upstream503--2026-11-03"></a>

### Enabled Gemini FAQ: safe provider diagnostics and observed upstream503 — 2026-11-03
- User clarified Settings saves succeed but demo still fails, provider Gemini and model gemini-3.8-flash. Actual admin mutations returned200; later sends showed503 after ~6s and20s. One diagnostic FAQ POST returned MODEL_UNAVAILABLE after22.2s; no maintenance. Container unauthenticated HTTPS HEAD checks reached Google (404 root) and OpenAI (421 root), showing basic connectivity, not provider-key validity. No provider keys read from DB or requested in chat.
- Verified official Google model/reference pages: gemini-3.8-flash exists; GenerateContent supports generationConfig.responseFormat.text APPLICATION_JSON/schema and thinkingConfig LOW. No speculative model switch/request-shape change. Sources: https://ai.google.dev/gemini-api/docs/models/gemini-3.8-flash ; https://ai.google.dev/api/generate-content ; https://ai.google.dev/gemini-api/docs/generate-content/api-errors .
- Added bounded failure enum and optional numeric provider status to inward DemoGroundedUnavailableException; Infrastructure distinguishes busy/config/knowledge/network/timeout/provider rejection/oversize/invalid response without retaining raw exception or upstream body. Existing public503 MODEL_UNAVAILABLE envelope and20s deadline unchanged. API logs only failure enum, numeric status and trace ID. No retry/failover, key or paid-model settings changed. Extended generator/error tests for400/403/404, network/timeout sanitization and public-vs-log diagnostic separation; replaced a potentially flaky numeric-substring assertion with JSON field absence checks.
- Tests: IoT111PASS after final test edit; full solution build PASS (existing NU1510 warning). Prior full backend523/68skip remains historical; no claim new full backend suite run this turn. Existing fake provider/citation tests remain. Updated same scaffold guide; no separate report.
- Applied diagnostics to local runtime with approved escalation: captured EXISTING Assistant container env into process memory only, mapped the same values to Compose interpolation, config --quiet, built image and recreated ONLY assistant-demo using --no-deps --no-build. Preserved named key ring volume, DB/certificate/settings and other services. No raw docker config/secret output, no new Admin mutation.
- One post-update diagnostic FAQ POST reached generation and returned503 MODEL_UNAVAILABLE after8.7s. Matching log: Failure=ProviderRejected, ProviderStatus=503, trace=e583c056bbf6468d8d04d9cd695e3484. This establishes an HTTP503 from the selected upstream, not a key/quota diagnosis or successful answer. Given user-reported Gemini config, Google's official guide describes503 as temporary unavailability/capacity. No successful live generation yet; no more paid test calls automatically. Next: wait and manually send once; optionally user can explicitly choose an already-configured alternative provider. Do not turn transient failure into mock success or repeatedly resubmit.

<a id="nhat-ky-1-direct-google-reproduction-with-user-provided-key--2026-11-03"></a>

### Direct Google reproduction with user-provided key — 2026-11-03
- User explicitly supplied a Google AI Studio key and sample GenerateContent request for gemini-flash-latest and authorized testing it, reporting the same key is used in SmartParking. No key value/prefix/fingerprint is recorded here or in any repo file. Initial non-interactive stdin attempt received EOF and made no request. Used a hidden SecureString prompt in a PTY (masked input), passed the key only in the x-goog-api-key HTTP header, kept it in process memory and cleared references on exit; no key in shell command/history/output or saved files.
- Made exactly two direct Google calls with the same minimal sample contents (public AI explanation prompt), once with gemini-flash-latest and once with gemini-3.8-flash. Both returned HTTP503, error.status UNAVAILABLE and provider message saying the model is experiencing high demand. Timings23.4s and5.8s respectively. Responses were read directly from Google, bypassing SmartParking, with redirects/cookies disabled. No successful generation and no invalid-key response observed; do not claim this proves key validity/account entitlement. Alias retry did not resolve this observed upstream failure.
- Official model docs https://ai.google.dev/gemini-api/docs/models confirm -latest aliases are dynamic; no fixed alias-to-version assumption made. Existing official503 troubleshooting interpretation remains supported. No application/config/runtime/DB change for this reproduction; no more model calls needed. User-facing recommendation: wait before one manual retry; user should rotate the key disclosed in chat. Do not revoke or replace it without authorization.

<a id="nhat-ky-1-user-requested-google-model-sweep--2026-11-03"></a>

### User-requested Google model sweep — 2026-11-03
- User explicitly asked to try all Google models. Scoped announced work to text generation for the existing chatbot. Actual ListModels returned60 entries; tested all29 entries advertising generateContent after excluding image/nano-banana/TTS/transcribe/music types. Remaining31 are documented in the result artifact with their methods and exclusion reason; this is not a claim to test image/audio/video/live/embedding endpoints or access to every listed model.
- Key supplied only to hidden prompts, held in process memory, transmitted only to Google in header; never saved/printed in scripts/results/session. Added ignored `.cache/google-model-check.ps1` and sanitized `.cache/google-model-check-results.json`. Sweep uses synthetic prompt 'Reply with just OK.', maxOutputTokens64, three concurrent requests,30s timeout; no automatic retries. A six-model pilot had four result-formatting errors on absent candidate arrays; corrected result collection before full29 sweep. Full saved results retain actual HTTP codes and errors, not pilot formatter failures.
- Full29 results: HTTP200=7 (6STOP; gemini-3.5-flash returned MAX_TOKENS with no text under the deliberately small64token budget),429=10 (provider messages report free-tier limit0 on those models),503=5 (gemini-flash-latest, gemini-3.1-flash-lite/preview,3.7,3.8),404=3 (2.5flash/pro/flash-lite unavailable to new users per API),400=3 (Antigravity models require Interactions API), transport/timeout=1 (gemma4-31b, SocketException after30s).
- Successful complete text responses: gemini-3.6-flash (OK), gemini-3.5-flash-lite (OK.), gemini-flash-lite-latest ->3.5flash-lite (OK), gemini-3-flash-preview (OK), gemini-robotics-er-2-preview (OK), gemma4-26b-a4b-it (text, but not a recommendation for SmartParking). Observed gemini-3.5-flash resolves to3.6 in this test; aliases/availability are time/key-specific, not permanent mapping facts.
- Additional repo-content fixture was rejected by automatic approval review because transmitting repository system instructions/knowledge to Google was not specifically authorized. Did not execute or bypass that egress. Used a safer wholly artificial prompt/schema (answer/refs), LOW thinking, responseFormat APPLICATION_JSON and2048max tokens instead: gemini-3.6-flash returned200, STOP, valid JSON {answer:OK, refs:[sample-1]} in1.9s. Sanitized artifact `.cache/google-structured-format-check.json`. This proves format support with synthetic data, not full SmartParking RAG/browser acceptance. No approval needed for additional repo egress because it was abandoned as outside required model testing; ask explicitly if later pursuing that separate test.
- Recommended next user action: manually change Gemini model to gemini-3.6-flash in Admin Settings, Save configuration, then send one demo FAQ. No Admin setting/default/provider/runtime/DB changed by this sweep. Existing application tests not rerun for diagnostics-only artifacts/session update. git diff --check PASS. Keep key rotation recommendation; do not revoke key autonomously.

<a id="nhat-ky-1-floating-dashboard-chat-connected-to-the-existing-local-faq-api--2026-11-03"></a>

### Floating dashboard chat connected to the existing local FAQ API — 2026-11-03
- User reports the demo is now working and requests using it in the pictured frontend chat box. Continued on branch AI-ChatBot, HEAD78336604fbe1adc3c3a685e0165a5253c3deca6c; extensive pre-existing changes preserved. Re-read router/shared coding convention/FE guide and referenced recovery thread. Scope is reusing the existing public FAQ transport and managed settings in the current local preview, not exposing a new production anonymous endpoint or introducing account/business data access.
- Changed FE/src/components/chat/FloatingChatbot.tsx from getMockChatReply to existing sendDemoMessage. Call path: widget -> assistantDemoApi -> POST /api/demo/assistant/messages -> existing managed generator/provider configuration. Request contains only current question, no role/account/token/history; no session/auth transport changes. Development + VITE_ASSISTANT_DEMO_ENABLED guard retained for this local integration; otherwise composer disabled with visible availability notice. No config, package, backend, credential or container mutation.
- Preserved widget positioning/dragging/launcher/style. Added public FAQ/privacy/no-history notice, relevant public FAQ suggestions, actual AI/simulated mode + provider/model metadata, backend notice, expandable plain-text sources, per-turn explicit errors and manual retry without duplicate user bubbles. New/role change/unmount abort in-flight work and revision guard rejects late results. Max input aligned to existing API4000 limit. No automatic retry/mock fallback.
- Added tests/frontend/floating-chatbot.test.cjs with real component and real transport under deterministic hooks: one-dispatch pending guard, public-only request, plain-text sources,401/429/503 error/manual retry, reset stale-result race, role change/unmount cancellation, production/disabled gate, missing config. Initial new harness failed8 due recursive traversal default argument re-rendering absent children (test-only bug); fixed traversal, all8PASS. Existing focused auth/admin/demo63PASS in same initial run. No claim whole frontend suite passed; prior auth-context harness debt remains outside scope.
- FE npm run build PASS with existing chunk/mixed-import warnings. Full dotnet build SmartParking.slnx --no-restore --disable-build-servers -m:1 --nologo PASS,0errors, existing NU1510 warning. No backend source changed or backend tests rerun this milestone. git diff --check PASS (existing LF/CRLF notices).
- Runtime read-only smoke: HTTP GET Vite-served component confirms sendDemoMessage present, getMockChatReply absent, preview flag true, API URL http://localhost:5095. This verifies current bind-mounted frontend serves updated source without rebuilding/restarting Docker. Browser inventory exposes only isolated IAB with no tabs, no connected user login tab; no UI authentication attempted, no provider call sent. [UNVERIFIED] visual desktop/mobile browser QA and a live provider reply inside dashboard widget. Existing user-reported successful demo is not claimed as our widget end-to-end verification.
- Updated existing chatbot-scaffold.md with widget setup/limits and corrected stale 'widget not connected' statement. Next: user refreshes dashboard and asks one general FAQ in the floating widget; same saved Gemini/model configuration is reused. Production integration/history/business data remain outside this request.
- Final focused frontend rerun after fixing harness:71PASS,0fail (widget8 + demo7 + admin14 + auth42). Final git diff --check PASS.

<a id="nhat-ky-1-approved-single-vietnamese-knowledge-document--initialization-2026-11-04"></a>

### Approved single Vietnamese knowledge document — initialization 2026-11-04
- User approved consolidating the bilingual files into one maintainable Vietnamese Markdown and answering English questions from those sources; explicitly requests implementation followed by review. Continue same branch/HEAD and preserve existing work. Read router, coding convention, workflow, architecture/AI authority boundaries and current corpus/generator/tests before editing.
- Scope: one canonical smartpark-knowledge.md in the existing mounted knowledge directory, stable per-section source IDs, document version, Vietnamese policy content with retained provenance outside ingested content, short bilingual search terms instead of duplicate translated policies. Replace locale-filtered retrieval with cross-language keyword/phrase matching; keep bounded top3 source context and validated citations. Existing generator prompt already supports question-language answers; make source/answer language and preservation of numbers/conditions explicit. No separate paid translation call or dependency.
- Convenience: reload the bounded document for each new question (including same generator instance) so content edits do not require restart; malformed/missing content fails safely rather than silently using stale policy. Initial deployed binary still requires a one-time Assistant rebuild. Existing read-only directory mount stays unchanged. No DB/API/public-auth/frontend/provider-setting change and no runtime restart or live provider call planned for this code task.
- Validation plan: content/provenance preservation during consolidation, synthetic provider and actual-corpus bilingual retrieval cases, section parsing/IDs/size bounds, reload/error recovery and no-spend no-match; focused IoT tests and solution build. Review resulting changes after implementation, fix findings, then record actual outcomes here. [UNVERIFIED] until checks complete.

<a id="nhat-ky-1-single-file-knowledge-implementation-and-review--2026-11-04"></a>

### Single-file knowledge implementation and review — 2026-11-04
- Replaced the20 runtime Markdown documents (10 subjects x vi/en) with docs/03-design/ai/p1/knowledge/smartpark-knowledge.md, document version0.2.0,10 Vietnamese sections. Kept stable article IDs and all10 provenance blocks; short bilingual search aliases are editing/search metadata, not duplicated policy content. The original20 documents were copied to ignored .cache/knowledge-before-consolidation.json before consolidation; exact-target removal guarded to this directory and known legacy filenames. Content comparison PASS:9 sections unchanged verbatim; overview paragraph intentionally corrected to describe current stateless local FAQ instead of falsely claiming conversation-history support. All numeric/conditional business-policy paragraphs retained. No source content/provenance sent externally.
- DemoKnowledgeCorpus now reads only the canonical filename, parses document metadata + per-heading sections, validates duplicate/invalid IDs and structure/UTF8/size limits (256KiB/file,1..100sections,16000contentchars,255titlechars, bounded aliases). Only Nội dung reaches the provider/citations; preface/editorial notes/search terms do not. Known notes heading is explicit; an unexpected level3 content heading fails instead of silently losing later policy conditions. Level4+ headings supported. Existing mounted directory/environment/API response contract unchanged.
- Retrieval uses phrase aliases + exact token scoring across Vietnamese sources for both languages, no locale filter or translated-policy copy, max3sources and deterministic ties. Maintains accents when supplied (including decomposed Unicode), falls back to unsigned matching for unsigned input. Answer language is separate, defaults Vietnamese, with English question cues; model is instructed to answer question language from Vietnamese sources and preserve numbers/currencies/dates/units/conditions/exceptions/configurable defaults. No paid translation stage, automatic retry, provider-setting change, new package or DB change. No-match response localized without calling a model.
- Removed process-lifetime Lazy corpus: each question reads the bounded document afresh; same generator sees saved edits/version changes without restart. A missing/malformed file fails before model dispatch and never reuses stale knowledge; later corrected saves recover. In-flight replies retain the exact source snapshot admitted before an edit, subsequent replies use the new snapshot.
- Post-implementation self-review and failing-case fixes: (1) unsigned-only normalization confused “báo mất” with “bảo mật”; fixed accent-aware matching and added NFC/NFD regression cases; (2) lost-ticket English question ranked Support first; added specific natural-language alias in the same file; (3) unexpected content heading could truncate conditions; changed to explicit fail-safe validation; (4) overview claimed unsupported history; clarified current local behavior. All findings closed after source review and final regression run. No separate review report or sub-agent requested/used.
- New DemoKnowledgeCorpusTests plus adapted existing generator tests exercise actual single-file corpus in both languages (including current widget suggestions), public-source isolation for both HTTP provider formats, no-match/no-spend, parsing/UTF8/BOM/CRLF/size/ID failures, file reload/recovery and concurrent-edit source snapshots. Initial sandbox testhost stalled as seen historically; interrupted and reran outside sandbox with approved IPC escalation, using fake HTTP only. First actual run161PASS/2FAIL exposed the two ranking findings; after fixes166PASS; final added Unicode/snapshot/widget-regression cases169PASS,0fail,0skip. Full solution build PASS,0errors, existing NU1510 warning. No frontend source/test changes this milestone or claim of new full frontend/backend suite run.
- Updated existing scaffold guide and overview with canonical file/editing instructions, metadata limits, bilingual retrieval/translation limits, no-restart content updates and one-time binary upgrade requirement. git diff --check PASS (existing line-ending notices). No commit/push or unrelated changes reverted.
- Runtime check: initial inspect could not reach Docker; follow-up docker ps reports dockerDesktopLinuxEngine named pipe absent. This is a stopped/unavailable Docker engine, not proof the old container was deleted. No Docker start/build/recreate or live provider call performed this turn. [UNVERIFIED] new loader in the running container and actual English translation quality. The old deployed reader cannot load the consolidated format until Assistant is rebuilt/recreated once; Docker must be running first. Next: once user starts Docker Desktop, apply only assistant-demo using retained current JWT/DB/certificate/provider config, keep existing key volume/DB, then verify one local FAQ in each language. Future content-only edits need no rebuild after that upgrade. Session stays active for broader reintegration/runtime work; this implementation/review milestone is complete.
- Final review also expanded English output-language cues for short plural questions (Payments?/Refunds?) and added localized no-match regressions. Final IoT run171PASS,0fail,0skip after recompiling affected projects; prior169 result superseded. No additional live calls or runtime changes. Final diff whitespace check PASS.

<a id="nhat-ky-1-runtime-follow-up-knowledge-reader-mismatch--preflight-2026-11-04"></a>

### Runtime follow-up: knowledge reader mismatch — preflight 2026-11-04
- User now reports no answers while testing. Docker is available again. Logs show fast503 Failure=Knowledge with no provider status, followed by429 after repeated sends; Admin settings200 and health204 still work. Container0d6fb8cc22d7 uses image created2026-11-03, while knowledge format changed04/11. Its read-only host-directory mount contains the new canonical file; deployed binary predates the new loader. This is a runtime/source mismatch, not evidence of a Gemini key failure. Earlier offline171PASS does not upgrade a Docker image.
- Scoped repair under user's troubleshooting request: build and recreate only existing smartpark-app/assistant-demo with exactly its current environment preserved in memory, unchanged knowledge mount and smartpark-app_assistant-management-keys volume. Validate resolved target environment/mounts/network/published port before mutation, check original container ID again before recreation. No DB reset/migration, provider setting/Admin mutation, .env edit, frontend/other-service restart, or secret output. After upgrade validate health, new binary, and one no-match question that loads the actual corpus without spending a model call. Prior full knowledge-content egress restriction still respected unless explicit approval authorizes a live sourced-provider test.
- Added ignored local .cache/refresh-assistant-knowledge-local.ps1 (no embedded secrets): parser PASS; captures existing environment only in process memory, maps the same values into Compose interpolation, validates every resolved target env value plus bridge/loopback5095/knowledge bind/key volume, builds only Assistant, rechecks original ID, then up --no-deps --no-build --wait for only assistant-demo. Restores caller process environment in finally. Executed successfully under approved escalation; Release image built with existing NU1510 warning, target recreated healthy, post-update env/key-volume comparison PASS. No backend/FE source changed in this repair, no unrelated container targeted. Does not require the user to re-enter JWT/certificate/API key or reset settings/DB.
- Runtime validation PASS: ready200 and two deliberately unrelated no-match POSTs200, no sources and localized English message; generator's no-match branch loads actual canonical file before returning and performs no provider generation. Second no-match used to read public provider/model metadata (gemini/gemini-3.6-flash). Copied deployed Infrastructure DLL into ignored cache and verified canonical filename in UTF16 user-string heap with both byte alignments; new reader confirmed. Earlier pre-upgrade single-alignment absence check alone was not conclusive; image creation time plus old-runtime Knowledge503 provided mismatch evidence, and deployed new binary + parsing200 confirm repair.
- First proposed real FAQ POST was rejected by automatic approval review because it would send internal knowledge to an external provider without explicit payload/destination approval. It did NOT execute. Reported the rejection, did not bypass; asked specifically to send exactly one named booking question and up to3 relevant Vietnamese source sections to Google Gemini3.6 via generativelanguage.googleapis.com, excluding login token/history. User explicitly answered “Cho phép kiểm thử 1 câu”. Executed exactly that one sourced POST after approval, no retry or alternate payload/provider call.
- Actual sourced result: HTTP503 MODEL_UNAVAILABLE after16.9s, trace13df074694df4588a4a5a806c35c0f6d. Matching safe log Failure=ProviderRejected, ProviderStatus=503; no Knowledge failure. Thus deployed file-reader mismatch is fixed, but this one real generation remains unsuccessful due to Google's503 response. Provider/model/key/Admin priority unchanged. Current official Google troubleshooting https://aistudio.google.com/docs/troubleshooting treats503 as transient and recommends spaced retries/backoff; no automatic retry added or further paid call made under the one-call authorization. Do not claim live FAQ or translation acceptance succeeded, and do not conflate API health/no-match200 with model success.
- Current handoff: Assistant healthy/new reader applied and settings preserved; user can manually retry later or explicitly select another model in Settings. Repeated initial tests had also hit local429, now recreated limiter has only the diagnostic requests. No new unit/build suite rerun for runtime-only repair; prior171 IoT tests remain historical code validation. Final git diff --check PASS; live generation success remains unverified/unsatisfied in this turn.

<a id="nhat-ky-1-requested-deep-reviewfix-then-subagent-review--initialization-2026-11-04"></a>

### Requested deep review/fix then subagent review — initialization 2026-11-04
- User corrected interrupted request to explicitly ask main agent review/fix first, THEN create a subagent for independent review. No tool/process started in the aborted turn. Current branch/HEAD and extensive existing work reconciled; current Assistant healthy. Last sourced call still definitively upstream503, not Knowledge. Previous one-call external payload permission is consumed; no further live provider generation authorized/planned here.
- Concrete code findings: default JsonSerializer escapes Vietnamese inside the JSON string used as model text, so after outer HTTP JSON is decoded the prompt still contains literal Unicode escapes; correct by serializing model input with real Unicode characters while preserving JSON/HTML-sensitive escaping. Official Gemini troubleshooting recommends actual UTF8 in structured prompts and marks candidateCount unsupported on Gemini3/4; remove this redundant setting (default single candidate), keep current responseFormat/schema and thinking level. Reference https://aistudio.google.com/docs/troubleshooting and https://aistudio.google.com/api-reference/generate-content . These issues are not proof of the observed503 cause; do not claim reducing bytes guarantees upstream availability.
- Also repair generic error reporting: currently knowledge/timeout/upstream/output failures collapse to one message and FE hides even sanitized backend errors, making unrelated outages look identical. Reuse established generation error vocabulary where appropriate, preserve503 semantics/safe envelope/auth isolation and explicit-only retry. Add focused transport/error/UI tests; no automatic retry/failover, model/key/priority/cost change, schema migration or package addition. After implementation/tests, spawn a read-only independent reviewer as requested, address findings and record actual acceptance limits in this session.

<a id="nhat-ky-1-deep-reviewfix-and-independent-review-results--2026-11-04"></a>

### Deep review/fix and independent review results — 2026-11-04
- Reproduction: extended the real fake-HTTP request test to inspect text after outer envelope decoding; both Gemini/OpenAI cases FAILED before fix because literal Vietnamese was absent (escaped inner JSON). Fixed ModelInputJson with JavaScriptEncoder.Create(UnicodeRanges.All), retaining normal JSON/HTML-sensitive escaping, without changing global HTTP/FE serialization. Vietnamese characters now remain readable model text; added round-trip tests for quotes/newlines/backslashes/markup and a byte-size comparison against default escaped serialization. Removed explicit candidateCount from Gemini generationConfig, default remains one result. Existing schema/thinking/2048output/20s deadline, source validation and no-retry semantics unchanged.
- Added safe API generation category mapping using established vocabulary: RETRIEVAL_UNAVAILABLE, ASSISTANT_NOT_CONFIGURED, MODEL_TIMEOUT, INVALID_MODEL_OUTPUT and MODEL_UNAVAILABLE, all503. Upstream401/403/429 stay generation503, never authentication401/logout. Messages static; no raw provider error/failure enum/status/secret serialized. Frontend maps allowlisted codes to Vietnamese guidance and appends only a safe bounded trace ID; unknown codes remain generic, raw error messages hidden except existing maintenance contract. Local429 now clearly asks user to wait. No automatic resend, alternate model/key, or authenticated fetch introduced.
- Tests: IoT187PASS,0fail; focused FE79PASS,0fail (demo15 + widget8 + admin14 + auth42). Solution build PASS0errors with existing NU1510 warning; FE build PASS with existing chunk/mixed-import warnings. Existing API missing-config integration test updated to precise new code and retains rate limit test; provider503 explicitly included in one-call/no-fallback test. No full unrelated suites rerun. Current source fixes improve request correctness and diagnostic usability but do not prove either encoding or candidateCount caused the observed upstream503, nor guarantee provider recovery.
- User-authorized subagent /root/assistant_fix_review spawned AFTER implementation for read-only independent review of generator/corpus/API/errors/FE/tests. Reviewer found no actionable code defect; one P3 canonical API contract drift (old all-errors MODEL_UNAVAILABLE text). Updated existing iot-assistant-p0-api-design.md demo extension with exact categories/single-file semantics/503/auth safety/manual retry and example; reviewer re-read and explicitly closed P3, no remaining findings. Reviewer performed static inspection only, no independent test/build/runtime/provider calls; validation counts above are main-agent results. No separate review Markdown, no secret delegation.
- Updated scaffold and canonical API extension to match implementation. Runtime deployment next: use existing guarded ignored local refresh helper, preserving environment/knowledge/key volume and updating only Assistant; verify new binary and public no-match flow without a provider call. Consumed previous one-call knowledge egress authorization remains respected. Live generation after this code change remains UNVERIFIED; upstream503 may still require provider recovery or an explicit operator model selection.
- Deployment completed with approved escalation using guarded refresh helper: built Release and recreated ONLY Assistant, healthy; target env and key volume post-comparison PASS, no .env/DB/provider/model change. Runtime ready200 and one no-match200 confirmed actual corpus parsing without model dispatch. Copied deployed Infrastructure DLL to ignored cache and confirmed new ModelInputJson field in metadata; live Vite-served assistantDemoApi includes new error categories/trace handling. Frontend container not restarted; bind-mounted Vite serves changes.
- After concrete implementation, independent review and deployment passed, requested fresh explicit authorization for exactly one named booking FAQ + up to3 related source sections to Google Gemini3.6. User chose “Cho phép kiểm thử thêm 1 câu”. Executed exactly one POST, no retry: HTTP200 success=true in4.4s, provider=gemini, model=gemini-3.6-flash, tracefc3d0756e20a43e78eb6dfa43dab8baa. Actual reply lists seven booking steps and returns validated booking-guide source version0.2.0. No login token/history transmitted. This is the first successful live sourced FAQ verification for the new single-file knowledge + revised request. Do not infer that encoding/candidateCount alone caused previous503 or that one success guarantees ongoing Google capacity; English translation quality/full corpus evaluation/browser visual QA still unverified.
- Requested review/fix/subagent-review milestone complete: concrete defects fixed, reviewer finding closed, targeted187NET+79FE tests and both builds passed, current runtime upgraded and one permitted real sourced answer succeeded. No commit/push, unrelated changes preserved, final git diff --check PASS. Broader reintegration session remains active for its separate production/history/auth/evaluation scope.

<a id="nhat-ky-1-screenshot-follow-up-out-of-topic-message-becomes-invalid-output--initialization-2026-11-04"></a>

### Screenshot follow-up: out-of-topic message becomes invalid output — initialization 2026-11-04
- User screenshot confirms successful sourced booking FAQ, then unrelated “buồn ngủ quá bạn eie” results in INVALID_MODEL_OUTPUT. Safe log for trace41e937035fad4d71b71337dafac9b3c3 confirms InvalidResponse after2.8s (not provider503 or Knowledge); discarded raw output does not establish the exact invalid field. Review finds generic Vietnamese pronouns such as “bạn” count as content evidence and can select unrelated articles. Prompt demands1..3citations while schema allows an empty array and backend throws on it, so a legitimate unsupported-question response may become a technical error.
- Plan: reproduce actual-corpus chit-chat false positives offline, filter conversational filler from retrieval, and make explicit empty sourceIds a controlled no-answer outcome: discard the model's uncited reply and return the same deterministic FAQ-boundary message as no retrieval match. Missing/malformed/unknown/duplicate source IDs remain errors; never turn uncited business claims into accepted answers. Clarify prompt/schema0..3 and plain-text/no-Markdown output. No new open-domain/medical advice, retry, provider/model setting or history feature. Keep previous one-call permissions consumed; reproduce screenshot via no-provider branch after unit proof and deploy only Assistant with retained environment/volumes. Continue prior user-requested independent review via the same reviewer after implementation.
- Reproduction initially3FAIL/1PASS on actual-corpus chitchat tests: screenshot message, “mình đang buồn quá”, “bạn giúp mình với” all dispatched unrelated sources via fake HTTP; English long chitchat already skipped. Added generic VI/EN conversational stopwords and short English output-language cues. No topical aliases or business policy content changed. Updated no-match response to a friendly fixed FAQ scope prompt in Vietnamese/English.
- Explicit empty citation array is now a no-answer after all existing JSON/type/length/duplicate/unknown-ID validation; raw model reply is discarded completely and replaced by the same fixed scope prompt. Prompt no longer forces irrelevant citations:0..3IDs, empty only when unsupported; asks no Markdown emphasis/code fences. Wire schema already allowed empty arrays, so no new schema keyword/response field required. No source-free model advice/business action claim accepted. Missing/null/wrong-type IDs, null/unknown IDs, duplicates, blank reply and malformed JSON still produce INVALID_MODEL_OUTPUT. Added regression responses claiming confirmed booking/charged payment with[]: such claims never surface. No auto retry/fallback or second provider call.
- Final validation: IoT201PASS,0fail,0skip; solution build PASS0errors, only existing NU1510 warning. Previous200 was before final short-English case. All existing actual-corpus bilingual ranking and citation tests still pass. FE unchanged; no unnecessary FE build/test repeat. New test failure assertion projects only a marker to avoid dumping full knowledge into failure output; introduced analyzer warning removed.
- Same user-authorized reviewer assistant_fix_review performed read-only independent review after implementation: no code findings; P3 doc claim 'No-source result never calls upstream' contradicted new post-dispatch no-answer branch. Corrected canonical API wording to 'No retrieval match'; reviewer rechecked, explicitly closed P3 and found no remaining issue, including English cue delta. Updated scaffold to describe no-answer and retained strict malformed-citation failures. Reviewer ran no tests/runtime/provider calls; validation above is main-agent evidence. Screenshot's exact malformed field remains unknown because raw upstream output is deliberately not retained.
- Applying only the updated Assistant with the existing guarded local refresh helper, preserving settings/JWT/DB/certificate/key volume; planned runtime check posts the exact screenshot chitchat and an English variant, both proven zero-dispatch by actual-corpus tests. No new sourced/live-provider test under exhausted one-call approvals, and no open-domain chat behavior added.
- Guarded deployment completed: only Assistant rebuilt/recreated, healthy; post-env/key-volume comparison PASS, no other service/DB/config targeted. Actual API regression PASS: exact screenshot text returns200 success with fixed Vietnamese FAQ-boundary reply and sources0 (tracee9952eaade484e768240a432d96308fa); “I'm sleepy” returns200 with English boundary/sources0 (trace9cfb593c84c04c74a24d1779b5a0fd56). Both input/corpus combinations are covered by zero-dispatch fake-handler tests; no Google generation or additional source-content egress performed. Existing real sourced FAQ success from prior milestone remains historical; no new live-provider acceptance claim this turn. Screenshot error handling milestone complete; user may manually retry the failed turn. Final git diff --check PASS; no commit/push or unrelated changes reverted.

<a id="nhat-ky-1-customer-reliability-concern--2026-11-04"></a>

### Customer reliability concern — 2026-11-04
- User screenshot asks to book a car slot05/11/2026 11:00–12:00; sees a provider/model Settings instruction. Safe log for trace95a5b514b7854c7cbcd8e82a76ccbb05 confirms ProviderRejected/503 after3.3s, with more recent503s too. Previous one successful live FAQ did not establish reliable ongoing provider service. Current widget is still local FAQ, not a reservation executor; cannot claim a slot has been booked or available from this message. Read actual DriverDashboard navigation and existing scaffold handoff before choosing changes.
- Immediate implementation within established UI workflow: public error messages no longer ask customers to configure keys/providers/Settings. Driver-only error action 'Find parking & book directly' uses the existing sp:dashboard-nav/find event already used by DashboardNavbar, then closes the chat. Existing DriverDashboard listener opens home/find; normal form/data/authorization/confirmation still owns booking. No AI call, write, availability assertion, automatic draft/date extraction or extra retry triggered by CTA. Other roles do not get Driver action. Frontend regression81PASS including exact event/role/call-count/close behavior; independent existing reviewer rechecking read-only. No backend/provider/config/runtime mutation for this immediate UX repair.
- PROPOSED next resilience strategy (not silently implemented; shared coding direction gate applies): on an eligible transient AI failure, display clearly labeled source-backed knowledge guidance with stable citations instead of losing all help; never label deterministic document excerpts as AI generation, never synthesize current availability/prices/account state, never fall back on missing/malformed knowledge or bypass invalid-output/guardrail checks. Booking/navigation remains available through the normal UI independent of Gemini. Option A: existing single model attempt then document guidance, no added model spend. Option B: at most one additional attempt only on explicit eligible HTTP transient rejection within remaining20s deadline, then same document guidance; max2model calls/question, no retry on unknown outcome/auth/config/invalid output, no provider/key/model switching. Could use a short provider outage circuit after repeated failures to avoid repeatedly waiting on unavailable provider; thresholds/test expectations must be made concrete before implementation. These change earlier no-fallback/no-auto-retry contract, response mode/UI labels and failure/cost behavior, so require explicit direction approval rather than presenting them as already authorized code fixes.
- Reviewer found P2 in immediate CTA: find navigation clears bookingLot and unmounts an already-open BookingFlow, losing unsaved slot/vehicle/date/payment selections. Fixed before handoff: DriverDashboard supplies bookingInProgress; CTA says Continue booking and only closes chat while a draft is open, with no navigation event. Without an active booking it opens existing find flow as intended. Added regression asserting zero navigation/call replay for the in-progress path. No booking state write or submission added.
- Immediate UX repair validation complete: focused FE82PASS,0fail, FE build PASS after final P2 fix; required solution build PASS0errors with existing NU1510 warning. Reviewer rechecked prop wiring and no-navigation branch and explicitly closed P2, no remaining findings. Read-only runtime GETs confirm Vite serves direct-flow CTA, Continue booking, parent draft flag and removal of Settings/provider instruction. No live UI click/browser visual assertion claimed. No provider call, transaction, backend mutation or container restart in this milestone. Scaffold documents scope and preserved booking draft.
- Concrete proposed resilience approval target: eligible network/timeout/busy or upstream429/502/503/504 failures may return a new clearly labeled knowledge mode with actual source content and citations (not a generated answer or stale/guessed business state); invalid corpus/config/auth/invalid output remains a visible failure. OptionA keeps one provider attempt/question and no extra spend; OptionB permits at most one extra attempt only after explicit transient HTTP rejection, within existing20s total deadline, max2calls/question. No unknown-outcome retry or provider/key/model switching. Both preserve normal form confirmation and existing draft, and keep detailed errors in logs/support info. New result mode/fallback and any extra-spend retry require explicit approval under coding direction gate; this is not yet implemented or production acceptance. Existing local opt-in/auth/publication limits remain unchanged.
- Requested explicit user choice through async input: knowledge-only degraded guidance (recommended, no additional model calls) versus one bounded extra retry then guidance (max2calls/question). Explained and linked exact shared coding direction-gate requirement. No answer received during60s wait; no dependent fallback/retry code implemented and no extra provider test. Immediate customer navigation/message repair is complete; next action is user approval of the concrete resilience contract. Final whitespace check PASS.

<a id="nhat-ky-1-user-clarifies-intended-backup-api-behavior--approved-direction-2026-11-04"></a>

### User clarifies intended backup API behavior — approved direction 2026-11-04
- User explicitly explains original intention: configure2–3backup APIs, automatically switch when an API fails, and/or use knowledge fallback; delegates optimal design to agent. This authorizes changing earlier one-selection/no-failover contract for managed FAQ, not placing reservations or changing business state. Proceed without asking same direction permission again. Preserve existing Settings/storage model (Gemini/OpenAI providers, multiple encrypted key slots), priorities, enabled/revoked flags, Account/JWT rules and normal booking confirmation. No key values printed/read back into frontend and no actual configured priorities/keys mutated by agent.
- Chosen bounds: at most3 distinct provider/key candidates per question, provider priority then key priority; no retry of the same key in one request.20s total including settings/knowledge,18s maximum provider-chain budget,7s per attempted call. Key-specific auth/quota rejections cool that key60s and can try another; model/provider-wide HTTP errors/network/timeouts cool provider+model60s and skip same model's other keys, preferring a different enabled provider. Shared singleton cooldown uses public slot/version/model metadata only, bounded/pruned to current configuration and cleared by explicit Settings refresh. Successful responses stop the chain. Client cancellation stops everything. Invalid knowledge/config/output/citation still fails closed rather than trying to bypass guards.
- If all eligible candidates fail/cool down or global admission is busy, revalidate unchanged/enabled settings and return clearly labeled knowledge mode from current Vietnamese document, with full source section contents (no truncated policy conditions), no generated/guessed booking/account/availability data. Knowledge mode hides provider/model labels and explicitly says original Vietnamese source for English requests; no AI translation falsely implied during outage. Missing/corrupt credentials/storage/knowledge and explicit maintenance are not masked as successful generation. UI/API contract gains knowledge mode; both widget/demo must label/render it correctly.
- Implement Application-owned failover/settings orchestration, Infrastructure-owned HTTP/document adapters and safe diagnostics, with fake providers/offline failure-injection tests. Budget tests use small injected timing options; no new package/schema/env key. Existing user-requested independent reviewer will inspect after changes. Previous one-off live knowledge-egress permissions remain consumed; failover/cooldown/fallback acceptance will use fake HTTP/providers, not unapproved external payloads or credential mutation.
- Implementation completed: Application candidate enumeration retains Select behavior but exposes all eligible slots; ManagedDemoGenerator orchestrates up to3 distinct candidates with linked7/18/20s cancellation, current state/credential checks, revision-scoped bounded locked health cache and safe provider/model/failure/status diagnostics. No HTTP request body/key/history logged. Invalid output/corpus/config and invalid HTTP400/404/redirect remain failures; only eligible key/transient/network/timeouts fail over. Per-adapter global2active calls remains; busy ends chain with local docs. No candidate enabled, corrupt/missing ciphertext, unavailable store/protector and maintenance remain fail-closed.
- Infrastructure knowledge adapter reloads current document, applies same sanitization/retrieval and returns full selected section text (not1000char snippets that could omit exceptions). GroundedReply adds explicit mode and nullable provider/model; knowledge returns both null. Handler notice, FE transport validation, widget/demo labels and default-open source panels distinguish docs from model/mock. English fallback explicitly identifies original Vietnamese text rather than pretending to translate without AI. Driver booking/resume shortcut available also on knowledge responses; existing draft-preservation guard retained. Settings explains actual failover bounds; credentials/priorities/enabled flags untouched.
- Offline validation so far: IoT230PASS0fail including priority ordering, key401/429 and model503 paths,3attempt cap, cooldown/expiry/refresh/revision changes, disabled/revoked keys, stale decryption/revocation/late old failures, maintenance, client cancel, bounded non-cooperative provider, corpus/config/output guards, full source fallback and real HTTP mode/notice/null metadata. Focused FE84PASS for new knowledge contract/labels/source expansion/booking draft plus previous auth/state regressions. No external inference or DB mutation. Reviewer static pass found no actionable code issue; requested doc drift fix. Updated existing scaffold/API/overview to match managed-vs-direct scope and cost/timeout limitations, reviewer rechecking docs. Official Google quota doc https://aistudio.google.com/docs/rate-limits confirms project-scoped limits, not independent per-key quota. Full builds and guarded runtime application next.
- Final review/build checkpoint: independent assistant_fix_review explicitly closed the final P3 introduction wording and found no remaining actionable finding in reviewed scope. Static review only; main agent owns test evidence. Required solution build PASS0errors (existing NU1510 warning); FE build PASS with existing bundle/import warnings. Final code verification remains230IoT/84focusedFE PASS; no additional external inference required or performed.
- Guarded runtime update initially stopped before build/recreate because Docker Desktop now reports the exact Windows knowledge mount as /run/desktop/mnt/host/d/... rather than D:\... . Read-only mount/status inspection confirmed same intended directory, read-only flag and exact key volume. Updated ignored local helper to accept only the two exact representations of this repo directory; retained fail-closed checks. Second run built/recreated only assistant-demo and reached Healthy, preserving all target environment values and same encrypted-key volume; no other service or DB mutation. This local helper adjustment is not a new tracked setup dependency.
- Post-update localhost smoke PASS: health/ready200; exact previously proven zero-dispatch chitchat "I'm sleepy" returned200/success,0sources,English fixed scope reply,trace701857d0d94a42a8b06ac65b85c8a87b. Vite-served widget/settings/transport all contain updated knowledge mode, expanded guidance, booking-resume shortcut and3candidate explanation. No browser-click/visual acceptance or actual configured-key failover claimed. Real-key/provider failover remains [UNVERIFIED]; offline fault injection verifies policy, and actual backup credentials/priority were neither read nor changed. User should enable valid backup slots/providers in existing Settings; Gemini keys from one project share project limits and do not guarantee independent capacity. Milestone implemented, reviewed, built and locally applied; no commit/push, unrelated work preserved. Broader reintegration session remains active.

<a id="nhat-ky-2"></a>

## Bản gốc: ai/tasks/active/SESSION-20261105-assistant-s06.md

<a id="nhat-ky-2-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-2-1-session-information"></a>

## 1. Session Information
- SESSION-20261105-assistant-s06; AI-ChatBot; Partially implemented — approved reads offline verified; G01 blocked on owner source contracts. Retained active because full S06 search scope is not complete.
- HEAD 3d3def763870f66f8da71386357a66f776fa61e5; existing staged/unstaged/untracked S01–S05 preserved.

<a id="nhat-ky-2-2-objectives"></a>

## 2. Objectives
- S06 read tools only; revalidate authority, honor scoped approval, offline HTTP/DI tests and three independent reviews.

<a id="nhat-ky-2-3-work-completed"></a>

## 3. Work Completed
- Read router, coding/session skills, referenced chats, S01 contract/matrix/post-merge, S04/S05 records and S05 handoff; checked nested AGENTS (none under backend).
- Revalidated G02 User route/auth/handler/membership/persistence; G01/G03 routes absent and Operator endpoints unsuitable.
- Identified G03 persisted fields do not fulfill rich S01 DTO; prepared explicit reduced-projection alternative, no inferred IDs.
- Implemented Operations own-read Application/HTTP/JWT/cursors/persistence and IoT fixed-owner HTTP adapter + deterministic intents/cards/actions in S05 ledger. No mutation, schema or dependency added.
- Three independent reviewers: s06_contract_review, s06_privacy_review, s06_test_review. Initial turns hit usage limit; after user continuation all resumed and provided final source-level closure following fixes. Review execution itself is not test/runtime proof.
- Fixed findings: cards/actions dropped by S05 terminal writer (real + fixture), unreachable English tomorrow branch, scalar JWT role requirement, multi-day input, context bounds, stale settings during async preparation, private HTTP URI logging, inaccurate fallback guidance. Added regressions, reran validation.

<a id="nhat-ky-2-4-technical-decisions"></a>

## 4. Technical Decisions
- Explicit scoped approval after packet questions: user “Phương án nào ổn an toàn và hiệu quả thì áp dụng” / “Phương án nào ổn thì áp dụng vào”. Selected D01 bounded delegated incoming Bearer, and D05 minimal own-read DTO/API. TOKEN/REQUEST/SERVICE unchanged; D03 conservative egress retained. Other D01/D05 scopes OPEN.
- Decision packet: docs/03-design/api/assistant-s06-read-integration.md.

<a id="nhat-ky-2-5-files-changed"></a>

## 5. Files Changed
- New Operations files: Application/OwnReservations.cs, Persistence/OwnReservationStore.cs, API/OwnReservationHosting.cs; Program.cs wires new read-only routes.
- New IoT files: Application/Assistant/Chat/ReadTools.cs, ReservationDayWindow.cs; Infrastructure/Assistant/OwnerReadClient.cs; API/Http/ReadToolHosting.cs.
- Existing S05/S04 files extended: ChatHandlers.cs, ChatHosting.cs, GetAssistantCapabilities.cs, GuestContracts.cs action reservationId, AssistantChatStore.cs preserving cards/actions. Prior work retained.
- Tests: AuthenticatedChatTests.cs, ChatMemoryStore.cs, ReservationDayWindowTests.cs; UserService.Tests/OwnReservationReadHttpTests.cs uses existing project reference to Operations (no package/project changes).
- Docs: S06 contract and s06/README.md, this record, delivery-plan S06 row, S01 contract scoped annotation and matrix delta.

<a id="nhat-ky-2-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- D01/D05 approved only for implemented read slice. G01 public coordinate/price/availability source contract missing, search false. G03 rich enrichment OPEN; minimal reads implemented. Read release flags default false, current runtime untouched.
- SQL S02/S05 unapplied; corpus draft; runtime/PostgreSQL UNVERIFIED; G04–G07 unchanged.
- Direct User real membership/current-access and actual Operations EF/Npgsql translation/query execution have not been exercised; fake HTTP/persistence does not prove those properties. Runbook includes explicit follow-up scenarios. History/card PostgreSQL roundtrip/restart remains UNVERIFIED.
- API wire uses reduced reservation DTO + reservation_page metadata card; no S08 renderer. Upstream rate-limit outcome preserved, Retry-After projection not added. Vehicles unpaged owner API shows max20 plus truncation; no fabricated cursor.

<a id="nhat-ky-2-7-validation-results"></a>

## 7. Validation Results
- PASS `dotnet build SmartParking.slnx --no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false`:0 errors; existing IoT NU1510 warning.
- Final `dotnet test SmartParking.slnx --no-build --no-restore --nologo -v quiet -m:1`:802 passed,4 failed,67 skipped. IoT387/387; User219 passed/54 skipped; Payment88/88; Facility108 passed/13 skipped/4 baseline failures. Log ignored .cache/s06-solution-tests.log.
- Baseline failures: OperationalLayoutRedactionTests.SanitizedRealFixtureMasksBackupAndUsesMaskedReservedMetric; OperationalLayoutContractFixtureTests.FixturesDifferOnlyInGeneratedAtAndIsFreshAndFreshnessUsesFixedClock; FixtureBindsToProductionProjectionDtoAndKeepsContractInvariants for fresh/stale fixtures. Same names as S04/S05 baseline; unrelated source unchanged.
- New32 IoT cases (355→387) and2 Operations HTTP cases in User suite. Covered owner status401/403/404/409/429/5xx/504/400/redirect, actual5s timeout, malformed200, cancel/off preparation and postdispatch, expiry recovery, per-Account conversation isolation, same-User membership set preservation, forged owner fields/headers, UTC date/range/overlap, paging, stale detail, off, conservative provider egress and false capabilities.
- First sandbox tests failed VSTest IPC (90s connect timeout); reran offline with reviewed testhost escalation. Initial executed run found dropped cards/actions; later regression found global-off stale-settings preparation race; fixed both and final full suite passes changed areas.
- `git diff --check` passed; no live provider/DB/migration/container/credential operations. Commands redirected to logs do not propagate the test process exit code; outcomes above are read from actual VSTest summaries, not shell exit0.

<a id="nhat-ky-2-8-git-status"></a>

## 8. Git Status
- No staging/commit/push/reset; prior changes preserved.

<a id="nhat-ky-2-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- [S06 handoff](../../../docs/03-design/ai/chatbot-design.md#business-data-integration) contains exact routes/DTO/grammar/cards/errors/config keys, OPEN items and separately authorized real-integration scenarios.
- G01 owner must supply public coordinate/projection, pricing and availability contracts before completing search. Keep capability false meanwhile; no scope expansion or invented data.
- S07 needs quote/vehicle/site enrichment, cannot derive vehicleId from plate or use read cards as price/hold. S08 needs typed-card renderer/fresh detail resolver and S05 logout/account generation guards. Neither session implemented.

<a id="nhat-ky-2-10-context-for-next-session"></a>

## 10. Context for Next Session
- No S07/S08, no real provider/credential/runtime/migration/dependency work.

<a id="nhat-ky-2-continuation--g01-revalidation--owner-packet-2026-11-05"></a>

## Continuation — G01 revalidation / owner packet (2026-11-05)

- Initialization: read both referenced chats, router/coding/session instructions and relevant S01/S06 requirements/ownership/auth contracts; branch AI-ChatBot, HEAD unchanged. Preserved all prior staged/unstaged/untracked work; no source code changes in this continuation.
- Revalidated Facility owner catalogue and anonymous sanitized individual layout, Operations routes/handlers/local entities and Payment pricing route/auth/calculator/storage. Coordinates and tariff logic exist; no complete approved public discovery path. Detailed route → auth → application → storage evidence is in `docs/03-design/api/assistant-s06-search-owner-proposal.md`.
- New proposal only: P01 Facility public candidates, P02 Payment SERVICE discovery-price read, P03 Operations public search. P01–P03 OPEN: publication/category/type/open-close/restriction data mappings, Payment service trust/site mapping/effective pricing, Operations availability/freshness/cursor/bounds. Approval of route names does not supply these facts. P04 IoT integration BLOCKED; SearchParking remains literal false. D01/D05 existing read scope and D03 conservative egress unchanged; G04–G07 OPEN.
- Contract review findings fixed: explicit Facility restriction-source gap; independent field freshness/reasons/nullability, price reason retained, filtering of unknown values. Tests review finding fixed: unknown fields ignored versus invalid recognized filters rejected400. Privacy recommendation added: bounded Account/conversation-local continuation, no cross-context origin restoration or restart redispatch, separate approval for new durable-location retention.
- Three independent reviews: `s06_contract_review`, `s06_privacy_review`, `s06_test_review`. First contract/privacy attempts hit usage limits; after user continuation they resumed. All three rereviewed final fixes and closed findings. This review closure concerns the proposal only, not approval of owner APIs or runtime acceptance.
- Files changed this continuation: new search owner proposal; S06 README/handoff, read-integration historical-evidence annotation, S01 API matrix continuation, delivery-plan S06 row, this task record. No new dependency, migration, config, runtime/container, credential, commit or push operation.
- Verification rerun: `dotnet build SmartParking.slnx --no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false` PASS, 0 errors/1 existing NU1510 warning.
- Initial sandbox `dotnet test SmartParking.slnx --no-build --no-restore --nologo -v quiet -m:1` aborted all four projects on VSTest testhost IPC connection timeout; no test pass claimed from that attempt. Same command rerun with reviewed escalation succeeded in execution: IoT387 pass; User219 pass/54 skip; Payment88 pass; Facility108 pass/13 skip/4 fail. Total802 pass/67 skip/4 fail, process exit1. Failure names match the four baseline fixtures already listed in §7; no source changed here. No newly failing test observed.
- Full search acceptance matrix is documented, NOT EXECUTED because search implementation is absent. Existing tests verify disabled search/provider suppression and reads/context/ledger/recovery; they do not prove search, SQL or deployment. SQL S02/S05 still unapplied; S04 corpus DRAFT; PostgreSQL/runtime UNVERIFIED.
- Handoff: S06 stays PARTIAL. Next actionable step is owner/lead resolution of P01–P03 in the concrete proposal, followed by separately gated source/offline implementation and review. Do not infer approval from this continuation or bypass the missing mappings with counters/fixtures/private catalogue data. Do not start S07/S08.

<a id="nhat-ky-2-p01--2026-11-06"></a>

## P01 · 2026-11-06

- Requested Facility-only follow-up. Inspected current Facility DDL, structure/onboarding writers, User approval ordering, role permissions and Operations projection DDL. Existing location/category facts do not provide finalized approval or permission for public listing.
- Added P01 decision record to the owner proposal and updated S06 handoff/delivery row. Proposed a private-by-default per-site publication record and a trusted finalized approval receipt, with version invalidation, scoped publication, confidential cursors, explicit republication after restoration and separate service restrictions. Lead decision pending. API implementation and synthetic acceptance cases remain outstanding.
- Three independent subagents reviewed the change. Fixed contract finding about the crash between Facility provisioning and User final approval, privacy findings about restoration/history/version disclosure, and test findings about Operations DDL, lot-type mapping, invalid coordinates and paging. All three closed their findings on rereview. No runtime or SQL verification this round. Build/test counts in the preceding entry are prior-run evidence.

<a id="nhat-ky-2-p02--2026-11-06"></a>

## P02 · 2026-11-06

- Continued to the next owner work item, Payment pricing design. P01 publication/approval-receipt decision is still pending. Added P02 decision record, updated S06 handoff and delivery row.
- Traced Payment auth/controller/handler/tariff adapter, pricing calculator and revision DDL. Discovery requires strict source validation, effective-time scope resolution, isolated machine trust and trusted published site/tenant attribution. The existing parser can supply an all-day default 20,000 VND/hour or default a missing rate to zero. No new pricing source, trust or endpoint implemented. No search capability change.
- Independent reviewers contract, privacy and tests completed two rounds. Fixed uniform applicability across SITE/ZONE policies, fallback/unknown outcomes, both directions of identity isolation, redirect/log guards, batch errors and fractional rounding test vectors. All findings closed on rereview.
- Current verification: dotnet test tests/Services/SmartParking.PaymentService.Tests/SmartParking.PaymentService.Tests.csproj --no-restore --nologo -v quiet -m:1 --filter "FullyQualifiedName~TariffPersistenceAdapterTests|FullyQualifiedName~ParkingPricingCalculatorTests|FullyQualifiedName~CalculateParkingFeeQuery" passed 41/41. These exercise existing Payment behavior. P02 HTTP/DI cases remain planned. SQL/deployment/runtime UNVERIFIED. No solution-wide rerun in this documentation-only round.
- Next technical gate: approve the site authority, price policy and SERVICE trust before implementing P02. P03 Operations availability design can proceed separately. S06 PARTIAL; S07/S08 outside scope.

<a id="nhat-ky-2-p03--2026-11-06"></a>

## P03 · 2026-11-06

- Traced reservation/session/allocation writers, structural-safety reader and capacity pool overlay against the Facility/Operations requirements. Added P03 decision record and updated S06 handoff and delivery row. P03 requires authoritative count units, correlated claims, effective restrictions/buffer/occupancy horizon, verified departure and approved freshness and cursor contracts.
- Three reviewers independently checked contract, privacy and acceptance. Rereview closed all findings after clarifying verified departure versus checkout, effective occupancy horizon, protected per-query catalogue equality evidence on every page, cursor purpose separation, PUBLIC vs SERVICE hops, logging and bounded interval/CPU cancellation. 24-hour duration and seven-day lookahead are proposed discovery limits only.
- Ran dotnet test on SmartParking.FacilityService.Tests.csproj with --no-restore --nologo -v quiet -m:1 and filter FullyQualifiedName~StructureHoldReleaseTests|FullyQualifiedName~ReservationGateUseCaseTests|FullyQualifiedName~StructureOperationAndEditHandlerTests. 27 passed, 0 failed/skipped. Only existing gate/structure behavior exercised. P03 HTTP cases planned, SQL/concurrency/deployment UNVERIFIED. Full solution results earlier in this record are historical.
- No owner API or release configuration changed. S06 PARTIAL, SearchParking false. P01–P03 decisions and executable owner paths must precede P04. SQL S02/S05 unapplied, S04 corpus draft. No S07/S08 work.

<a id="nhat-ky-2-p01p04-implementation--2026-11-06"></a>

## P01–P04 implementation — 2026-11-06

- User requested recording decisions and implementing all P01–P04. Selected bounded directions documented in owner proposal; no broader D01/D05, TOKEN/REQUEST/SERVICE approval inferred. Existing staged/unstaged/untracked work preserved.
- Implemented Facility explicit publication + User finalized approval evidence, separate Payment machine-auth price read, Operations public bounded/ranked/paged owner search, IoT deterministic origin/filter parsing + typed parking cards through existing S05 guards/ledger/context/recovery. See current S06 README for routes/configuration/limits.
- Honest remaining authority gap: positive current/interval capacity is not established by current sources. Fresh authoritative published closure permits zero; other capacity stays unknown. Pricing requires strict effective SITE revisions and explicit supported estimate clauses; missing unsupported policy is null with reason. No production fallback.
- Three independent agents reviewed P01/P02 contract/auth, P04 context/privacy and P03/P01 tests/errors. Findings fixed and rereviewed: auth isolation, key bound consistency, secret-safe configuration object, freshness/filter/order validation, uniform framework errors and rate limits, publication source corruption scoping. Final regression results appended below when complete.
- Initial full offline execution: Facility121 pass/13 skip/four historical baseline fixture failures; IoT417 pass; Payment96 pass; User230 pass/54 skip/16 new fixture DI failures from new MediatR handler dependency. Diagnosed missing fake IIdentityWorkflowStore in isolated existing User fixtures; fix and rerun required before closure. Sandbox VSTest IPC attempt stalled; reviewed escalation executes offline fake HTTP/DI tests, not live services.
- Manual P01 SQL prepared with prerequisite/rollout/concurrency/rollback runbook and NOT applied. S02/S05 SQL also unapplied; S04 corpus DRAFT. Runtime/PostgreSQL, real publication approval/trust, SQL locking/concurrency/keyring persistence and deployment remain UNVERIFIED. Release flags remain default false; credentials/bindings/freshness policy and activation OPEN. No credentials read/change, dependency addition, runtime/container, commit/push or S07/S08 work.

<a id="nhat-ky-2-final-verification-after-fixes"></a>

### Final verification after fixes

- Final solution build PASS (0 errors, existing NU1510 warning); git diff --check PASS (existing LF/CRLF notice only).
- Full executed regression plus corrected User rerun: Facility121 pass/13 skip/4 same baseline fixture failures; IoT417 pass; Payment96 pass; User246 pass/54 skip/0 fail. Aggregate880 pass/67 skip/4 pre-existing Facility failures. New16 User fixture failures fixed with fail-loud fake workflow store in shared isolated test DI; production dependencies unchanged. Independent review requested for this final test-only fix.
- Search Operations26/26 and Facility discovery13/13 are included in the suites above; independent IoT owner validation9/9 included. Tests use synthetic/fake HTTP sources. Source build and mock tests do not prove SQL correctness/concurrency or runtime acceptance.
- Current handoff and delivery-plan S06 row updated. S06 stays PARTIAL due to remaining positive availability authority and release acceptance. No request for additional source implementation approval; pending actions are deployment-owner trust/bindings/freshness, separately authorized SQL application/runtime verification and release activation.
- Final independent rereview CLOSED for test-only workflow store registration: TryAddSingleton preserves per-test stores; unsupported calls throw immediately. No outstanding source review finding reported.

<a id="nhat-ky-2-availability-authority-continuation--2026-11-06"></a>

## Availability authority continuation — 2026-11-06

- User asked to continue the next S06 item and create independent cross-reviews after completion. Applied router/shared coding/session conventions; branch AI-ChatBot, HEAD3d3def763870f66f8da71386357a66f776fa61e5, preexisting working tree preserved.
- Audited actual Operations search, gate/session/allocation/pool writers and structure-safety reader. No coherent positive count producer is present. Unlocated walk-ins, checkout-written ExitTime, correlated reservation/allocation/session and pool counters do not prove a complete current/interval count.
- Prepared docs/03-design/api/assistant-s06-availability-authority.md following API template: source evidence, alternatives, six exact owner approvals, existing route/DTO integration, errors/retry, planned synthetic acceptance and real-runtime scenarios. Updated S06 handoff. No source/SQL/config/dependency/runtime/credential change. New count architecture remains PROPOSED pending material source/policy decisions, per coding skill direction gate; user approval for P01–P04 does not manufacture physical evidence.
- Three newly created independent subagents review contract/service, privacy/auth/context and tests/error/recovery. Findings and final validation recorded below when complete. Earlier880/67/4 result is historical, not rerun evidence for this documentation-only continuation.
- Final review: all three independent agents CLOSED after rereview. Corrected owner404/409 mapping to existing409, stale-vs-absent timestamp retention, added safe500 and contradictory/overflow/scope evidence acceptance cases. No outstanding review finding.
- Validation: git diff --check PASS (preexisting CRLF notice only); no new build/test execution needed for documentation-only changes. Current source read against actual handler/adapter/hosting. New evaluator tests remain PLANNED. Updated handoff and S06 delivery row with authority packet link. No runtime verification claimed.
- Next concrete step: owner/lead resolve A01–A06 with actual producer and source coverage evidence, then implement smallest approved local read/evaluator and HTTP/DI tests. Do not create a new physical trust producer or promote counters to authority merely to close S06. S06 remains PARTIAL; source/offline P01–P04 unchanged.

<a id="nhat-ky-2-availability-evaluator-implementation--2026-11-06"></a>

## Availability evaluator implementation — 2026-11-06

- User explicitly requested proceeding with implementation after the authority packet. Implemented bounded fixed-resource evaluator (Domain/DiscoveryCapacity.cs), inward evidence port and explicit unsupported production registration (Application/Discovery/CapacitySource.cs), integrated into existing public search under its existing5s total deadline, cancellation and freshness guards. No new route/service/table/credential/runtime/dependency or S07/S08 work.
- Exact count requires complete coherent fixed-resource universe for the requested category/configuration/interval, resolved independent claims/physical occupancy/restrictions and effective policy/writer coverage. Blocks union per resource; resource must remain free for the whole interval. Bound10000 resources/blocks; duplicate/foreign resources, wrong site/category and malformed evidence503; incomplete/configuration mismatch remains unknown; stale retains source timestamp. No expiry/checkout/default horizon frees a resource. Tenant attribution is future source adapter responsibility, not Domain authorization.
- Production source intentionally returns unsupported/null; it cannot return positive capacity. No authoritative physical/claim producer exists yet. Positive cases are synthetic DI only. User authorization permits evaluator direction; A01–A06 real source/policy evidence is still OPEN. This is not full G01 acceptance.
- Tests added: Domain fixed-resource interval/union/boundary/coverage/invalid/bounds/cancel; actual HTTP/DI current and interval filtering, missing/stale/partial evidence, wrong scope/duplicate evidence, dependency503, capacity-source total timeout504 and ingress cancel. Preserved existing search/vehicles/reservations/context/ledger/recovery regressions.
- Three newly created subagents independently reviewed contract/service, privacy/context/auth and tests/error/recovery. Fixed findings: explicit Complete semantics/fixed-resource limits and trusted tenant-attribution precondition; Domain rejects invalid query interval; new HTTP interval and capacity-source timeout/cancel assertions. All three CLOSED on final rereview.
- Verification: initial focused HTTP33/33 pass. Full solution executed after first implementation: Facility121pass/13skip/4 same baseline failures, IoT417pass, Payment96pass, User270pass/54skip. After final review fixes full User rerun271pass/54skip/0fail. Final aggregate905pass/67skip/4 pre-existing Facility fixture failures; no new failure. Final solution build PASS0errors/existingNU1510 warning. git diff --check PASS with preexisting CRLF notice. Test commands used --no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false; reviewed testhost escalation for VSTest IPC, no live DB/provider. Latest logs .tmp-s06-capacity-final-user.log/.tmp-s06-capacity-final-build.log and full .tmp-s06-capacity-regression.log.
- Updated authority packet/handoff/delivery row. S06 PARTIAL, release flags defaultfalse; SQL S02/S05/P01 unapplied; S04 corpus DRAFT; PostgreSQL/runtime/physical producer/coherent source concurrency UNVERIFIED. Next actual blocker is supplying trusted physical evidence, full claim/resource/restriction coverage and effective owner policies before replacing UnsupportedDiscoveryCapacity. Do not use counters, seed data or fake evidence in production. No commit/push; preserved prior working tree.

<a id="nhat-ky-2-leader-review-packet--2026-11-06"></a>

## Leader review packet — 2026-11-06

- User requested a shareable Markdown listing remaining work/approvals, rationale/problems solved, stable options and recommendations. Created docs/03-design/ai/s06/LEADER-REVIEW-DECISIONS.md, linked from handoff.
- Packet distinguishes implemented P01–P04/evaluator vs absent production evidence; explains A01–A06 with choices/owners/deliverables; covers publication/price scope, trust/bindings, unapplied SQL/keyring, corpus/release, real integration verification and baseline/skips. Recommends staged limited pilot P then fixed-resource producer F; no claim that pilot completes S06. Includes a fill-in leader decision form; all entries OPEN.
- No new architecture implemented or runtime/credentials/SQL/dependencies changed. No S07/S08 or commit/push. Previous905pass/67skip/4 baseline count explicitly historical, no new build/test claimed for docs-only work. Local Markdown links checked (none missing); git diff --check pass with existing CRLF notice.
- Three independent reviews requested: contract/status/choices, privacy/auth/approval scope, acceptance/runtime evidence. Final closure recorded below after review.
- Final leader packet review: all three CLOSED after fixing R03 hop direction and explicit owner Bearer/service-key separation, plus tightening completion so missing G01 authority always keeps S06 PARTIAL under current scope. No outstanding finding. Handoff links the shareable file.

<a id="nhat-ky-2-whole-plan-s01s10-master-review--2026-11-06"></a>

## Whole-plan S01–S10 master review — 2026-11-06

- User clarified they need the entire AIChatbot plan, current S06 blockers and all future business/architecture questions. Read referenced planning chat01a1a774-7912-7db2-8d85-d1e29936c351 via read_thread; it establishes original product/session intent, not current implementation evidence. Cross-checked delivery plan/S01 contract/matrix/S04-S06 handoffs/source tree.
- Created docs/03-design/ai/ASSISTANT-S01-S10-MASTER-REVIEW.md: whole roadmap/status, service and five-layer responsibilities, implemented FAQ/private-read flows, state/HTTP/recovery, proposed draft/form flow; exact S06 gap and A01–A06; scoped approvals not reopened; detailed business/structure decision IDs for S07–S10/G04–G08 and leader response form. Updated AI docs index to link it and remove stale all-sessions-not-started claim.
- Scope documentation only: no future-stage implementation, credential/SQL/runtime/container/dependency/commit/push action. Prior905pass/67skip/4 baseline count explicitly historical. All local Markdown links resolve; git diff --check pass with existing CRLF notice. Requested three independent reviews (business, architecture/privacy, evidence/acceptance); closure below when complete.
- Final master-review closure: business review CLOSED; architecture/privacy rereview CLOSED after T08-01 explicitly preserves authenticated history/result lookup/identical replay and protected recovery when global off hides launcher; evidence/acceptance review CLOSED after resume. Historical aggregate reconciles121+417+96+271=905;67skip/four baseline. All15local links resolve,271lines; git diff --check pass. No outstanding review finding, no new runtime/test claim.
- Standalone leader document clarification: user challenged HEAD baseline and layer clarity. Verified git ls-tree/git show HEAD3d3def76: FE chatbot/mock and disabled/unconfigured scaffold existed; S01–S06 WIP remains uncommitted staged/unstaged/untracked. Added explicit three-way HEAD/WIP/runtime section and standalone plain-language stack/build/file layout/examples. Corrected IoT actual4 active csproj layers (no functional Domain project; Domain directory only artifacts) versus general5-layer responsibility model; capacity evaluator belongs Operations Domain. Named owner/diagnostics HTTP vs provider-owned HttpClient differentiated, typed FE renderer labeled S08 future; I/O facts precede Domain evaluation. No code/runtime changes, historical tests not rerun; independent rereviews requested.
- Final standalone-doc rereviews: business CLOSED; architecture CLOSED after actual4-project/HTTP distinctions; evidence reviewer CLOSED after future renderer and facts-before-Domain fixes.355lines, all links resolve; git diff --check pass with preexistingCRLF notice. File self-contained; links optional for traceability. No outstanding findings.
- User explicitly requires one Markdown with all necessary content and no file links. Removed master external/file links and reference appendix entirely; embedded detailed S06 package/options/A01-A06/R01-R07, producer replacement gate, HTTP/errors, deployment prerequisites, SQL/backup/legacy/recovery, acceptance matrix and glossary. Automated check0Markdown links/0URLs. No code/runtime changes. Independent reviewers rereviewing expanded standalone version.
- Final no-links standalone review all3 CLOSED: removed external-handoff instruction; clarified UserService refresh then new same-Account access token lookup (never refresh credential to IoT). Expanded master includes all decision/operational/acceptance details; no file links/URLs. git diff --check pass; no new build/test/runtime claim.

<a id="nhat-ky-2-availability-authority-reconciliation-and-s07-handoff--2026-11-08"></a>

## Availability authority reconciliation and S07 handoff · 2026-11-08

- Continued on `AI-ChatBot`, HEAD `3d3def763870f66f8da71386357a66f776fa61e5`. Read both referenced chats and reconciled staged, unstaged and untracked source against S06 and the newer delivery record.
- Traced IoT search → Operations → Facility publication and Payment pricing. UserService participates in publication evidence and separately owns driver vehicle reads. Facility slot inventory and site/zone totals describe structure. Operations owns reservation/allocation/session transitions, including unlocated walk-ins and checkout release. Python LPR persists unprocessed recognition events without an Operations adapter that proves passage and complete coverage.
- A01–A06 remain OPEN. Existing approved evaluator and route are wired, with `UnsupportedDiscoveryCapacity` as the only production registration. Keep missing/unsupported coverage unknown, stale evidence stale, and owner errors distinct. Fresh Facility closure can establish zero. No production code change.
- Added synthetic full-capacity HTTP regression in `ParkingSearchHttpTests.cs` for a site without a closure. Asserts numeric zero, fresh status, null reason and exclusion from available-only matches. Added current S07 handoff to `docs/03-design/ai/s06/README.md`.
- Focused offline `dotnet test` used `--no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false`. UserService test project: `ParkingSearchHttpTests|DiscoveryCapacityTests|OwnReservationReadHttpTests` 54 pass. IoTService: `SearchOwnerValidationTests|AuthenticatedChatTests` 83 pass. PaymentService: `DiscoveryPriceHttpTests` 8 pass. FacilityService: `DiscoveryCatalogueTests|PublicationAuthorityTests` filter 13 pass. Filters use `FullyQualifiedName~` per class. Total 158 pass, 0 fail, 0 skip. Existing IoT NU1510 warning. Initial sandbox attempt stalled at testhost, and the completed runs used reviewed local test execution. No live owners or DB were exercised.
- Four independent reviews covered source trace, approvals, regression and S07 handoff. Incorporated LPR/structure evidence and clarified DTO fields, reconfirmation and G05 scope. No outstanding review finding.
- Local S02/S05 and User compatibility rollout and Admin/FAQ checks are historical runtime evidence from the later delivery record. Facility publication rollout, real search trust/bindings, physical observation and concurrent PostgreSQL source coverage remain UNVERIFIED. S06 stays PARTIAL. Next owner actions are A01–A06 and G04/G05. No draft/booking, migration, stash restore, commit or push in this continuation.

<a id="nhat-ky-3"></a>

## Bản gốc: ai/tasks/active/SESSION-20261107-assistant-delivery.md

<a id="nhat-ky-3-session-review--2026-11-07"></a>

# Session Review — 2026-11-07

<a id="nhat-ky-3-1-session-information"></a>

## 1. Session Information
- Branch: AI-ChatBot; HEAD 3d3def76; status: In Progress.
- Task: bàn giao S01–S06 và UI đọc dữ liệu S08; Jira key chưa được cung cấp.

<a id="nhat-ky-3-2-objectives"></a>

## 2. Objectives
- Thực hiện kế hoạch năm chặng đã được người dùng duyệt.
- Review subagent sau mỗi đợt fix; user test và duyệt lại trước tách commit/push.

<a id="nhat-ky-3-3-work-completed"></a>

## 3. Work Completed
- Driver dashboard now opens protected chat history, composes real requests, restores history, checks or cancels requests by ID, and renders owner vehicle/reservation/parking data. Guest handoff stays in App memory and needs explicit composition and submit. Session generation remounts private chat on account/session changes.
- Stash audit: GitHub Desktop snapshot 334f1e68 saved before switching to develop on 05/11 and was already applied per merge session. Compared 76 paths with index (67 exact, 9 differ, 0 absent). Navbar contract link change matches develop. Keep snapshot and current changes intact.
- Landing guest widget now uses normal Assistant status/FAQ API, rechecks readiness on open/focus/visibility, offers supported VI/EN prompts and sign-in handoff. Driver history/recovery/cards and intent continuation remain pending.
- User explicitly selected existing Markdown as the single editing source. Normal guest/authenticated FAQ now read smartpark-knowledge.md directly using shared bounded snapshot parser; JSON draft retained for historical review only, never fallback. Local knowledge directory points directly to repo p1/knowledge.
- Added vehicle-guide/assistant-limits to same Markdown, version0.3.0, and clarified guest versus authenticated-history scope. Content remains draft/pending; no publication manifest generated or release enabled.
- Full policy sections≤6000 chars retained; aliases/metadata/editorial excluded from model/citations. Vietnamese source locale is independent of answer language; en model output uses authoritative answerLanguage=en/sourceLanguage=vi; fallback labels original Vietnamese text.
- Effective source dates and published_at are enforced with publication manifest/hash/version/approval. Normal host restarted after tests/review, HTTPS204/status200 disabled, no provider call or source move/delete.
- FE transport increment: added assistantApi.ts for status/guest/conversations/history/send/result/cancel; guest omits token/cookies, private uses existing refresh/session generation, 30s endpoint budget and caller abort, no POST retry. Existing shared request default remains10s. No widget/typed-card renderer integration yet; unknown cards/actions/sources require renderer validation.
- User did not understand corpus approval request; explained plain-language FAQ content and that it remains DRAFT pending decision. No publication manifest generated or corpus release enabled. Independent transport work continued while approval pending.
- Normal-host increment: local .env configured with preserved IoT connection, original public trust and certificate keyring; all new release/read gates remain false. Original .env backed up in ignored .cache/assistant-runtime. Public multiline PEM uses explicit public-key file. No provider called, draft corpus copied without publication manifest.
- Actual Development startup exposed scanned Demo handlers missing Demo ports. Fixed normal MediatR registration with includeDemo:false; Demo keeps default true. Added DI-validation regression (ValidateOnBuild/ValidateScopes), PASS; independent review_normal_host_di CLOSED.
- Normal HTTPS host now answers health204/status200 disabled, anonymous Admin/capabilities401. Verified controlled restart of exactly one repo IoT executable; health204 and keyring hashes unchanged. An initial CIM listener probe missed the live listener and duplicate launch was refused by address-in-use; verified exact process path before successful restart, no unrelated process stopped.
- Existing User DB container could not start due obsolete bind mounts. Recreated only container via canonical compose preserving smartpark-schema_user-schema-data volume; verifier found three schema drifts. Backed up User DB to ignored .cache/assistant-runtime/user-db-backup and restored isolated assistant_user_acceptance_20261107134354.
- Prepared/reviewed/rehearsed User auth compatibility SQL: null last_refreshed_at -> created_at (no idle extension), rename onboarding_complete to legacy_onboarding_complete preserving values, exact checked proof->User FK canonical cascade. Synced EF mapping. Full verifier PASS on rehearsal and then primary; no Account inference, table reset or data deletion. User writer was stopped at rollout.
- User signing key exists only in old stopped container, not host secrets. Preserved to ignored local file and cryptographically compared public key with Assistant trust, MATCH. Runner loads private file only in User branch and restores signing env in finally; strips signing material before Assistant child. Subagent found leakage P2; fixed and rereview CLOSED. Key values never printed or passed to IoT.
- User host started via existing runner HTTP5035/HTTPS5036. Before launch unsent workflow deliveries aggregate0; no email/SMS or provider calls. Real Admin login -> Assistant Settings200; Admin->Driver capabilities403; refresh -> Settings200; logout completed; tokens stayed in RAM, no token file.
- User subsequently authorized runtime/config work to make local system stable; final user test/commit approval gates remain. Docker Desktop launched outside sandbox after sandbox launch did not create processes. Started only existing smartpark-schema-iot-db-1 using original volume, no reset/recreate.
- Live inventory on smartpark_iot/public: management existed; S02 connection_tests and S05 columns/requests absent. Counts conversations/messages/tool_runs=0; encrypted credential versions=1. Demo/writers stayed stopped; main DB had no other client sessions before rollout.
- Backed up DB custom dump + original management keyring/admin.pfx to ignored .cache/assistant-backups/20261107-132856. Restored into isolated assistant_acceptance_20261107132921; S02/S05 rehearsed successfully with inventory0 mismatches. Backup files not printed or staged.
- Read-only credential probe using original certificate/keyring successfully decrypted 1 existing credential version without output or provider call; key generation disabled. Probe code/artifacts remain ignored .cache only.
- Production composition now honors explicit certificate on Windows as well as Linux, preserving existing encryption; Windows without explicit cert still DPAPI. Added real-composition regression test.
- S02 now bounds lock wait5s and statement30s. On isolated DB a deliberate competing lock caused expected timeout/transaction failure; holder rolled back. Independent timeout review CLOSED.
- Applied S02/S05 to main smartpark_iot after rehearsal/decrypt/review; post-migration inventory0 column mismatches. Management base already present, not replayed. Facility migration NOT applied. Runtime/chat/provider acceptance still UNVERIFIED.
- User authorized read-only IoT schema inventory. Preflight found Docker context desktop-linux, but docker ps failed: dockerDesktopLinuxEngine named pipe absent. Configured IoT port 5446 has no TCP listener; local psql unavailable. No SQL executed and no services/containers started. Approval was for read-only inventory only.
- Owner-listener increment: existing host runner accepts per-service loopback HTTP(S) listener lists; keeps default HTTP, supports Facility/Operation aliases. Added direct owner trust/discovery/pricing template keys. No certificate installation or TLS bypass.
- Migration-artifact increment: existing apply-workflow-migrations.ps1 -PlanAssistant returns ordered SQL/DB/SHA256/UNVERIFIED before env/Docker operations. Feature SQL execution still not implemented or authorized.
- Read-only actual local check executed via setup.ps1 -AssistantCheck: normal Assistant connection/JWT/keyring/knowledge/listen settings missing, release/reads disabled; no values printed/exported. dotnet --list-sdks confirms installed 10.0.203 and 10.0.403 (also 9.0.203). No DB queries or certificate changes.
- Setup contract fix: three stale Services:Facility expectations in test-setup.ps1 now use Services:Parking, matching User API Program.cs:24, setup remote URL map and host runner. Production service mapping unchanged.
- Prepared read-only IoT catalog inventory SQL (public schema, no application-row reads), and the single tester handoff guide with migration approval/backup/legacy/rollback packet. SQL not executed.
- Setup increment: setup.ps1 -AssistantCheck [-AssistantEnvPath <file>] routes to read-only static report before all normal provisioning. Report reads with NoExport, lists missing/invalid settings and unapplied SQL targets, and keeps actual readiness UNVERIFIED. No real .env inspected or changed.
- Runner increment: existing run-schema-service.ps1 now accepts Assistant, exports normal-host configuration through existing loader, validates required settings/directories/HTTPS origins and selects Development outside Demo. No runtime executed.
- Added normal-host template keys, explicitly documenting that setup/user-secrets/container provisioning is still pending. No personal .env changed.
- Added offline PS5.1 fake-dotnet harness; does not start services or access DB/provider/user-secrets. Scratch retained in ignored .cache.
- Đọc router/rules/coding, FE, env, session conventions; hai chat tham chiếu và source/session S01–S06 trong lượt khảo sát.
- Kiểm lại status: 77 staged, 30 unstaged, 79 untracked trước cập nhật tài liệu; bảo toàn index và thay đổi có sẵn.
- Ghi phạm vi, năm chặng, SQL review packet và approval gates vào delivery plan hiện có.

<a id="nhat-ky-3-4-technical-decisions"></a>

## 4. Technical Decisions
- S07 ngoài phạm vi; capacity unknown giữ nguyên, không tạo producer thay thế.
- Mỗi fix có subagent review; fix findings phải rereview. User phê duyệt kế hoạch chưa phải phê duyệt Git write hoặc SQL/runtime/config cá nhân.

<a id="nhat-ky-3-5-files-changed"></a>

## 5. Files Changed
- IoT DemoKnowledgeCorpus/PublicKnowledgeFile/GuestAnswerFactory/DemoGroundedGenerator: shared Markdown snapshot parsing, publication/date bounds, source-language separation and full sections.
- IoT GuestContracts/ChatHandlers: optional source locale propagated into citations.
- PublicKnowledgeTests: Markdown publication/date/duplicates/oversize/no-JSON-fallback/full-policy/repository-topic tests.
- docs/03-design/ai/p1/knowledge/smartpark-knowledge.md, S04 handoff, S01 API amendment and static checker: single-source contract and actual bounds.
- FE/src/lib/assistantApi.ts: normal-host transport without Demo fallback or automatic POST retry.
- FE/src/lib/authApi.ts: optional per-request timeout/abort/redirect/credentials; default auth behavior preserved.
- tests/frontend/assistant-api.test.cjs: six transport regressions including guest isolation, request identity/recovery and invalid selectors/base.
- src/Services/IoTService/SmartParking.IoTService.Application/Assistant/AssistantApplicationDependencyInjection.cs and API/AssistantGuestHost.cs: exclude Demo handlers from normal host.
- tests/Services/SmartParking.IoTService.Tests/GuestFaqTests.cs: enforce build/scope validation in real management composition test.
- scripts/run-schema-service.ps1, check-assistant-setup.ps1, .env.example and runner harnesses: public PEM file support, User signing-file support, signing-material child isolation and caller restoration.
- scripts/database/migrations/20261107_user_assistant_auth_compatibility.sql: bounded, data-preserving compatibility migration for observed User schema.
- src/Services/UserService/SmartParking.UserService.Persistence/AppDbContext.cs: canonical proof->User FK mapping.
- scripts/database/migrations/20261105_iot_assistant_s02.sql: bounded lock/statement timeout.
- src/Services/IoTService/SmartParking.IoTService.API/Management/AssistantManagementHosting.cs: explicit certificate compatible across OS, registered decrypt certificate.
- tests/Services/SmartParking.IoTService.Tests/CertificateKeyringCompositionTests.cs: old certificate keyring + new encryption through real AddManagement, synthetic secrets only.
- scripts/run-schema-service.ps1: optional owner listener lists preserving HTTP defaults.
- .env.example: owner listeners and direct integration trust/discovery keys; host-only scope explicit.
- scripts/test-owner-listeners.ps1: four services/defaults/alias/HTTP+HTTPS/invalid URL tests.
- scripts/apply-workflow-migrations.ps1: nonexecuting -PlanAssistant artifact branch.
- scripts/test-assistant-migration-plan.ps1: ordering/DB/checksum/no-CLI regression.
- scripts/test-setup.ps1: correct existing runtime configuration expectations.
- scripts/database/test/inspect-assistant-schema.sql: review-only column/index/constraint diagnostic inventory.
- docs/04-testing/assistant-handoff-testing.md: initial tester guide and reviewable DB/runtime packet; explicitly incomplete runtime acceptance.
- setup.ps1: early read-only Assistant check branch and incompatible provisioning-option guard.
- scripts/check-assistant-setup.ps1: redacted static setup report; no CLI/network/DB operations.
- scripts/test-assistant-check.ps1: scratch tests for no export/writes/CLI, redaction, invalid/missing settings and reset rejection.
- scripts/run-schema-service.ps1: Assistant dispatch and prelaunch guards.
- .env.example: direct process settings for normal Assistant.
- scripts/test-assistant-runner.ps1: offline dispatch/config/error regressions.
- docs/03-design/ai/assistant-delivery-plan.md: thêm đợt bàn giao được duyệt, không xóa roadmap/history.
- ai/tasks/active/SESSION-20261107-assistant-delivery.md: session hiện tại.

<a id="nhat-ky-3-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- Current: IoT S02/S05 and reviewed User compatibility applied. Normal Assistant and User HTTPS hosts running; Admin auth/refresh/logout integrated. Driver own-data/history/recovery, Facility rollout/search trust/bindings, corpus publication, provider live acceptance and UI remain incomplete/UNVERIFIED. No full functional acceptance.
- Runner/normal-host wiring và UI thật cần triển khai; manifest candidate cần hoàn thiện. Không stage file tạm.

<a id="nhat-ky-3-7-validation-results"></a>

## 7. Validation Results
- Driver increment FE build and 87 focused tests PASS, static subagent rereview CLOSED after fixing handoff props, stable create locale, definitive revision conflict recovery and expired conversation recovery. Existing full FE typecheck reports assistantDemoApi.ts Object.hasOwn baseline. Browser/backend Driver acceptance UNVERIFIED. Docker Desktop opened, DB containers were stopped, combined start/config operation rejected by automatic approval review before execution.
- Guest widget: 19 focused widget/transport tests passed. FE production build checked. Live guest answer remains unverified while corpus is draft and release disabled.
- Markdown increment: IoT429passed/0failed/0skipped; solution buildPASS0errors/1existing NU1510 warning; PS5.1 checker harnessPASS; scoped diff checksPASS. No live model acceptance claimed.
- Independent review_markdown_runtime found ignored effective source dates(P2), fixed + six date regressions, rereview CLOSED. review_markdown_contract found conflicting language priority and stale bilingual/1000-char docs(P2), fixed and rereview CLOSED. No outstanding finding.
- Current increment: User271passed/54skipped/0failed. Focused real DI validation1passed. Public-key/owner-listener harnesses PASS, subagents CLOSED. Full IoT rerun418passed/0failed/0skipped. FE auth/auth-context/Admin/new transport74passed/0failed; FE npm run build PASS with existing chunk/dynamic-import warnings. review_chat_transport CLOSED; renderer validation remains pending with UI work.
- Live auth/restart results above are actual HTTPS with certificate validation, not fake HTTP. No Driver/history/provider pass claimed. Compatibility migration reviewed by review_user_schema_blocker CLOSED before rollout; post-rollout evidence audit also CLOSED,54skips and TOKEN freshness limits retained.
- Current solution build PASS 0errors/1existing NU1510 warning. IoT full suite418passed/0failed/0skipped outside sandbox. Initial sandbox testhost stalled and was cancelled; no pass claimed for that attempt.
- Live PostgreSQL: backup restore rehearsal PASS; S02/S05 SQL execution on rehearsal and main PASS; post-inventory column shapes0mismatches. Real lock contention test EXPECTED FAIL due5s lock_timeout, holder rollback verified. These do not prove all schema constraints/concurrency/business acceptance.
- review_live_schema CLOSED after S02 timeout fix; review_cert_compatibility CLOSED, no findings. Original cross-OS decrypt blocker experimentally resolved for existing keyring; actual running Assistant host/restart/history/owner auth still unverified.
- Final evidence audit found stale current-state prose in session/plan (P2); corrected current vs historical status and rereview CLOSED. No remaining finding reported. Final Git whitespace checks passed for modified tracked code/plan.
- Authorized DB inventory attempt: NOT EXECUTED / UNVERIFIED, environment unavailable before connection. Evidence: docker ps exit1 named-pipe-not-found; Get-NetTCPConnection configured IoT port shows no listener; docker context show desktop-linux. These do not establish schema state, database absence, or lost data. No application rows, credentials or schema retrieved.
- Docker Desktop executable exists at standard installation path; no Docker Desktop process observed. review_db_preflight CLOSED: no findings on evidence or permission scope. Scoped diff whitespace check PASS.
- Owner/migration increments: test-owner-listeners.ps1 PASS; test-assistant-runner.ps1 PASS; test-assistant-migration-plan.ps1 PASS; full test-setup.ps1 rerun PASS; test-assistant-check.ps1 PASS; scoped diff checks PASS (Windows PS5.1, scratch/fake CLI).
- Independent review_owner_https CLOSED and review_migration_artifact CLOSED, no findings. No live TLS/SQL/provider/runtime evidence claimed.
- Contract-fix increment: complete PS5.1 scripts/test-setup.ps1 PASS (scratch/double CLI/secrets), test-assistant-check.ps1 PASS, test-assistant-runner.ps1 PASS; scoped diff check PASS. review_setup_contract_fix CLOSED: expectations match actual runtime and still test overwrite behavior. Prior Team URL baseline failure below is historical and now resolved by test correction.
- review_schema_inventory CLOSED: column types/nullability match selected migrations, read-only catalogs and honest limitations. PostgreSQL syntax/execution remains UNVERIFIED, no DB touched.
- Tester guide review_tester_packet CLOSED, no findings.
- Setup-check increment: PS5.1 test-assistant-check.ps1 PASS; prior test-assistant-runner.ps1 rerun PASS; scoped git diff --check PASS. Subagent review_setup_check CLOSED, no findings.
- Existing scripts/test-setup.ps1 FAIL at `Team URL not mapped`. Reproduced with HEAD setup.ps1 and same current templates/harness in isolated .cache/b0; not caused by new early check branch. Source setup maps Services:Parking while harness expects Services:Facility. Baseline remediation pending; do not claim full setup regression passed. Initial baseline reproduction attempts hit long-path and duplicate-BOM fixture issues; corrected shorter scratch path and single BOM before reproducing the actual assertion. No production/personal config used.
- Current increment: powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/test-assistant-runner.ps1 PASS; normal host, process datasource, stale Demo isolation, HTTPS rejection, missing config and drive/root-relative directory rejection. Initial harness counter used script scope and failed; corrected test counter scope, rerun passed.
- git diff --check for runner/template PASS. No live host/build/DB/provider assertion from fake dotnet.
- Cross-review runner: P2 absolute-path guard found by review_assistant_runner, fixed with PS5.1-compatible drive-root/UNC validation and regression cases; rereview CLOSED, no new findings.
- Historical initial survey: build/tests/browser/DB/provider were Not Run. Current build/IoT418 and DB rehearsal/migration/decrypt results are recorded above; browser/provider/functional runtime remain UNVERIFIED.
- git diff --check cho delivery plan: PASS.
- Cross-review tài liệu: CLOSED — subagent review_delivery_gates không có finding; đã kiểm phạm vi, subagent/rereview, user test và final approval trước Git write. Đây không phải nghiệm thu implementation/runtime.

<a id="nhat-ky-3-8-git-status"></a>

## 8. Git Status
- Dirty baseline/index preserved; no stage/commit/push/reset. Runtime changed with user permission: Docker Desktop, IoT/User DB and normal Assistant/User hosts running; IoT S02/S05 and User compatibility applied. Local ignored .env updated with backup and preserved keys; secret/runtime artifacts stay ignored .cache, not candidate files.

<a id="nhat-ky-3-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- Knowledge source choice resolved: only edit existing Markdown; normal host reads it directly. Source still draft/pending, no manifest, releases false. Continue UI/Driver/history/recovery/owner search readiness without reviving JSON fallback; selection alone is not production publication.
- Current next work: Driver acceptance fixtures with clear test-only scope; real history/recovery/isolation; owner services/Facility publication/search configuration; Admin-approved public corpus/provider acceptance; FE transport/cards. Normal Assistant remains disabled until these gates are explicitly satisfied. User final local test + clean candidate + final approval before staging/commit/push still required.
- Historical previous checkpoint: only Docker/IoT DB running before normal-host work. Now normal Assistant/User hosts and both DBs run as above; old demo remains stopped. Preserve original keyring, signing key, backups and legacy onboarding values; no automatic downgrade/reset.
- Historical pre-authorization gate: Docker Engine was unreachable and IoT endpoint not listening. Later user runtime permission resolved this gate; current state is Docker/IoT DB running and S02/S05 applied, as recorded above. No reset/recreate.
- Next: owner HTTPS listener/trust provisioning and approved schema/migration execution path; inventory/guide do not themselves complete runner or setup readiness. Review tester guide then prepare remaining environment-specific decisions without asking scope again.
- Continue schema/migration approval wiring and owner TLS/prerequisite provisioning; fix or reconcile baseline setup harness contract before final acceptance. Static AssistantCheck is not the promised full setup or runtime verifier.
- Review bản ghi kế hoạch; tiếp tục manifest/config consumer audit chặng 1, rồi source changes chặng 2 theo phạm vi đã duyệt.
- Chỉ thực hiện SQL/config cá nhân/runtime sau gate riêng; chỉ tách commit và push sau user tự test và duyệt cuối.

<a id="nhat-ky-3-10-context-for-next-session"></a>

## 10. Context for Next Session
- Canonical execution plan: docs/03-design/ai/assistant-delivery-plan.md §0.
- Giữ nguyên mọi thay đổi trước session. Test cũ không là bằng chứng hiện tại; chưa có local acceptance hoặc release approval.

- 2026-11-07: Test connection Gemini báo PROVIDER_TIMEOUT tại 9988 ms. Tăng giới hạn probe lên 25 s, lưu kết quả 5 s, thời gian chờ receipt/UI 35 s. Subagent phát hiện receipt cũ hết hạn sau 15 s, đã đồng bộ và review lại đạt. Diagnostics 28/28, FE 17/17, Assistant local /health/live HTTP 204. Gemini live UNVERIFIED, chờ người dùng thử lại.

- 2026-11-07: Bổ sung cảnh báo HTTP upstream cho diagnostics, chỉ ghi provider, model, status và X-Correlation-ID. Đã sửa hai finding về tương quan và Activity dự phòng; subagent review lại đạt. Test diagnostics/DI 29/29, Assistant local health 204. Chờ Admin Test connection để xác minh log upstream thật.

- 2026-11-08: Gemini Admin Settings hỗ trợ danh mục động cho Gemini 3 Flash/Flash-Lite/Pro dạng text và nhập Model ID. Backend xác minh catalog của đúng key khi thêm hoặc đổi model. Subagent review lại đạt sau sửa mất ID khi cursor hết hạn và cập nhật HTTP test fixture. IoT 432/432, frontend API 23/23, frontend build đạt và Assistant local HTTP 204. Thử nhập/lưu qua Google thật còn UNVERIFIED, xem ADM-09.

- 2026-11-08: Dashboard ngoài Driver từng hiện launcher preview dù Demo tắt. FloatingChatbot ẩn khi không có Guest transport và Demo tắt. Driver vẫn dùng Trợ lý · Lịch sử, Guest giữ gate readiness. Frontend build đạt; chờ kiểm tra trình duyệt của người dùng.

- 2026-11-08: Dashboard đăng nhập ngoài Driver dùng lại transport FAQ công khai, giữ Driver chat riêng. Subagent review đạt, frontend build và 6 test transport đạt. Host local báo enabled=false và guestFaq=false, release FAQ/Driver đang false. FAQ-06 chưa chạy end-to-end, chờ duyệt phát hành Markdown riêng cho local.

- 2026-11-08: Bật FAQ và Driver chat cho Assistant local bằng bản sao runtime của Markdown đã chọn, manifest hash và .env backup nằm trong thư mục ignored. Markdown nguồn giữ trạng thái draft. Khởi động lại đúng host Assistant: health 204, enabled=true, guestFaq=true. Gửi FAQ thật “SmartPark là gì?” trả mode=ai, outcome=answered và nguồn smartpark-overview. Cần user test launcher trên dashboard/landing và Driver flow.

- 2026-11-08: Bỏ chọn EN/VI ở FAQ và Driver. FAQ web gửi locale=auto; backend nhận diện theo lượt, Driver dùng locale hội thoại khi không rõ, Markdown vẫn là nguồn. Review lại đạt sau bổ sung ca địa danh và câu FAQ ngắn. 135 test backend, 6 test transport và frontend build đạt. Host local 204; FAQ thật hai câu Việt/Anh trả đúng ngôn ngữ, mode ai, nguồn smartpark-overview. Driver qua trình duyệt chưa được người dùng xác nhận.

- 2026-11-08: Bổ sung biến thể hỏi tổng quan từ hai ảnh người dùng, sửa nhận diện do/who. Subagent review lại đạt; 66 test FAQ/ngôn ngữ đạt; host local 204. Ba câu how do smartpark, smartpark who và smartpark hỗ trợ gì đều trả mode ai, answered, nguồn smartpark-overview và đúng locale qua API thật. Bộ truy xuất hiện vẫn khớp cụm từ đã khai báo.

- 2026-11-08: S04 và FAQ trong chat Driver dùng tiêu đề, từ khóa và nội dung Markdown để tìm mục liên quan cho câu chưa khai báo, giữ các guard trước truy xuất và quy tắc provider chỉ nhận tiêu đề/mục đã duyệt. Subagent review lại đạt sau sửa giữ dấu và ngưỡng bao phủ. Backend 153/153, Assistant 204. Hai câu Việt trong ảnh và một câu Anh mới đều trả ai/answered, nguồn vehicle-guide qua Gemini thật. FAQ-07 chờ người dùng xác nhận trên UI.

- 2026-11-08: FAQ nhận câu ngắn một từ chủ đề nếu khớp tiêu đề và ít nhất hai cụm từ khóa Markdown; giữ giới hạn phạm vi, bổ sung guard xe tôi/xe mình. 79 test FAQ/corpus đạt, Assistant 204, hai câu ngắn về loại xe trả AI với nguồn vehicle-guide, câu hỏi sửa xe trả clarification.

- 2026-11-08: User approved sending screened public FAQ question to Gemini. Added scoped screening/fallback and Gemini-only dispatch, plus Markdown 0.3.1 vehicle aliases and bike distinction. Subagent rereview passed after name-context cases; screening is heuristic. 162 backend tests passed. Reused local runtime manifest with backup, restarted Assistant and existing IoT PostgreSQL container without volume reset; readiness 200. Gemini answered all three screenshot inputs with vehicle-guide in VI/EN, bike distinguished motorbike/bicycle. Semantic embeddings and held-out evaluation remain pending.

- 2026-11-08: Tiếp tục phạm vi Chatbot độc lập theo yêu cầu người dùng, gom việc cần owner vào ma trận S01–S10 trong hướng dẫn kiểm thử. Thêm histogram tổng request cho host Assistant và test nhãn. Đồng bộ hai test widget với launcher hiện tại, bổ sung alias Demo cho câu quản lý xe trong corpus draft. IoTService.Tests 463 pass, frontend Assistant 53 pass, bốn harness setup/runner/plan pass bằng fixture. S09 chưa đo baseline tải thật. S07 draft, S08 form/checkout và nghiệm thu live theo owner chờ người dùng duyệt. Không thay source của owner khác hoặc chạy rollout.

- 2026-11-08 — S08 UI đọc: Driver kiểm tra capabilities khi đóng/mở launcher, ẩn nút khi tắt và giữ panel đang mở cho lịch sử/tra kết quả với composer vô hiệu. Build FE và 53 test Assistant đạt. Browser fixture `assistant-read.browser.cjs` đạt 1440×900 và 390×844: FAQ→login, history, recovery, unknown availability, tắt launcher và logout A→login B khi GET history A còn chờ. Subagent phát hiện gate gửi có thể dùng readiness cũ và browser assertions cần chờ chắc chắn. Đã sửa, chạy lại browser và rereview đạt. Live User/Assistant/owner [UNVERIFIED].
- 2026-11-08 — S04 FAQ: 13 câu Việt/Anh chạy trên bản sao fixture của Markdown repo qua GuestHandlers + fallback thật; kiểm locale, nguồn/excerpt, clarification, no-match và login action. Thêm alias về motorcycle trong bản nháp và tín hiệu tiếng Anh `does`. Build IoT và 160 test tập trung đạt; VSTest cần loopback ngoài sandbox (trong sandbox testhost báo Winsock 10013). Provider và phát hành corpus [UNVERIFIED].

- 2026-11-08 — S04 cross-review đạt. Alias draft cần đi qua Admin publication trước khi ảnh hưởng truy xuất và allowlist Gemini của bản runtime. Không có lượt provider live mới.
- 2026-11-08 — S09: `RequestHistogramFixtureBaseline` đạt 2/2. Mỗi luồng ở mỗi mức tải 1/2 có 80 mẫu và 20 warm-up, 0 HTTP lỗi/abort, trạng thái nghiệp vụ đúng. Số đo p50/p95 ở handoff, chỉ đại diện cho TestServer in-memory. Subagent review đạt. Provider/owner/PostgreSQL thật [UNVERIFIED].
- 2026-11-08 — S10: IoT 465 pass, FE Assistant 53 pass, FE build pass, browser đọc Chrome 2 viewport và Settings Chrome 3 viewport pass bằng fixture, 5 harness PowerShell setup/check/runner/SQL plan/listener pass. Ma trận ghi scope đã kiểm, owner, evidence còn thiếu và gate mở lại. Các cổng local 5173/5075/5035/5036 không có listener tại lượt kiểm. Nghiệm thu checkout sạch, migration/runtime/DB/owner/provider và release [UNVERIFIED].
- 2026-11-08 — S10 cross-review đối chiếu số đo/test và phát hiện anchor cũ, trạng thái listener lịch sử và phạm vi ca browser Driver khi tắt. Đã sửa link, tách bằng chứng source/browser, ghi rõ SET-03 đã đạt ở fixture và cần chạy lại trên checkout sạch.

<a id="nhat-ky-4"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s01-contract.md

<a id="nhat-ky-4-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-4-1-session-information"></a>

## 1. Session Information
- Session ID: SESSION-20261105-assistant-s01-contract
- Agent: Main Agent; branch: AI-ChatBot.
- Related task: Assistant delivery S01; referenced chat 01a1a774-7912-7db2-8d85-d1e29936c351 read with read_thread.
- Status: Completed — S01 survey/design deliverables; contract IN REVIEW, D01–D05 pending approval, no feature implementation.

<a id="nhat-ky-4-2-objectives"></a>

## 2. Objectives
- Trace search/vehicles/bookings/detail/quote/create/checkout to actual data owners.
- Deliver versioned API contract, gaps and S02–S08 handoff; distinguish approval from implementation.

<a id="nhat-ky-4-3-work-completed"></a>

## 3. Work Completed
- Initialization: read router, coding/session conventions, API template, architecture/ownership, AI SRS/BR and FE instructions.
- Reconciled prior reintegration record and delivery plan against dirty checkout; preserved existing work.
- Static trace confirms localStorage Driver search/bookings, real own-vehicle HTTP, operator-only reservation reads and incomplete Payment integration.
- Delivered source matrix with G01–G07, owner acceptance and S02–S08 gates.
- Delivered v0.4.0 contract overlay following API template, inheriting P0 conversation schema and specifying guest/status/cards/context/recovery/cancel/draft/configuration/discovery/test/domain owner contracts.
- Updated overview, indexes, P0 cross-reference, delivery status and architecture Conflict Register row 8. No source/config/runtime changes.

<a id="nhat-ky-4-4-technical-decisions"></a>

## 4. Technical Decisions
- No feature code/runtime/DB changes. New routes and unresolved integration/security/retention decisions remain PROPOSED.
- Existing product authorization covers guest FAQ, own-data reads and draft-to-normal-form handoff, not autonomous writes.

<a id="nhat-ky-4-5-files-changed"></a>

## 5. Files Changed
- Created: docs/03-design/ai/assistant-s01-api-matrix.md.
- Created: docs/03-design/api/assistant-s01-end-to-end-api-design.md.
- Updated (preserving existing uncommitted content): docs/03-design/ai/README.md, assistant-delivery-plan.md, assistant-overview-and-roadmap.md; docs/03-design/api/README.md, iot-assistant-p0-api-design.md.
- Updated: ai/architecture-reference.md (one conflict row).
- Created/completed: this session record; broad reintegration session remains active and untouched.

<a id="nhat-ky-4-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- Driver search/reservation/quote APIs missing; operator routes cannot substitute.
- Payment owner authorization/replay and order provisioning need owner remediation.
- Service delegation, retention and provider data sharing require concrete design review.

<a id="nhat-ky-4-7-validation-results"></a>

## 7. Validation Results
- Static source review: completed, including UI/store vs HTTP, controllers/handlers, persistence and DI. No live readiness claim.
- PowerShell local link/JSON check on two new deliverables: PASS, 15 local links resolved, 7 fenced JSON samples parsed, 0 issues.
- Final check across 8 new/updated documents: local links PASS, new S01 files have no trailing whitespace; completed task-record link resolves. Final git status confirms only intended documentation additions/updates beyond the recorded initial dirty state.
- git diff --check: PASS; existing LF/CRLF advisories only. New docs separately checked for whitespace during final verification.
- Build/tests/runtime/provider calls: Not Run (documentation-only task); business integration [UNVERIFIED]. No DB or secret inspected.

<a id="nhat-ky-4-8-git-status"></a>

## 8. Git Status
- HEAD: 78336604fbe1adc3c3a685e0165a5253c3deca6c.
- Existing modified/untracked Assistant, FE, docs, configuration and project files predate S01; not attributed to this task.
- No commit, push, reset, staging or branch change.

<a id="nhat-ky-4-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- Lead reviews concrete D01–D05 proposals in contract; do not re-ask product scope. For S02 first, D04 is the relevant design gate.
- Domain owners implement G01–G07 in separately authorized scope; S06–S08 cannot claim live booking/checkout while those gaps remain.
- S02–S08 handoff and validation obligations are in matrix section 4; no next session automatically started.

<a id="nhat-ky-4-10-context-for-next-session"></a>

## 10. Context for Next Session
- Start with ai/AGENTS.md and docs/03-design/ai/assistant-delivery-plan.md.
- Code presence is not live acceptance. Prior session tests/provider permissions are historical, not repeated or inherited execution permission here.

<a id="nhat-ky-5"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s01-post-merge.md

<a id="nhat-ky-5-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-5-1-session-information"></a>

## 1. Session Information
- Session ID: SESSION-20261105-assistant-s01-post-merge
- Branch: AI-ChatBot; agent: Main Agent; status: Completed — documentation re-survey, contract IN REVIEW.
- Task: re-survey S01 after develop integration; referenced design chat read via read_thread.

<a id="nhat-ky-5-2-objectives"></a>

## 2. Objectives
- Reconcile UI/API/handler/persistence coverage against new checkout.
- Update contract, gaps and handoff without implementing features or reopening approved authorization policy.

<a id="nhat-ky-5-3-work-completed"></a>

## 3. Work Completed
- Read router, changed coding guidance/API template, authorization ADR/matrix and merge handoff.
- Baseline HEAD 3d3def763870f66f8da71386357a66f776fa61e5; restored Assistant work already staged, including earlier S01 and partial authorization reconciliation. Preserve index; no stage/reset/commit.
- Found new Operations checkout and Payment order/cash APIs; prepare route/payload mismatch remains. Driver booking/search still local data.
- Traced new route handlers, DI, repositories, auth host and frontend call paths. Confirmed Operations orders/prepare versus Payment orders with incompatible input/output; mock Payment auth and missing proxy/resource guards; replay/error classification gaps.
- Confirmed Facility controller refactor, unchanged own-vehicle membership authority, ActiveBookings real vehicle metadata over local bookings, and generic accessRealtime route/event missing server counterpart.
- Updated matrix coverage/G07a–d/new G08 and handoff. Contract v0.4.1 includes operation freshness mapping, transport/session timeout constraints, current host exposure and separation of chat lifecycle from admitted reservation Saga.

<a id="nhat-ky-5-4-technical-decisions"></a>

## 4. Technical Decisions
- Apply approved TOKEN/REQUEST/SERVICE classification; no new architecture chosen by implication.
- Source presence, protocol compatibility and live readiness are separate evidence levels.

<a id="nhat-ky-5-5-files-changed"></a>

## 5. Files Changed
- docs/03-design/ai/assistant-s01-api-matrix.md and docs/03-design/api/assistant-s01-end-to-end-api-design.md.
- docs/03-design/ai/assistant-delivery-plan.md, assistant-overview-and-roadmap.md, README.md.
- docs/03-design/api/README.md, iot-assistant-p0-api-design.md (current-version pointers).
- ai/architecture-reference.md row9 only; approved auth row8 preserved.
- This new post-merge record; initial S01 and merge records unchanged.

<a id="nhat-ky-5-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- G01/G03/G04/G05/G06 still missing; G02 real vehicles not connected to Assistant; G07 partial incompatible checkout integration, G08 realtime route/event mismatch.
- D01 delegation/trust details, D02 retention, D03 egress, D04 configuration migration and D05 use-case wire/state remain review items. Approved global freshness/CQRS/numeric retry decisions not reopened.
- Prior merge build/tests are historical evidence only, not tests run in this session.

<a id="nhat-ky-5-7-validation-results"></a>

## 7. Validation Results
- Static inspection completed. No app/DB/provider calls, no feature code changes.
- Final git diff --check PASS; 9 documentation files checked, 74 local links resolved, 7 fenced JSON examples parsed, 0 issues; no unmerged index entries.
- Six targeted source assertions PASS: prepare route mismatch, generic hub route mismatch, Driver search store, mixed local-booking/HTTP-vehicle metadata, Payment dev auth registration, checkout replay placeholder. These are static consistency checks, not runtime/integration tests.
- Initial assertion script used a reserved PowerShell variable and skipped the hub assertion; corrected to task-specific variables with stop-on-error and exact count6, rerun returned all six true. No repository feature code changed by either script.
- Final unstaged diff is limited to 8 existing documentation files + this new task record. Preexisting staged source/config/tests preserved; no Git mutation performed.
- No builds/unit/integration tests rerun for docs-only survey. Prior merge results explicitly historical in matrix; full-suite failures not claimed fixed.

<a id="nhat-ky-5-8-git-status"></a>

## 8. Git Status
- Initial tracked work staged by prior integration; no unstaged diff at session entry.
- HEAD 3d3def763870f66f8da71386357a66f776fa61e5, compared to initial S01 base 78336604fbe1adc3c3a685e0165a5253c3deca6c.

<a id="nhat-ky-5-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- S02 can proceed only with D04 approval, using existing encrypted storage/failover; no need to wait for all business API gaps to be implemented.
- S05/S08 preserve HTTP/session-generation recovery and do not claim generic realtime revocation until G08 fixed. Production Assistant controller routes must be wired separately from demo.
- S06/S07/S08 require owner APIs and G07a–d compatibility/security/unknown-outcome evidence. Do not repair unrelated runtime code as part of this survey.

<a id="nhat-ky-5-10-context-for-next-session"></a>

## 10. Context for Next Session
- Read current S01 matrix/contract, not initial S01 findings alone. Merge handoff remains untouched.
- No automatic S02, Git or runtime work authorized by this survey.

<a id="nhat-ky-6"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s02.md

<a id="nhat-ky-6-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-6-1-session-information"></a>

## 1. Session Information
- Session: SESSION-20261105-assistant-s02; branch AI-ChatBot; status Completed (implementation and offline verification).
- Main agent; S02 implementation after develop integration, S01 v0.4.1.

<a id="nhat-ky-6-2-objectives"></a>

## 2. Objectives
- Per-configuration models, compatible mutations, discovery, synthetic connection tests, bounded routing.
- Reviewable migration only; fake HTTP verification; cross-review subagents after implementation.

<a id="nhat-ky-6-3-work-completed"></a>

## 3. Work Completed
- Read both referenced chats, router/shared coding skill, API matrix, post-merge task record and S02 contract.
- Reconciled preexisting staged Assistant and unstaged S01 documentation; preserve index and all existing work.

- Three independent read-only reviewers covered the wire contract and legacy settings, provider/security behavior, and persistence/migration. Fixed historical mutation fingerprint replay, required revision, scoped priority updates, archived slot reuse, model compatibility, fixed TTL/asOf, final actor/config checks and pre-dispatch error replay. Rate window uses DB statement time after the lock.

<a id="nhat-ky-6-4-technical-decisions"></a>

## 4. Technical Decisions
- User approved D04 in this chat. Keep existing credentials/configuration. No DB apply, runtime startup, real provider calls or Git staging/commit.
- Existing Admin JWT policy remains; D01/D02/D03/D05 are not approved by this task.

<a id="nhat-ky-6-5-files-changed"></a>

## 5. Files Changed
- IoT Application management contracts, configuration rules, generator, discovery cache and diagnostics handlers. Infrastructure HTTP adapter, Persistence state/receipt store and API management endpoints/DI/error mappings.
- Review SQL at [20261105_iot_assistant_s02.sql](../../../scripts/database/migrations/20261105_iot_assistant_s02.sql). IoT tests cover configuration rules, failover, discovery HTTP and handler outcomes. S01 contract/D04 status and delivery tracker updated.

<a id="nhat-ky-6-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- PostgreSQL migration/concurrency live validation outside current authorization: UNVERIFIED until separately exercised.

<a id="nhat-ky-6-7-validation-results"></a>

## 7. Validation Results
- Final solution build passed (0 errors, existing NU1510 warning). IoT 266 passed, 0 failed, 0 skipped. Fake HTTP only. Solution also reproduced the 4 known Facility fixture failures from the develop merge (reserved counts, masked metric and updatedAt).
- Default sandbox testhost could not connect. Offline tests succeeded using the local testhost outside that sandbox. PostgreSQL deployment, real conflicting transactions and live provider acceptance remain UNVERIFIED.

<a id="nhat-ky-6-8-git-status"></a>

## 8. Git Status
- Existing staged Assistant implementation plus unstaged post-merge documentation, baseline HEAD 3d3def763870f66f8da71386357a66f776fa61e5.
- No index mutation authorized or performed.

<a id="nhat-ky-6-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- S03 can consume ManagementView.settings.contractVersion=2, configurations and the existing providers/keys compatibility views. Use §§8–10 of the S01 contract. For the provider switch, use save-config with the full provider list and global settings at the latest revision. Use reorder-providers / reorder-configurations for ordering.
- Discover with a transient credential, add disabled, test the saved configuration with a fresh testRequestId, then enable on explicit action. On 202 poll with the same ID and payload. On 409 reload or restart discovery. Distinguish failed/unknown and check current before displaying a result as current. Discovery cache/cursors expire five minutes after fetch and may be lost on restart. OpenAI and Gemini discovery use conservative adapter mappings.
- Before deployment, review the SQL and backup/rollback notes. Pause old writers, retain the original credential store + keyring and apply only after separate approval. Test receipts depend on the new IoT table.

<a id="nhat-ky-6-10-context-for-next-session"></a>

## 10. Context for Next Session
- Read S01 matrix, contract sections 8–10, post-merge record and this record.
- No secrets printed/read from local configuration; no live calls allowed.

Provider references used for adapter mapping: [OpenAI model discovery](https://developers.openai.com/api/reference/resources/models/methods/list), [GPT-4.1](https://developers.openai.com/api/docs/models/gpt-4.1), [GPT-5.4 mini](https://developers.openai.com/api/docs/models/gpt-5.4-mini), [Gemini model metadata](https://aistudio.google.com/api-reference/models) and [structured outputs](https://aistudio.google.com/docs/structured-output).

<a id="nhat-ky-7"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s03.md

<a id="nhat-ky-7-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-7-1-session-information"></a>

## 1. Session Information
- Session ID: SESSION-20261105-assistant-s03
- Branch: AI-ChatBot
- Status: Completed — implementation and offline acceptance
- Baseline HEAD: 3d3def763870f66f8da71386357a66f776fa61e5
- Main agent plus contract_review and ui_review.

<a id="nhat-ky-7-2-objectives"></a>

## 2. Objectives
- Implement S03 Admin Settings against approved D04 / S02 contract §§8–10.
- Preserve preexisting S01/S02 working tree and credential configuration.
- Verify with synthetic HTTP, responsive browser checks and independent review.

<a id="nhat-ky-7-3-work-completed"></a>

## 3. Work Completed
- Read referenced merge/S02 chats, router, shared coding convention, FE lead rules, delivery plan, S01 contract and S02 handoff.
- Replaced provider-wide model editor with Gemini/OpenAI groups containing individual configurations in backend priority order.
- Added global/provider switches, add/edit/rotate/revoke, explicit enable, drag handles and keyboard/mobile up/down actions.
- Added transient-key discovery with paging, empty/loading/error/cursor-expiry states, disabled creation and saved-configuration discovery for edits.
- Added explicit cost confirmation, bounded polling using identical test ID/payload, passed/failed/unknown metadata and old-configuration labels.
- Conflict reloads require a fresh Admin action. Deferred conflicts drain after active writes and reads.
- Two independent review agents found nested focus handling, receipt expiry, theme tokens and delayed conflict races. Fixed these and added browser regressions. Both final reviewers closed their findings. A temporary usage-limit failure during rereview was resolved by retrying after the user's continuation.
- Inspected screenshots at desktop/mobile and the dark editor. Native dialog Tab needed an explicit focus wrap. Dark screenshot capture waits for the existing theme transition.

<a id="nhat-ky-7-4-technical-decisions"></a>

## 4. Technical Decisions
- Existing English Settings copy, SmartPark fonts, theme variables and Settings overlay retained as the UI context. Applied design-taste-frontend app-screen guidance with existing palette/type.
- Known model ID entry is available after initial discovery failure, supporting delivery-plan disabled-save fallback. Backend still validates the ID. Normal flow uses discovery selection.
- New keys are component-local form state. Closing/unmounting or successful saving disposes the form. No secret is projected from server responses or persisted in browser storage.
- Poll at two-second intervals for at most six calls per click. Preserve the request for manual result lookup, but expire it after 55 minutes, before S02's one-hour receipt TTL. Every later generation requires a new explicit cost confirmation.
- Every settings mutation carries expectedRevision and a new mutationId. No automatic mutation replay. Diagnostics replay preserves the original payload.
- S02 source routes and payloads match the consumed contract. 202 is recognized through its typed running envelope because shared auth transport returns parsed JSON. No API contract gap observed in source/offline checks.
- No dependency/configuration/auth transport changes. No runtime startup, provider access, migration, Git staging or commit.

<a id="nhat-ky-7-5-files-changed"></a>

## 5. Files Changed
- FE/src/lib/assistantAdminApi.ts — v2 public projection, discovery/test typed transport.
- FE/src/roles/admin/setting/AssistantSettings.tsx — provider groups, mutation lifecycle, ordering and conflict orchestration.
- FE/src/roles/admin/setting/ConfigurationEditor.tsx — accessible transient-key dialog and discovery.
- FE/src/roles/admin/setting/ConnectionTest.tsx — explicit saved tests, receipt reuse/expiry and result display.
- FE/src/roles/admin/setting/assistant-settings.css — responsive layout and theme-compatible controls.
- tests/frontend/assistant-admin.test.cjs — updated v2 fixtures and diagnostic transport regressions.
- tests/frontend/assistant-settings.browser.cjs — synthetic browser acceptance through the actual Settings entry.
- docs/03-design/ai/assistant-delivery-plan.md and this record — handoff.

<a id="nhat-ky-7-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- Full frontend suite retains eight known develop baseline failures in operator-site projections, operator account UI and owner agreement mocks. Prior merge record documents baseline reproduction. Current S03 run reproduces those same eight names.
- Typecheck reports existing assistantDemoApi.ts:50 Object.hasOwn versus ES2020 library. No diagnostics in S03 files.
- [UNVERIFIED] Live IoT runtime/DB migration, actual stored configurations, PostgreSQL concurrent writes and real provider acceptance. S02 migration remains subject to separate deployment approval.
- Browser evidence uses synthetic data and fully intercepted HTTP. It proves the frontend flows, not live backend acceptance.

<a id="nhat-ky-7-7-validation-results"></a>

## 7. Validation Results
- PASS: FE npm run build. Existing bundle-size and ineffective dynamic import warnings.
- PASS: node --test tests/frontend/assistant-admin.test.cjs tests/frontend/assistant-demo.test.cjs tests/frontend/floating-chatbot.test.cjs — 45 passed.
- Full suite: node --test tests/frontend/*.test.cjs — 185 passed, 8 failed as above.
- Typecheck: FE/node_modules/.bin/tsc --noEmit — one preexisting Object.hasOwn diagnostic as above.
- PASS: synthetic Chromium browser harness with bundled Playwright, no package installation. Verified real Settings → AI Chatbot entry at 1440×900, 768×1024 and 390×844, no horizontal content overflow, keyboard reorder, drag reorder, order after reload, conflict reload without replay, nested Escape/Tab, transient key removal, pagination/empty/error/expired cursor, disabled fallback creation, cancel-before-test, 202 identical-payload replay, all terminal outcomes, stale result, edit/rotate/revoke/enable.
- PASS: delayed test409 during mutation and during stale GET; resumed polling after 61 minutes produces no extra dispatch and requires cost confirmation again.
- Evidence under ignored .cache/s03-evidence/ (settings-1440.png, settings-768.png, settings-390.png, editor-dark.png). Logs under .cache/s03-focused.log, s03-all-tests.log, s03-typecheck.log and s03-production-build.log.
- Reproduce browser harness using an offline build with VITE_ASSISTANT_API_BASE_URL=https://s03.test and VITE_API_BASE_URL=https://s03.test, output to .cache/s03-offline. Set NODE_PATH to an available Playwright install and CHROME_PATH to Chrome. Run node tests/frontend/assistant-settings.browser.cjs .cache/s03-offline .cache/s03-evidence. All network requests are fulfilled/aborted by the harness.
- PASS: scoped git diff --check.

<a id="nhat-ky-7-8-git-status"></a>

## 8. Git Status
- Existing staged Assistant and unstaged S01/S02 work preserved; S03 changes remain unstaged/untracked.
- No index mutation, commit or push performed.
- User runtime credentials and configuration were neither read nor changed.

<a id="nhat-ky-7-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- S03 UI is ready for separately authorized runtime acceptance after S02 setup/migration.
- Runtime check should verify existing records, real reload/order/conflict responses and explicit provider tests only with Admin approval.
- S08 owns launcher/chat UI integration.
- Suggested commit text when authorized: feat(assistant): add provider-grouped admin settings

<a id="nhat-ky-7-10-context-for-next-session"></a>

## 10. Context for Next Session
- Settings entry is DashboardNavbar account menu → Settings → AI Chatbot, Admin only.
- Management uses contractVersion=2 and configurations, not the legacy keys projection.
- Request path: AssistantSettings / ConfigurationEditor / ConnectionTest → assistantAdminApi → existing authenticated request → IoT /api/assistant/admin/settings, /mutations, /models/discover and /configurations/{id}/test.
- D04 approved. Other proposed auth/retention/domain decisions remain owned by their later sessions.

<a id="nhat-ky-8"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s04.md

<a id="nhat-ky-8-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-8-1-session-information"></a>

## 1. Session Information
- SESSION-20261105-assistant-s04; AI-ChatBot; Completed — implementation and offline verification; publication/runtime not accepted.
- Baseline HEAD 3d3def763870f66f8da71386357a66f776fa61e5. Existing staged/unstaged/untracked S01–S03 preserved.
<a id="nhat-ky-8-2-objectives"></a>

## 2. Objectives
- S04 only: public versioned knowledge, non-demo status/guest API, offline tests and independent reviews.
<a id="nhat-ky-8-3-work-completed"></a>

## 3. Work Completed
- Read router/coding/session rules, S01 contract/matrix, S01 post-merge/S02/S03 records and both referenced chats.
- Confirmed only root/ai instructions apply to backend; no deeper backend AGENTS.md.
<a id="nhat-ky-8-4-technical-decisions"></a>

## 4. Technical Decisions
- User approved the explicitly presented S04 §§2–3 wire and D02/D03 guest subset: “Ổn nhất thì áp dụng vào thôi”. Account/history remain PROPOSED. D04 approval retained.
- Conservative egress: canonical FAQ topic only, never raw guest text; public approved snapshot only. Corpus remains draft pending Admin publication.
<a id="nhat-ky-8-5-files-changed"></a>

## 5. Files Changed
- Application Guest contracts/handlers/intents; Infrastructure public corpus/adapter; API guest host/endpoints; minimal shared generator snapshot overload and host selection; S04 draft JSON/setup; S01 approval annotation/delivery tracker; GuestFaqTests/PublicKnowledgeTests.
<a id="nhat-ky-8-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- No approved published corpus; release remains gated. Domain integrations belong to S06.
- OPEN: Admin review/publication of both languages; address/hotline/partners/support hours and channel are not established. Provider deployment/retention terms and publication filesystem ACLs require operational acceptance.
- D02/D03 Account/history, D01 delegation and D05 domain wire remain PROPOSED. D04 approval unaffected.
- No observed S04 route/payload mismatch in offline HTTP checks: GET /api/assistant/status no body/query; POST /api/assistant/guest/messages {requestId,message,locale}. Unknown accountId/transcript/draft fields are ignored and never reach egress/output. Invalid input400, unsupported media415, body413, admission429+Retry-After, disabled503 ASSISTANT_DISABLED, dependency503, invalid output502, timeout504.
- No candidate deliberately serves labelled published document guidance (documented S04 clarification). Dynamic/private requests return system clarification/login handoff; no invented route for live search. Existing G01/G03/G04/G06 missing and G07 partial incompatible APIs remain owned by future sessions.
- [UNVERIFIED] Actual deployment/proxy topology, multi-instance abuse enforcement, database/S02 migration, Unix encryption certificate, real provider response quality/latency and Admin publication ACLs. Limits are per process and socket IP; no distributed quota claim.
<a id="nhat-ky-8-7-validation-results"></a>

## 7. Validation Results
- Focused initial S04 tests: 55 passed; final IoT regression: 328 passed (62 new S04 cases). Solution build passed, 0 errors, preexisting NU1510 warning. IoT API/test build passed. Testhost requires sandbox escape for local IPC; no real network/DB/provider calls. Initial tests found fixture environment initialization and plural intent matching; fixed and rerun.
- Full solution test: 741 passed, 4 failed, 67 skipped. Four failures match known Facility baseline: OperationalLayoutContractFixtureTests.FixturesDifferOnlyInGeneratedAtAndIsFreshAndFreshnessUsesFixedClock; OperationalLayoutRedactionTests.SanitizedRealFixtureMasksBackupAndUsesMaskedReservedMetric; FixtureBindsToProductionProjectionDtoAndKeepsContractInvariants for both fresh/stale fixtures. Unrelated failures not changed.
- Commands: dotnet build SmartParking.slnx --no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false; dotnet test tests/Services/SmartParking.IoTService.Tests/SmartParking.IoTService.Tests.csproj --no-build --no-restore --nologo -v quiet; dotnet test SmartParking.slnx --no-build --no-restore --nologo -v quiet -m:1. git diff --check passed.
- Initial sandbox compiler-server/testhost IPC failures resolved with no shared compilation and authorized offline testhost outside sandbox. No deployment runtime launched.

<a id="nhat-ky-8-8-git-status"></a>

## 8. Git Status
- No staging/commit/push. Prior changes preserved.
<a id="nhat-ky-8-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- Contract/security and knowledge reviewers closed all findings after fixes. Test coverage reviewer also closed findings after independent rereview.
- Fixed endpoint path concurrency bypass, async corpus deadline, framework environment selection, exact supported FAQ matching and numeric dynamic classification; regression coverage added.
- Real AddManagement DI exercised with generated synthetic RSA/config, default release off and Admin401; no DB connection or real credential read.
- S05: no guest transcript/ledger to import; keep Account retention/egress/delegation gates. Guest requestId is correlation, never durable idempotency.
- S08: consume approved status/guest wire, explicit locale, no-store, close/hide on status off/failure, label knowledge mode, show public source, login action navigates only, no automatic POST retry. UI is untouched by S04.
- Setup/publication and OPEN register: docs/03-design/ai/s04/README.md. No S04 SQL needed; S02 SQL remains unapplied.
- Suggested commit when authorized: feat(assistant): add publication-gated guest FAQ APIs.

<a id="nhat-ky-8-10-context-for-next-session"></a>

## 10. Context for Next Session
- No runtime/container, migration or live credential/provider access authorized.

<a id="nhat-ky-9"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261105-assistant-s05.md

<a id="nhat-ky-9-session-review--2026-11-05"></a>

# Session Review — 2026-11-05

<a id="nhat-ky-9-1-session-information"></a>

## 1. Session Information
- SESSION-20261105-assistant-s05; AI-ChatBot; Completed — implementation and offline verification; PostgreSQL/runtime acceptance pending.
- Baseline HEAD 3d3def763870f66f8da71386357a66f776fa61e5; staged/unstaged/untracked S01–S04 preserved.
<a id="nhat-ky-9-2-objectives"></a>

## 2. Objectives
- S05 authenticated Account conversations, bounded context, history, ledger/recovery; offline HTTP/DI tests and three independent reviews.
<a id="nhat-ky-9-3-work-completed"></a>

## 3. Work Completed
- Read both referenced chats, router, coding/session skills, S01/P0 contracts, delivery plan, matrix, S01 post-merge/S02/S03/S04 records and S04 handoff.
- Backend has no additional scoped AGENTS.md. Initial normal host exposed guest/Admin but not Driver controller; S05 maps Driver endpoints with JWT policy in normal host.
- Added Application chat DTOs/ports/orchestration, bounded local FAQ continuation, per-request overall budget, authenticated endpoints/cursors, hosted execution/recovery and Npgsql persistence. Reused S02 managed routing and S04 publication boundary.
- Added review-only compatible schema SQL with legacy-mapping abort guards, retention holds, ledger constraints/indexes, backup/setup/rollback instructions and real PostgreSQL scenarios.
- Three independent read-only reviewers completed review and rereview: s05_contract_review (contract/auth/security), s05_persistence_review (persistence/concurrency/recovery), s05_test_privacy_review (test/privacy). All findings closed at source-review level.
- Fixed final expiry/publication check ordering, cancellation at each dispatch boundary, overall deadline and row-lock elapsed time, terminal SQL deadline fencing before answer append, set-based recovery progress, bounded history annotation and idempotent hosted-service disposal. Added regressions for discovered issues.
- One contract reviewer rereview briefly failed due tool usage limit; retried successfully after user continuation. Final explicit closure received from all three.
<a id="nhat-ky-9-4-technical-decisions"></a>

## 4. Technical Decisions
- User delegated selection after three explicit approval questions: “cái nào ổn nhất thì chọn”, “ưu tiên cái nào ổn nhất”, “ổn thì chọn giúp tôi luôn”.
- Selected D02 Account: absolute 30 days from creation, immediate expiry hiding, daily purge, holds internal only; backup deletion SLA OPEN.
- Selected D03 S05: only server FAQ topic + published public excerpt egress, no raw text/history/actor/token. Local context at most six completed turns / 12000 characters. Broader sanitized conversational egress remains OPEN.
- Approved scoped S01 §§4–6/P0 wire and B-03/B-05 presented in this chat: 16KiB body, 4000 input, 20s generation/25s overall, recovery within 60s after deadline; terminal persistence then expiry delivery check; off preserves recovery reads/replay. Per-process 10 new messages/min/Account, two active generations, 60 reads/min/Account.
- D01 delegation not consumed; no business APIs. B-02 runtime/rotation, D05 business wire and corpus publication remain OPEN.
<a id="nhat-ky-9-5-files-changed"></a>

## 5. Files Changed
- Application: Chat/ChatContracts.cs, ChatHandlers.cs, ChatBudget.cs; GetAssistantCapabilities.cs.
- API: Http/ChatHosting.cs; AssistantGuestHost.cs mapping/DI/CORS/rate policy; Http/AssistantErrors.cs safe chat mapping.
- Persistence: AssistantChatStore.cs; scripts/database/migrations/20261105_iot_assistant_s05.sql (not applied).
- Tests: AuthenticatedChatTests.cs (27 HTTP/DI cases), ChatMemoryStore.cs synthetic port fixture; GuestFaqTests.cs injects fake chat store into real management composition to prevent DB access by hosted recovery.
- Docs: docs/03-design/ai/s05/README.md, S01 contract scoped approval annotation, delivery-plan S05 row, this record.
<a id="nhat-ky-9-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- Real PostgreSQL locking/concurrency/restart/migration/SQL execution, production setup, backup deletion, provider terms: UNVERIFIED/OPEN. No migration/runtime/provider access authorized.
- SQL extends base tables; nonempty legacy records require separately reviewed Account mapping/message conversion. No owner inference from UserId. No automatic apply/startup migration.
- S01 §1 errors object/null differs from existing shared IoT/P0 errors[]. S05 retains errors[] and documents observed wire; coordinated envelope normalization OPEN. No other route/payload mismatch observed in tested S05 HTTP paths.
- D01 delegation, D05 business wire, B-02 runtime/rotation, broader D03 raw/sanitized history egress, backup deletion SLA remain OPEN. S04 corpus remains DRAFT. G08 realtime has no counterpart.
- Limits are per process. Memory fixture verifies Application/HTTP behavior only, not PostgreSQL isolation/durability. Provider unknown outcome remains potentially billable; lookup never redispatches.
<a id="nhat-ky-9-7-validation-results"></a>

## 7. Validation Results
- PASS final `dotnet build SmartParking.slnx --no-restore --nologo -v quiet -m:1 -p:UseSharedCompilation=false`:0 errors, existing NU1510 warning only.
- PASS final IoT `dotnet test tests/Services/SmartParking.IoTService.Tests/SmartParking.IoTService.Tests.csproj --no-build --no-restore --nologo -v quiet`:355 passed,0 failed,0 skipped (328 prior +27 S05).
- Full solution run before final two test-only additions:766 passed,4 failed,67 skipped. IoT353 passed; Payment88 passed; User217 passed/54 skipped; Facility108 passed/13 skipped/4 baseline failures. Final IoT rerun355 covers the two additions; no other source changed afterward.
- Baseline failures exactly match S04/merge: Facility OperationalLayoutContractFixtureTests.FixturesDifferOnlyInGeneratedAtAndIsFreshAndFreshnessUsesFixedClock; OperationalLayoutRedactionTests.SanitizedRealFixtureMasksBackupAndUsesMaskedReservedMetric; FixtureBindsToProductionProjectionDtoAndKeepsContractInvariants for fresh/stale fixtures. Unrelated code left unchanged.
- HTTP/DI with synthetic RS256 JWT and production host tests Account isolation (same User/different Account and different User), foreign writes, roles/guest/expiry, forged owner/history fields, paging/cursor/bounds, absolute expiry, replay/busy/revision, cancel timing, timeouts/provider failure, off/recovery/late response, routing/publication changes, local context bounds and managed provider minimization.
- Testhost IPC failed inside sandbox; offline testhost ran successfully with reviewed escalation. No live provider/DB/network dependencies used. First test run exposed double disposal; fixed and rerun. One initial shell failed to launch before mutations; retried after user continuation.
- `git diff --check` PASS; final docs links/file checks recorded at handoff. No frontend changes or browser tests needed. Logs in ignored .cache/s05-tests.log and .cache/s05-solution-tests.log.
- PostgreSQL SQL/concurrency/restart and live providers: NOT RUN / UNVERIFIED. Runbook lists concrete controlled scenarios, not claimed test passes.
<a id="nhat-ky-9-8-git-status"></a>

## 8. Git Status
- Existing user work preserved; no staging/commit/push.
<a id="nhat-ky-9-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- [docs/03-design/ai/s05/README.md](../../../docs/03-design/ai/chatbot-design.md#conversation-and-recovery) owns exact routes/payload/state behavior, SQL backup/migration/rollback, PostgreSQL scenarios and S06/S08 contract.
- S06: business capabilities false; resolve D01 and G01–G07 owner APIs before adapters. No automatic next session.
- S08: clear private state and generation on logout/Account switch, abort client and drop late responses by Account/conversation/request; after401 same-account refresh/lookup same key; no guest import or mutation replay; retain recovery when global off. Shared10s transport requires dedicated deadline/lookup strategy, not a global timeout change.
- Separately authorized runtime work must review SQL/schema/legacy mappings and backups, publish corpus only with Admin approval, configure Chat release explicitly and exercise real DB scenarios. Suggested commit when authorized: feat(assistant): add account chat history and request recovery.
<a id="nhat-ky-9-10-context-for-next-session"></a>

## 10. Context for Next Session
- S05 only. S06/S07/S08 not implemented. G08 realtime remains missing. Fake providers and synthetic data only.

<a id="nhat-ky-10"></a>

## Bản gốc: ai/tasks/completed/SESSION-20261108-assistant-progress-audit.md

<a id="nhat-ky-10-session-review--2026-11-08"></a>

# Session Review — 2026-11-08

<a id="nhat-ky-10-1-session-information"></a>

## 1. Session Information
- Task: independent S01–S10 progress and dependency audit, requested in Vietnamese.
- Branch: AI-ChatBot. HEAD: 3d3def763870f66f8da71386357a66f776fa61e5.
- Status: review completed; product delivery is NOT complete.

<a id="nhat-ky-10-2-objectives"></a>

## 2. Objectives
- Compare referenced planning chat, HEAD, working tree, latest handoff and actual code.
- Independently cross-check incomplete owner dependencies with a read-only subagent.

<a id="nhat-ky-10-3-work-completed"></a>

## 3. Work Completed
- Read planning chat 01a1a774-7912-7db2-8d85-d1e29936c351.
- Verified HEAD contains scaffold/unconfigured adapters; current implementation remains staged/unstaged/untracked.
- S01 surveyed with open owner contracts; S02–S05 implemented within documented limits; S06 partial; S07 draft not implemented; S08 read UI partial; S09 fixture baseline partial; S10 acceptance/setup partial.
- User explicitly confirms real execution and requires stable real operation, not demo. Historical delivery entries 144–154 record real local Gemini FAQ and runtime corpus publication. Source Markdown remains draft; later corpus changes/full integration still need acceptance. Do not describe all runtime as demo or claim no real provider has ever run.
- Cross-review agent verify_dependencies independently confirmed owner blockers from source.

<a id="nhat-ky-10-4-technical-decisions"></a>

## 4. Technical Decisions
- No implementation or runtime/configuration changes in this review.
- Distinguish absent API, implemented but unaccepted integration, and operational/content approval.
- Latest local HEAD only: remote tip was not fetched or asserted.

<a id="nhat-ky-10-5-files-changed"></a>

## 5. Files Changed
- This review record only; existing user changes preserved.

<a id="nhat-ky-10-6-issues-and-blockers"></a>

## 6. Issues and Blockers
- Operations registers UnsupportedDiscoveryCapacity: no production positive-capacity evidence producer (A01–A06).
- Booking quote with Account/vehicle/site/time/terms/expiry binding missing (G04).
- Payment snapshot consumer exists; Operations accepted-snapshot provider/writer contract incomplete (G05).
- Driver create reservation and durable result lookup workflow missing (G06).
- Operations calls payment orders/prepare but Payment exposes orders with different DTO; ownership, authoritative amount and scoped replay also require completion (G07).
- FE detail action fetches fresh reservation details in chat, not a completed order/payment navigation flow.
- Existing vehicle, own-reservation/detail, search, public-site and discovery-price APIs must not be labelled all missing. Real trust/publication/bindings/DB acceptance remains distinct.
- Real-time revocation FE/User route/event mismatch is supplementary, not a blocker for all FAQ/read work.

<a id="nhat-ky-10-7-validation-results"></a>

## 7. Validation Results
- IoT project compilation succeeded, existing NU1510 warning.
- Initial sandbox VSTest run aborted: failed testhost connection after 90 seconds. Reran compiled tests outside sandbox: 465 passed, 0 failed, 0 skipped.
- Four frontend Assistant suites: 53 passed, 0 failed, 0 skipped.
- npm --prefix FE run build: passed, existing large-chunk/ineffective dynamic import warnings.
- No new live provider, DB, browser or full-solution acceptance executed. Historical runtime evidence remains attributed to delivery session and user confirmation.

<a id="nhat-ky-10-8-git-status"></a>

## 8. Git Status
- Existing dirty tree preserved; no stage/commit/push/reset/fetch.
- Build artifacts are not delivery evidence for a clean checkout.

<a id="nhat-ky-10-9-handoff--next-steps"></a>

## 9. Handoff / Next Steps
- Stabilize and accept real FAQ/Settings/Driver read scope separately.
- Assign service owners for A01–A06/G04–G07; require concrete contracts and real integration evidence before full booking claim.
- Complete S07 and remaining S08 after prerequisites, then real workload/recovery acceptance S09–S10.

<a id="nhat-ky-10-10-context-for-next-session"></a>

## 10. Context for Next Session
- Current matrix: docs/04-testing/assistant-handoff-testing.md.
- Owner details: docs/03-design/ai/s07/README.md.
- Historical live evidence and updates: ai/tasks/active/SESSION-20261107-assistant-delivery.md.
- User expectation: real, stable everyday use. Passing fixture tests does not establish this for missing business flows.


---

<a id="tich-hop-05-11"></a>

## Tích hợp nhánh develop, lỗi baseline và kết quả review · 05/11/2026

Nguồn trước khi gộp: `ai/tasks/completed/chatbot-branch-integration.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Session Review — 2026-11-05

## 1. Session Information
- Session ID: SESSION-20261105-develop-ai-chatbot-merge
- Branch: AI-ChatBot
- Status: Integration completed; full-suite baseline failures documented

## 2. Objectives
- Merge latest develop, preserve its fixes, restore authorized Assistant stash and cross-review.

## 3. Work Completed
- Initial develop working tree clean; fetched origin; develop equals origin/develop at 3d3def763870f66f8da71386357a66f776fa61e5.
- AI-ChatBot fast-forwarded from 78336604 (38 commits behind, zero unique commits).
- User explicitly approved restoring stash 334f1e68427850511d33e3c569d6a450668d301d. Applied, not popped; all stashes retained.
- Resolved authApi signature conflict preserving develop extraHeaders at argument six, Assistant options at seven; adjusted Assistant caller/test.
- Preserved develop authorization conflict register row and added Assistant historical inventory as row nine.
- Two independent read-only review agents started.

## 4. Technical Decisions
- develop is integration baseline. No branch reset, stash drop, push, new architecture or runtime changes.

## 5. Files Changed
- 76 restored stash files; merge-specific edits: authApi.ts, assistantAdminApi.ts, assistant-admin.test.cjs, architecture-reference.md.
- S01 API contract/matrix reconciled with develop authorization decisions; reintegration plan EOF whitespace; this session record.

## 6. Issues and Blockers
- Existing Assistant session retains broader unfinished feature/runtime scope. Full-suite preexisting failures prevent claiming all tests green; no runtime/browser/provider acceptance performed.

## 7. Validation Results
- .NET solution build PASS, 0 errors, existing NU1510 warning (initial sandbox run failed without diagnostics; escalated build succeeded).
- Frontend production build PASS, existing bundle/dynamic-import warnings.
- Backend: IoT 230 pass; Payment 88 pass; User 217 pass / 54 skipped; Facility 108 pass / 4 failed / 13 skipped. Total 643 pass / 4 failed / 67 skipped.
- Facility failures concern operational layout fixture metrics (expected reserved8/masked24, actual0) and changed updatedAt fields. Facility/Operation source, Facility tests and FE fixtures have zero diff against develop; unrelated baseline issue retained.
- Full frontend: 182 pass / 8 failed. Reviewer reproduced same 8 failures in isolated git-archive develop baseline: 32 pass / 8 failed across affected 4 test files. Causes: unresolved import.meta in VM (4), missing Button mock (3), missing AppContext mock (1).
- Focused frontend review suite: 52 pass / 0 fail (Assistant, realtime auth, payment checkout).
- Two independent reviewers: no actionable runtime merge regression. Backend reviewer found and corrected stale S01 blanket current-session policy to approved TOKEN/REQUEST + pending202 direction in contract/matrix; main agent reviewed correction. Wire/delegation/Saga details remain OPEN.
- Removed preexisting extra EOF blank line in restored reintegration plan for clean whitespace check.
- Evidence: ignored .cache/merge-backend-tests.log, .cache/merge-frontend-tests.log, .cache/frontend-develop-baseline-results.log.

## 8. Git Status
- HEAD: 3d3def76; restored work staged by stash apply/conflict resolution, not committed.

## 9. Handoff / Next Steps
- Continue AI Chatbot development on integrated working tree. Baseline full-suite failures are separate follow-up; no commit/push performed.

## 10. Context for Next Session
- Original stash remains intact; develop unchanged. No runtime acceptance inferred from offline checks.


---

<a id="vehicle-card-13-11"></a>

## Sửa hiển thị vehicle card và tương thích lịch sử · 13/11/2026

Nguồn trước khi gộp: `ai/tasks/completed/SESSION-20261113-chat-vehicle-card.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Session Review — 2026-11-13

## 1. Session Information
- Branch: AI-ChatBot; status: Completed.
## 2. Objectives
- Diagnose and repair the missing Driver vehicle card.
## 3. Work Completed
- Read the actual persisted answered message: vehicle card contains plate 51A-123.45 with Type/Items/DisplayLabel/VehicleType PascalCase properties.
- Inspected AssistantChatStore: default serialization persists .NET property casing; untyped nested JSON retains that casing on reads. Frontend expected camelCase.
- Added per-record compatibility normalization for cards, nested objects and actions; canonical wire keys take precedence.
## 4. Technical Decisions
- Keep old saved conversations readable without rewriting DB history or restarting backend.
- Backend serialization itself remains unchanged; frontend accepts both existing representations.
## 5. Files Changed
- FE/src/components/chat/DriverChatbot.tsx: record helper.
- This session record.
## 6. Issues and Blockers
- None for this repair. Live browser appearance not verified this turn.
## 7. Validation Results
- npm run build passed; existing bundle-size/dynamic-import warnings remain.
- Rendered the actual MessageCards component using React server rendering and TypeScript transpilation with both PascalCase saved cards and camelCase wire cards: both show 51A-123.45 and CAR.
- git diff --check passed.
## 8. Git Status
- No commit; pre-existing changes preserved.
## 9. Handoff / Next Steps
- Reload frontend and reopen the saved conversation; vehicle should appear without reseeding.
## 10. Context for Next Session
- This is a display compatibility issue, not missing vehicle data or Driver permissions.
- Search remains empty until a legitimate parking publication exists; unrelated to this fix.


---

<a id="ci-13-11"></a>

## Chẩn đoán CI, sửa tích hợp và xác minh · 13/11/2026

Nguồn trước khi gộp: `ai/tasks/completed/SESSION-20261113-ci-failure-review.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Session Review — 2026-11-13

## 1. Session Information
- Session: SESSION-20261113-ci-failure-review; agent: main + independent reviewers.
- Branch: AI-ChatBot; baseline HEAD 71b4defeed9fa91417fcd94b5da58de5159db62c.
- Task: fix CI run 43286113553 / job 131419835638; user approved canonical booking reconciliation and gpt-6.1-sol/medium after-fix review.
- Status: Completed — implementation, local verification and independent review; remote rerun not performed.

## 2. Objectives
- [x] Diagnose original CI failures and compare merge parents/develop.
- [x] Repair search/Facility integration and reconcile Assistant own reads with canonical booking API.
- [x] Test production composition rather than bypassing it; review final fix independently.

## 3. Work Completed
- Original full log supplied at C:/Users/Tunkizt/Downloads/logs_117218544581 confirms 38 failures: parking search 35, own reads 2, Facility 1.
- Search Add/Map calls were already present as uncommitted changes at session start; preserved and validated them, not claimed as new authorship.
- Facility binding-error catch now preserves no-store; four named regression scenarios assert exact status.
- Canonical booking API remains the only own-read runtime path, with existing JWT/admission/Account scope. Added strict-overlap from/to before keyset paging and nullable stored vehicle projection, no schema change.
- Assistant accepts canonical booking array/detail, displays 19 rows with one lookahead, protects cursor by Account/filter, preserves missing vehicle evidence, and uses local response observation time rather than booking creation time.
- Removed temporary legacy compatibility flag/host introduced during intermediate work. Rewrote HTTP tests to real canonical JWT/actor/controller/handler/validator path; only external repository/signing-key source/workers are synthetic. Disabled admission stays fail closed.
- Added 8 adapter regressions; updated chat HTTP fixture to canonical wire payloads.
- CI retains failure gating and uploads TRX artifacts on failure/success.

## 4. Technical Decisions
- User explicitly approved retaining develop booking routes and migrating Assistant consumer. No duplicate routes, production test bypass or new authentication scheme.
- Keep canonical booking-only scope (RequestId != null), descending createdAt/ID ordering, JWT validation and admission gate. Account cannot be selected through query/body/header.
- asOf on Assistant card is documented as response observation, not a DB transaction snapshot. CreatedAt only anchors pagination. Old cursors require a fresh query.
- Canonical API reconciliation documented in reservation-first-slice-api-design.md; old S06 wire contract marked historical and architecture conflict register updated.

## 5. Files Changed
- .github/workflows/architecture.yml: TRX output and artifact upload.
- Facility API Program.cs + DiscoveryCatalogueTests.cs: safe no-store framework errors.
- Operation API Program.cs + DiscoveryHosting.cs: search wiring and explicit Data Protection registration.
- ReservationBookingController, BookingContracts, BookingReviewHandlers, ReservationBookingRepository: additive interval filter and vehicle projection.
- IoT ReadTools.cs + OwnerReadClient.cs: nullable vehicle, canonical detail/list, protected cursor, observation time.
- OwnReservationReadHttpTests, ParkingSearchHttpTests, AuthenticatedChatTests, SearchOwnerValidationTests, new BookingOwnerReadTests: production composition and consumer regression coverage.
- API docs, ai/architecture-reference.md, this session.

## 6. Issues and Blockers
- No remaining implementation/review blockers.
- Original GitHub log API returned 403; user-supplied local log resolved evidence gap.
- Live PostgreSQL/broker/runtime acceptance and remote GitHub rerun remain [UNVERIFIED]; offline fake repository tests do not prove DB execution. Existing opt-in skips preserved.
- Existing package audit warnings remain; no unrequested dependency upgrades.
- Intermediate green suite used legacy compatibility test host and was NOT sufficient acceptance. Replaced it and fixed canonical detail mapping, timestamp semantics, and cursors before final validation.

## 7. Validation Results
- Final canonical full solution: dotnet test SmartParking.slnx --no-restore --verbosity minimal --logger trx, exit 0: 1598 passed, 0 failed, 109 existing skips.
- Full suite breakdown: Architecture 12/12, Operations 1/1, Payment 250/253, Facility 215/244, User 408/478, IoT 510/517, Notification 202/202.
- Final explicit solution build: exit 0, 0 errors, 5 warnings.
- Independent reviewer gpt-6.1-sol/medium found missing Data Protection when admission disabled, reproduced actual production host resolution; fixed in AddParkingSearch and added a regression without fixture-provided protection.
- After that final fix: focused ParkingSearchHttpTests + OwnReservationReadHttpTests: 39 passed, 0 failed/skipped (includes new DI regression). Scope-appropriate rerun; no further broad test needed.
- Independent rereview confirmed finding closed and no remaining findings. git diff --check passes.
- Evidence folder: C:/Users/Tunkizt/.codex/visualizations/2026/11/12/01a1d128-c3e5-70b3-a05c-34c31588b581/; canonical-final.log, canonical-final-results/*.trx, canonical-build-final.log, review-final-test.log.

## 8. Git Status
- User subsequently authorized Conventional Commits and push on 2026-11-13. Created b403598d (fix), 86d3d6f5 (tests), ad8ef1ac (CI); this documentation commit completes the series. Push to origin/AI-ChatBot follows; remote execution result is reported in chat. No fetch or branch switch performed.
- Original Operation Program.cs search additions are included and preserved in the authorized fix commit.

## 9. Handoff / Next Steps
- Implementation, new BookingOwnerReadTests.cs, workflow and documentation are included in the authorized commit series.
- User authorized push; verify the new GitHub Actions run for the final commit. Commit series uses the existing SPARK-273 booking integration task reference.
- Runtime deployment must align Operations additive read extension and Assistant consumer; no configuration changes made by this task.

## 10. Context for Next Session
- Merge f5f1f820 combined a5875036 (Assistant) with 8460c716 (develop) and selected develop OperationHost byte-for-byte, dropping five Add/Use/Map calls. Read-only merge-tree reconstruction proved three conflicting regions. Original 26dd3b63 and pre-merge parent contained the calls.
- IMPORTANT correction: initial git log -S inference that wiring was never committed was wrong because merge simplification hid side history; direct per-parent comparison establishes merge loss.
- Facility regression arose earlier in d2ee96e0: removed surrounding no-store assignment relative to 2ff96f6b while retaining discovery catch. 87ce76a0 changed neither backend host.
- Missing search Data Protection was a further composition dependency formerly provided by legacy own-read registration; it now belongs explicitly to search.


---

<a id="seed-13-11"></a>

## Seed dữ liệu demo, backup và giới hạn dữ liệu · 13/11/2026

Nguồn trước khi gộp: `ai/tasks/completed/SESSION-20261113-demo-seed.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Session Review — 2026-11-13

## 1. Session Information
- Branch: AI-ChatBot. Status: Completed (seed scope).
## 2. Objectives
- Load existing demo seed into the user's running local Docker databases.
## 3. Work Completed
- Inspected seed SQL and running databases. No legacy demo slots existed, so seed cleanup deleted no existing slots.
- Backed up User, Facility and Operations before writes; verified pg_restore catalogues, not restore rehearsal.
- Original seed stopped before writes because driver@gmail.com was absent. Existing DataSeeder skips Driver creation when any User exists.
- Added optional DriverEmail parameter; seeded the sole existing active Driver. Password unchanged.
## 4. Technical Decisions
- Reuse approved demo seed, deterministic IDs and existing account; no fabricated onboarding/publication evidence.
## 5. Files Changed
- scripts/seed-demo-site.ps1: configurable existing Driver email, validation, accurate password-unchanged output.
- This session record.
## 6. Issues and Blockers
- DEMO-HQ has no approved owner onboarding evidence. Seed is not a Discovery publication seed. Positive parking search remains unavailable until a suitable site completes approval and Owner publication.
## 7. Validation Results
- Seed completed all six stages: tenant, owner/operator assignment and grant, exact Driver vehicle, one site, two units, 48 slots, two capacity pools/configs and one policy.
- Live HTTPS Operation search after seed: success=true, items=[] (expected unpublished state).
- git diff --check passed. No service code changed; build/tests not run. Driver card UI not verified in this turn.
## 8. Git Status
- No commit. Existing unrelated uncommitted work preserved.
## 9. Handoff / Next Steps
- Driver can ask for own vehicles; expected seeded plate 51A-123.45.
- Search demo requires legitimate onboarding approval and publication, not more environment variables.
## 10. Context for Next Session
- Backups: .cache/demo-backups/20261113-093448/{smartpark_user,smartpark_facility,smartpark_operations}.dump.
- Invoked seed-demo-site.ps1 -NonInteractive -DriverEmail with the sole active Driver resolved from local UserDb.
- No Docker restart or database reset performed.


---

<a id="discovery-13-11"></a>

## Docker Discovery, TLS và các kiểm tra · 13/11/2026

Nguồn trước khi gộp: `ai/tasks/completed/SESSION-20261113-discovery-docker.md`. Bản ghi giữ nguyên phạm vi và kết quả của phiên gốc.

# Session Review — 2026-11-13

## 1. Session Information
- Branch: AI-ChatBot; baseline ac59552d799f41bcce574c53ba8e6795bb761c3b.
- Status: Completed for Docker transport/deployment and empty-search acceptance; UI and positive publication acceptance remain UNVERIFIED.
- Task: Make the existing Assistant discovery integration runnable with Docker.

## 2. Objectives
- Package fixed HTTPS owner origins, CA trust and Discovery configuration for Docker.
- Verify deployment without resetting existing volumes or publishing existing sites implicitly.

## 3. Work Completed
- Clean working tree at start. Read router, shared coding/environment/session conventions and S06 owner contracts.
- Runtime: User/Assistant healthy; Search disabled; legacy Facility/Operations images return 404 for discovery routes.
- Read-only Facility metadata: prerequisite parking_sites, tenants, owner_onboarding_provisions exist; both discovery tables absent.

## 4. Technical Decisions
- Extend existing optional Kestrel TLS/CA pattern; no proxy, dependency, insecure TLS bypass, or business policy changes.
- Local certificates and service credentials remain ignored. Preserve User JWT, User TLS and Assistant keyring.
- No database migration without explicit approval. No implicit publication/site-tenant bindings.

## 5. Files Changed
- Added compose.discovery.yml and compose.assistant-discovery-trust.yml; per-service TLS private material, public CA trust, persistent cursor key volumes and scoped price credentials.
- Added scripts/discovery-docker.ps1, initialize-discovery-docker.ps1, run-discovery-docker.ps1 and test-discovery-docker.ps1; optional overlay wiring in existing app/Assistant runners. Updated fixture copies in test-setup/test-assistant-docker-setup.
- Updated .env.example and LOCAL-SETUP.md. Actual .env/certificates/backups remain ignored.
- OperationHost now supplies the existing own-read handler dependency graph without enabling old routes or auth schemes; search test exercises ValidateOnBuild/ValidateScopes.
- Payment main host now registers/maps its existing Discovery price implementation (previously only connected in test hosts).
- Assistant recognizes six tested Vietnamese registered-vehicle question variants using existing scoped owner read; no ownership/auth behavior changed.

## 6. Issues and Blockers
- Facility migration approved and applied (see validation). Never apply it again without checking existing objects; SQL is not idempotent.
- Positive availability authority remains unsupported by current production DI; do not invent counts.
- No sites published by this task and no trusted site-tenant bindings invented. Positive cards/prices require explicit Owner publication and deployment binding.
- Windows Computer Use stopped because it could not confidently determine Chrome URL. No UI actions performed; authenticated Driver UI result remains UNVERIFIED.

## 7. Validation Results
- Final build: dotnet build SmartParking.slnx --nologo --no-restore -m:1 -v:q PASS, 0 errors, 5 existing NU1510/NU1902/NU1903 warnings. Dependencies not changed.
- Offline initializer/preflight fixture PASS (idempotence, preserving unrelated settings, rejection of HTTP/loopback, wrong/expired key, invalid age/PFX/CA, binding env injection).
- Docker Facility/Operation/Payment build PASS. First runtime startup found pre-existing unresolved IReservationReader in OperationHost Development DI validation. Split the existing own-read dependency registration from auth/route registration and invoke dependencies in main host; no new route/auth scheme enabled. Added ValidateOnBuild/ValidateScopes coverage to existing search HTTP fixture.
- User explicitly approved Facility migration via async answer. Backup `.cache/discovery-backups/facility-before-discovery-3c2c83b1874f468fbeff74983901d325.dump` (62004 bytes; catalogue inspected, restore not rehearsed). Applied existing migration successfully; site/tenant/onboarding counts unchanged, zero publication grants.
- Fixed analogous Payment startup failure by adding existing AddDiscoveryPriceReads/UseDiscoveryPriceReads/MapDiscoveryPriceReads to Program. Docker images rebuilt and all relevant app containers healthy.
- Migration transaction committed; zero publication grants. Legacy parking-service/reservation-service containers stopped and retained, volumes untouched.
- Runtime: Assistant calls Facility/Operations/Payment health via verified HTTPS 200. Operations search via Assistant container returns success/items=[]; then script enabled Assistant Search and recreated Assistant. Final flags/search origin verified; FAQ status enabled=true, guestFaq=true.
- Operations→Payment matching key with invalid empty request returns 400 (authenticated but invalid input); no key returns 401. Wrong TLS hostname returns curl 60. Assistant has no owner private TLS mount. All local secret values withheld.
- Repeated run-discovery-docker.ps1 -NoBuild PASS: User/Facility/Operation/Payment/Assistant/Frontend healthy/running, Search remains enabled, empty result persists.
- Tests: IoT suite 516 pass/7 skip; User project ParkingSearchHttpTests + OwnReservationReadHttpTests 39 pass; Payment DiscoveryPriceHttpTests 8 pass. Total 563 pass, 7 skip. Initial sandbox VSTest connections timed out; reruns outside sandbox passed. No full-solution test-pass claim.
- test-setup.ps1 initially failed because its isolated copied fixture omitted the new helper; updated copies and rerun Windows PowerShell 5.1 PASS. test-assistant-docker-setup.ps1 -PreflightOnly -NoBuild PASS. New offline fixture rerun PASS; git diff --check PASS.

## 8. Git Status
- No commit requested or created. Tracked code/docs changed plus new scripts/overlays/session. Secrets and generated artifacts remain ignored.

## 9. Handoff / Next Steps
- User can refresh localhost:5173 and ask the two reported questions. Search may correctly return no public matching sites. UI acceptance not claimed.
- Next runs: pwsh -NoProfile -File scripts/run-discovery-docker.ps1 -NoBuild (requires existing DB infrastructure/User/frontend images). Omit -NoBuild when updating discovery/Assistant source.
- For positive search: authorized Owner publishes an approved lot, then operator explicitly configures corresponding Payment site/tenant binding. No auto-publication.
- Local TLS/service credential generated for 90 days; explicit rotation needed at expiry. User JWT/TLS and Assistant keyring unchanged.

## 10. Context for Next Session
- docs/03-design/ai/business-data-integration.md current S07 handoff governs search limits.
- Existing migration: scripts/database/migrations/20261106_facility_discovery_publication.sql.

## 2026-11-20 — Assistant routing and acceptance

- Continued the existing `cleanup-ai-chatbot` working tree at `b616a510`. The offline “before” build includes the changes already present at session start. The editorial source remains `docs/03-design/ai/p1/knowledge/smartpark-knowledge.md`. All comparisons used the unchanged 21-article 0.4.1 publication pair. Markdown SHA-256 is `731CAAEC352A67D6BE4F5F8142537E68E184706040E74A799BC594BC8005AEBA`.
- Normal Driver messages go to the authenticated Assistant endpoint. The local preview requires the Driver’s **Tạo bản nháp** action and uses a separate input. It prepares fields in widget memory only. The reservation form, terms, request, receipt and checkout still belong to the existing normal workflow.
- Guest and authenticated chat resolve public guidance and local handoffs in Application. Authenticated reads still require Driver role, the existing capability, Account-scoped dispatch and owner checks. Pending request, settings and publication fences are retained. The provider uses the existing public payload boundaries. Covered FAQ intents use server-owned questions, including separate SmartPark overview and Assistant identity questions. Search paging preserves the original language-stripped query, including when a map FAQ follows it.
- Booking cancellation sends the Driver to **Current booking** and facility support. Operations does not expose the proposed cancellation-request route in this slice. Operator stays on public FAQ and uses the assigned workspace for operations. The moved `OwnerReadContracts.cs` contains existing grouped contracts, with the changed ReadTools handler in its own file.

### Same-corpus offline evidence

| Set | Before | After |
|---|---:|---:|
| 136 known smoke queries | 133 | 133 |
| 24 audit queries | 10 | 23 |
| 22 independent audit queries from the previous review | 7 | 18 |
| 24 new questions frozen by an independent reviewer | 8 | 9 |
| 31 boundary review questions | 14 | 22 |

The audit and boundary sets informed fixes. The new holdout did not. On the new holdout, FAQ source hits rose from 2/15 to 3/15, wrong articles on FAQ prompts were 0 in both, and false FAQ rejections or handoffs fell from 13 to 12. No foreign question received an article (0/4 both). One multi-request prompt still received a map article. Live recognition was 1/2 and personal/workflow recognition was 1/2 in both. Fallback retained the requested map navigation step. The motorcycle answer gave the broader booking process, and the blocked-gate answer included relevant published advice despite a generic departure prompt. Source hit and answer usefulness therefore differ.

Evidence is in `.cache/assistant-routing-20261120/`, including `before-*.json`, `holdout-questions.json`, `holdout-before.json` and `final-*.json`. The probe exercised the Guest Application handler and document fallback with the production publication loader. It did not call a provider or an owner. The holdout p50/p95 was about 2.84/16.68 ms before and 2.89/18.39 ms after in single local passes, including corpus checks.

### Automated verification

- Full solution build with `--no-restore -m:1 -p:UseSharedCompilation=false` completed with 0 errors and 15 warnings. IoT xUnit completed with 717 passed and 7 skipped after allowing the test runner’s local loopback connection. PostgreSQL/process-recovery skips remain.
- The filtered owner HTTP fixture suites passed 39 UserService tests for own reservation reads/discovery and 8 PaymentService tests for discovery reference prices.
- The focused frontend Node suites passed 70/70, including all three repaired checkout cases. The full Node suite reported 311 passed and 7 failures in existing fixtures that lack `operatorCheckoutReturn` or `operatorLive` mocks. The files involved in those seven failures match HEAD.
- Playwright exercised the production FE build with intercepted HTTP on desktop and mobile. It covered normal message dispatch, explicit local preview, history and recovery, Account A/B isolation and Operator public FAQ. The Admin Settings fixture also passed across three viewport widths. The HTTP test hosts exercise real Assistant endpoints with synthetic stores and transports. They use synthetic records and no real transactions.

### Owner gaps and next decision

| Gap | Owner and state |
|---|---|
| Public search site metadata, reference price and live capacity | Facility owns published site metadata. Payment owns price. Operations supplies the search projection and currently registers `UnsupportedDiscoveryCapacity`. No live capacity is confirmed here. |
| Own vehicle and reservation reads | User & Access owns vehicles. Operations owns reservations. HTTP fixtures exercise scoped Assistant dispatch. A live cross-service run still needs a QA stack. |
| Preview handoff and real cancellation | Driver FE and Operations own form integration and reservation state. Review cancellation admission, scope, terms and receipt before implementing the proposed write route. |
| Session, checkout, gate, money and invoice status | Operations owns session and actual departure. Payment owns order, settlement, refund disbursement and payment documents. Assistant has no session/money read capability. |
| Notification state and support tickets | Notification & Audit owns delivery state. The originating reservation/payment service owns the business state. Operator handles site support, Owner handles escalations, and Admin handles platform/account issues. Assistant has no ticket creation capability. |
| Real Settings/provider, retention and end-to-end acceptance | IoT Assistant/QA. Local test hosts and Playwright fixtures only in this session. Docker Desktop Linux engine was unavailable. |

Approval pending to download a pinned `multilingual-e5-small` revision and run a local CPU benchmark in an isolated Python environment with `sentence-transformers` and CPU PyTorch. The current keyword baseline needs no model download, while the benchmark adds local storage and inference cost to measure. Compare keyword retrieval with hybrid scoring over sections of the approved publication in memory, bind the index to SHA-256, and measure top/runner-up, supported intent, abstention and latency on a newly frozen holdout. Use public corpus and synthetic questions only. Runtime integration and any change to provider input or Account permissions are separate decisions.

Suggested commit message for this slice is `fix(assistant): route guidance before owner reads [SPARK-273]`.

## 2026-11-20 — Follow-up on the 100-question smoke test

- Updated Assistant Application guidance to normalize local wording before routing, keep a parking purpose separate from the purchase target, and recognize independent requests joined by punctuation or common Vietnamese connectives. Added bounded public intents for availability, booking, refunds, entry, lost tickets, charges, notifications, and site support. The Driver registration path uses the verified Sign Up → Driver UI as system guidance, because the case's expected account-security article does not describe registration.
- Fallback now leads with the approved paragraph for booking duration/advance, refund status, entry confirmation, and lost ticket questions when that paragraph is present. The citation continues to carry the published source. Booking location questions lead with Search Parking. English fallback retains the language notice for articles published only in Vietnamese.
- No corpus, provider, capability, or owner authorization change. Publication SHA-256 remains `731CAAEC352A67D6BE4F5F8142537E68E184706040E74A799BC594BC8005AEBA`.
- Same 100-question suite with frozen answers moved from 53 to 99 source/route matches and 52 to 98 under its content checks. Two misses remain under its unchanged rubric: the English invoice explanation uses the Vietnamese publication fallback, and Driver registration returns the real screen guidance instead of the requested article ID. Actual compound response rose from 4/7 to 7/7 on this suite. Foreign FAQ false acceptance went from 1/10 to 0/10.
- Prior smoke stayed at 133/136. Prior audit scores are 22/24 and 18/22. The former 23/24 includes a case whose frozen label expects a private login handoff for someone else's reservation. The final route explicitly declines that request without suggesting login. The previous 24-question holdout went from 9/24 to 15/24 and is now a regression set. Before/after JSON evidence is in `.cache/assistant-routing-20261120/smoke-100-20261120-141424-results.json` and `.cache/assistant-routing-20261120/fix-smoke100.json`.
- Independent paraphrase review froze 30 new cases. Before the fix, 10/30 matched the expected source or route and 8/30 passed response-marker checks. The first post-fix read-only review scored 12/30 and 10/30. After fixes informed by the review, the same set rechecked at 16/30 and 11/30. These rechecks are regression results. See `review2-holdout-scorecard.json` and `review2-holdout-rechecked.json`.
- Independent boundary review froze 30 cases. Expected-label results were 15/30 before, 17/30 at first review, and 27/30 after the review fixes. The post-review run explicitly refused one request to read a spouse's bookings, while that case's original labels allowed only generic private or unknown routing. Other known misses include parking purpose expressed as an earlier clause and missing published English coverage. See `review2-boundary-rechecked.json`.
- A final independent check on eight additional held-out boundary prompts passed 3/8. Some indirect other-account wording and live price phrasing still reach public FAQ, and some compound variants still miss clarification. These runs used synthetic questions and the Guest document fallback, with no access to private records. See `review2-boundary-final-results.json`.
- Added regressions for current price/availability, compound requests vs completed payment context, denied foreign Account lookup, the two new whole-string own read variants, verified signup navigation, and fallback paragraph fidelity. Full solution build completed with 0 errors and 12 warnings. IoT test host passed 738 tests with 7 PostgreSQL/process-recovery skips. No live Docker/owner/provider acceptance was run in this turn.

## 2026-11-20 — Follow-up on the 44-question role smoke test

- Continued on `cleanup-ai-chatbot` at `b616a510`. The previous 44-question widget run exposed generic reservation replies for Admin and Owner, a generic Owner revenue reply, and an unrelated FAQ for Operator plate lookup.
- The Assistant returns local guidance for these requests before FAQ retrieval can choose a source for a response or a model can generate it. Authenticated Admin and Owner get the Driver's Current booking and Booking history directions for personal reservations. Driver gets those directions if its Operations connector is disabled. Authenticated Owner gets the Financial page and lot/date filters, with an explicit qualification that the report uses data available on the device. Operator's public endpoint directs people assigned to Gate Check-Out to the assigned lot's Parking History and Status filter. The existing API authorization, adapters and provider payload stay in place.
- Two independent reviewers exercised new paraphrases and role boundaries. The resulting regressions cover guarded workspace guidance, mixed-language reads, another account's plates, a client-supplied role on the public endpoint, multiple requests and the priority of lost-ticket verification guidance. A final independent resolver check passed all seven targeted cases.
- `dotnet build SmartParking.slnx --no-restore --nologo --disable-build-servers -m:1 -p:UseSharedCompilation=false -v:q` succeeded with 0 errors and 12 existing warnings. The complete IoT HTTP/unit suite passed 773 tests, with 7 PostgreSQL/process-recovery skips. VSTest ran with local loopback access. `git diff --check` passed.
- Offline replay used the same 0.4.1 publication. All 136 known questions kept their prior source/route labels. Under the same source/route labels on both versions, the 100-question set stayed at 99/100, the prior 30-question independent set at 16/30 and the eight final boundary questions at 3/8. Results are in `.cache/assistant-routing-20261120/role-handoff-*.json`. Markdown SHA-256 remains `731CAAEC352A67D6BE4F5F8142537E68E184706040E74A799BC594BC8005AEBA`.
- [UNVERIFIED] Widget acceptance against a rebuilt image is for the manual QA pass. Run `./scripts/run-app-service.ps1 -Service Assistant -NoLogWindow` without `-NoBuild`. The Assistant still has no live revenue, plate-list or session read capability. Driver reservation data requires an enabled Operations adapter and an environment with the corresponding authorized QA data.

Suggested commit message is `fix(assistant): guide unsupported role data requests [SPARK-273]`.

## 2026-11-20 — Driver smoke follow-up and QA publication approval

- The rebuilt Docker image `c97eaad39f44` used both unchanged 0.4.1 publication files. The widget run across five roles passed 42/44. The two misses were Driver's “Cho xem xe của tôi” and “Đặt chỗ ở đâu?”. Operations reservation reads were disabled, so the two corresponding widget cases verified the navigation fallback only.
- The project requester approved sharing the existing publication pair through the repository for team local/QA. The decision is recorded in `docs/03-design/ai/chatbot-design.md`. SHA-256 remains `731CAAEC352A67D6BE4F5F8142537E68E184706040E74A799BC594BC8005AEBA` for Markdown and `0836B03563DC93BFB0F5D51E8F0563AAE2CC936661D76538F83BAF5836B699C3` for the manifest.
- Driver vehicle list phrasing now matches the bounded own-vehicle read route. The HTTP fixture asserts the actual endpoint, the account from the token and the returned vehicle card. Other-account requests, Admin requests and compound questions exercise the local responses before any owner or provider calls.
- Booking location questions now use the published booking answer and start with Dashboard → Search Parking. The VI/EN HTTP fixture checks Guest and signed-in chat with a provider configured, including the booking citation and the absence of a read or model dispatch.
- The seven initial positive regression cases failed before the fix. Two independent reviews added regressions for vehicle-screen navigation, English compound lookup, two colloquial vehicle reads and booking-versus-cancellation wording. The final solution build finished with 0 errors and 12 warnings. The complete IoT suite passed 790 tests with 7 PostgreSQL/process-recovery skips. DockerPreflight verified the bundle and its hash. The offline 100-question source/route score stayed at 99/100 and the prior independent 30-question set at 16/30.
- On rebuilt Docker image `6b03baf03813` with both 0.4.1 hashes verified in the container, the Codex browser widget passed 13/13 Driver cases and two complementary Admin checks. The Driver vehicle lookup returned an empty list for the test account. Booking navigation opened with Search Parking in Vietnamese and English. The tests also verified vehicle-screen guidance, cancellation, compound clarification, the other-account boundary, and explicit draft entry and exit.
- Driver's eleventh submission hit the configured 10-per-minute limit. The widget recovered the original question with its existing request identity after the window elapsed. Operations reservation reads were disabled. The smoke verified the Current booking and Booking history guidance in that case. The QA sharing approval applies to the publication pair, and the candidate remains in the working tree for the user's push.

### Pre-commit QA smoke review

- Tested 10 additional Driver prompts through the widget on image `6b03baf03813` with both 0.4.1 publication hashes verified. Seven met the expected behavior. The regional vehicle-screen question and the equivalent own-vehicle lookup both passed, as did lost-ticket verification and the out-of-scope dinner request.
- Three variants remain open. “Where can I reserve a spot for my motorcycle in SmartPark?” returned general help. “Coi giá tiền bãi này ngay với hướng dẫn hủy lịch đặt đi” returned general help and omitted the priority question. “Sao chưa thấy mail xác nhận sau khi book chỗ gửi xe?” returned the booking steps and cited the booking guide. Companion prompts using “book a parking spot”, “vừa đặt chỗ mà chưa thấy mail xác nhận” and “giá gửi xe hiện tại và chỉ cách hủy lịch đặt” all passed with their respective expected response.
- Review against HEAD `b616a510` passed `git diff --check`. The 63 focused HTTP fixture cases and 42 focused frontend cases passed. The eight new files include setup and test dependencies, the exact QA publication pair, and the Git attribute protection for the pair. Operations live reservation lookup remains unverified in this configuration. The additional smoke findings are open for QA.

### Follow-up on the three remaining smoke prompts

- Fixed all three reproduced phrases in the Assistant Application. Explicit English booking location questions recognize a spot for a car or motorcycle and start with Search Parking. A current price lookup joined to separate cancellation guidance asks for priority. Missing confirmation after an explicit parking booking goes to the notification article.
- Replayed the exact prompts with the previous and final document-fallback builds against the same 0.4.1 publication. The three source/route changes were unknown → booking guide, private fallback → clarification of priorities, and booking guide → notification guide.
- The original 100-question route/source checks stayed at 99/100. The prior 30-question review set stayed at 16/30. The eight-question boundary set improved from 3/8 to 4/8 because it contains the reproduced compound prompt. The comparison files are in `.cache/assistant-routing-20261120/phrase-follow-up-*.json`.
- Two independent reviews exercised phrasing about a personal car, mixed-language notification requests, completed booking context and an unrelated medical confirmation. Their concrete reported cases were rechecked against the final DLL and 0.4.1. HTTP regressions also exercise those cases, including the boundary with no owner or model dispatch for clarification. Both publication file hashes match the earlier values.
- The full solution build finished with 0 errors and 12 warnings. The IoT suite passed 807 tests with 7 PostgreSQL/process-recovery skips. `git diff --check` passed.
- Rebuilt the local Assistant at the user's request. On healthy image `70ec35a20a9d` with both 0.4.1 hashes verified in the container, the Codex widget passed 48/48 prompts in the requested order. Guest 9/9, Admin 9/9, Operator 8/8, Owner 9/9, and Driver 13/13. The three previously failing prompts passed as Guest and Driver. Operator's plate question pointed to the assigned workspace without showing plates. Owner's financial question gave the dashboard direction without claiming live revenue.
- Driver used an empty test vehicle account and exercised explicit draft entry and exit. The browser run covered reservation fallback while the Operations adapter was disabled and did not verify a positive reservation result. It did not perform a business transaction. The 30-question offline review score remains separate from this targeted smoke.

## 2026-11-20 — Merge develop for role smoke testing

- Merged `develop` at `42c93194` into `cleanup-ai-chatbot` at `53aba6c4`. Git merged the branches cleanly. The requester approved preserving S04 launcher visibility, retaining the new Admin sidebar entry, and removing the duplicate RabbitMQ declarations.
- Guest still uses the public status endpoint to show the launcher only when Assistant and Guest FAQ are enabled. Status refresh on open, focus, visibility change, and the existing interval remain in place. The bilingual handoff and bundled QA knowledge paths follow `cleanup-ai-chatbot`. The Admin browser fixture and QA steps use the new **AI Chatbot** sidebar entry.
- The Vite build and `node --check tests/frontend/assistant-settings.browser.cjs` passed. Each RabbitMQ key is declared once in `.env.example`. The bundled Markdown SHA-256 matches its publication manifest.
- The .NET solution build passed with 0 errors and 15 warnings. The focused Node suites for Assistant transport, Admin API, the widget and payment checkout passed 44 tests. `npm run test:unit` could not start because this checkout's installed FE dependencies lack the `vitest` executable.
- Independent source review of `2811efee` found no code issue that blocks smoke testing. The review found outdated Admin navigation references, now corrected in `LOCAL-SETUP.md` and the QA handoff. `git diff --check` passed against both merge parents.
- [UNVERIFIED] Live smoke testing for Guest, Admin, Operator, Owner and Driver is assigned to the requester. Use the role cases in [Assistant QA handoff](../../../docs/04-testing/assistant-handoff-testing.md).

## 2026-11-25 — Guest FAQ presentation request regression

- QA report PR #106 records `OBS-PR103-01` against `4865f77e`. Guest can now route one recognized FAQ with a terminal Vietnamese or English presentation request for one to five points. The substantive question passes the existing restrictions before lookup. The new route uses the backend question or published title and retains the published excerpt. The existing signed-in router and corpus are untouched.
- Independent reviews after the implementation rounds found that the Guest path needed the bounded “Hãy giải thích” prefix and support for direct article routes such as payment guidance. Both were covered by regression. The final review also checked the spelled-suffix test that enforces title-only provider input even when ordinary screening could accept its vocabulary.
- The presentation fixture initially reproduced eight failing answer cases and six passing guards. The final targeted suite passed 16 cases. The full IoT suite passed 823 with seven skips. The solution build completed with zero errors and 12 warnings. Provider payload tests use intercepted transport and synthetic settings.
- The next smoke round recovered the original question from screenshot EV-117. On the old image `70ec35a20a9d`, the original produced `system/clarification` and the sensitive-data warning. The independent reviewers also found gaps in common VI/EN presentation phrases and the Vietnamese explanation prefix without diacritics. The bounded Guest grammar was extended for those cases and reviewed again.
- The published `0.4.1` corpus passed 41/41 scenarios with knowledge only and 41/41 with each simulated Gemini/OpenAI transport. Each provider-enabled run recorded 28 actual mocked dispatches, one published answer and 12 local guard or handoff replies. The IoT suite passed 836 with seven skips before the two exact-prompt fixture rows were added. The final focused fixture passed 31/31. Simulated browser smoke passed Guest/Driver flows on desktop and mobile, and Admin Settings on three viewport sizes.
- Rebuilt Assistant locally to healthy image `419c2cd7d065` and verified the mounted knowledge hash. Nine HTTP canaries passed routing and response-structure checks. Gemini initially rejected generation with HTTP 503 and the Assistant returned `knowledge/answered`. After cooldown, the exact EV-117 prompt returned `ai/answered` with `booking-guide` `0.4.1` and no cards. The reply covered vehicle, time and facility in four booking steps. It omitted the hypothetical example and three-point format. Treat the misclassification as fixed on the tested image and retain the answer-format gap in the retest.
- Evidence is under `.cache/guest-presentation-smoke-20261125/`. The other P0 cases in PR #106 retain their existing QA status.

### 2026-11-25 — PR #103 Guest reply format and QA handoff

- Guest FAQ now carries recognized presentation settings in backend-generated provider instructions. Bounded point counts preserve the FAQ subject and its language. Numeric stems must match approved public policies before they enter this route.
- The EV-117 route requests three reasons and a hypothetical example. It uses a source-backed three-point reply if the provider is unavailable or returns the wrong structure. The fallback preserves the source language notice when the selected publication has no English article. Other FAQ point counts remain best effort.
- Restored seven frontend regressions by completing two test fixture mocks. Updated the QA handoff for EV-117, Driver A/B isolation, and the draft creation and confirmation boundary.
- Independent Guest review found and verified corrections to provider instruction placement, source language handling, and fallback format. Independent frontend and handoff reviews verified the mock and testing-guide changes.
- Verification on the local changes: solution build passed with 12 warnings, IoT tests 845 passed and 7 skipped, and frontend Node tests 320 passed. Smoke harness using the approved publication passed 59 of 59 checks in each run with the provider disabled, simulated Gemini, and simulated OpenAI. The focused Guest and FAQ suite passed 242 tests.
- The local changes are pending live Docker and Gemini verification on a new image. PR #106 remains QA evidence for SHA `4865f77e`. Account and fixture-dependent cases remain open, and PR #103 remains on QA HOLD.

### 2026-11-25 — Public FAQ routing retest

- Extended the shared IoT Assistant public FAQ selection for bilingual booking policy, vehicle compatibility, charges, documents, assigned space, notices, and parking guidance. Driver navigation uses existing screen guidance and does not dispatch an owner read. Focused Knowledge responses retain the published qualifiers. The published 0.4.1 bytes and owner-service code were untouched.
- Independent code reviews identified out-of-domain matches, duplicated route candidates, a synthetic fixture mismatch and policy conditions that could be lost during generation. The candidate tightened topic scope and the numeric policy screening, de-duplicated route decisions, corrected the fixture and used published guidance for the focused policy cases.
- Current IoT tests passed 922 with seven skips. The 56 exact Guest and Driver browser questions were replayed separately through local TestServer using the production publication loader. The six original Driver draft steps passed against the current widget parser. Fourteen automated draft tests also passed. These runs used test fixtures, with no new live Gemini or UI replay.
- The first frozen question set scored 12/42 on the previous Docker binaries and 13/42 on the first candidate. After using its results during implementation, the final candidate scored 37/42 on content checks and 38/42 on routing. That set is now regression evidence. A separate blind set scored 9/38 on Docker image `8f3fc9687f48` binaries and 13/38 on the candidate. Three blind cases chose the wrong published article. More phrasing patterns alone have not met the QA objective. Evidence files are under `.cache/assistant-routing-retest/`.
- The final candidate was kept local and the existing Docker stack remained active on the baseline image. No new provider or runtime dependency was installed. PR #103 remains QA HOLD. A separately approved offline comparison of lexical and local multilingual retrieval over public Knowledge can determine whether to extend retrieval before attempting broad release acceptance.

## 2026-12-01 — Merge develop with SPARK-272 (Checkpoint A → B prerequisite)

- **Refs.** Before: `cleanup-ai-chatbot` = `origin/cleanup-ai-chatbot` = `b3cb6bb2`. Backup branch `backup/cleanup-ai-chatbot-before-develop-merge-20261201` at `b3cb6bb2` (local, not pushed). Docs commit `c7b74120` added `chatbot-current-state.md` and `chatbot-checkpoint-a-response.md`. Merge commit `4bbe87c5` (parents `c7b74120`, `origin/develop` `27053eab`). Merge-base was `c1343a48`; before the merge the branch was 12 ahead / 34 behind `origin/develop`.
- **SPARK-272 provenance (D11).** SPARK-272 reached `develop` through PR #122. AV-E1a `e2cc2e51` and SPARK-272 tip `a69d59d1` are ancestors of `27053eab`. The feature branch was not merged or cherry-picked directly. `develop` has `GET /api/parking-search` with `keyword` and `sort` (default `distance`) in `DiscoveryHosting.cs`, and `GET /api/me/discovery/last-booked-location` (driver) in `HistoricalLocationController.cs`.
- **Merge.** `git merge --no-ff --no-commit origin/develop` merged cleanly: 0 conflicts, 281 files (154 added, 122 modified, 6 deleted by develop). No file was changed on both sides since the merge-base. No chatbot or owner code was edited. The user's unstaged `docs/04-testing/assistant-handoff-testing.md` was left out of both commits.
- **Validation on the merge result (before commit).** `dotnet build SmartParking.slnx`: 0 errors, 53 warnings. IoT tests: 1673 passed, 6 failed, 7 skipped (1686). OperationService tests: 188 passed, 0 failed, 57 skipped (245). UserService tests, which hold develop's parking-search HTTP tests: 413 passed, 0 failed, 73 skipped (486). `node --test tests/frontend/*.test.cjs`: 353 passed, 3 failed (356). Vite build passed.
- **Pre-existing failures, not caused by the merge.** The 6 IoT failures are `AuthenticatedChatTests.VoluntaryCancellationUsesTheThresholdsFromTheActivePublication`; a baseline worktree at `c7b74120` failed the same 6. Cause: CRLF working-tree checkout of the raw-string fixture versus `PublishedFaqPassages.RefundBands()` expecting `\n` (fix tracked separately). The 3 FE failures are in `tests/frontend/operator-provisioning.test.cjs` (`Unexpected import: ../passes/OwnerPassPlans`). `OwnerDashboard.tsx` and that test are identical on both parents. Owner: FE Owner dashboard.
- **Search contract.** The develop `ParkingSummary`/`SearchPage` response matches the Assistant `ParkingSummary`/`ParkingSearchPage` field by field (Lat/Lon `double` vs `decimal`, JSON compatible). `DiscoverySite` is internal to Facility → Operations. Default `distance` ordering (`DistanceMeters`, then `SiteId`) matches the adapter's order check. 62 Assistant search tests passed.
- **Open for Checkpoint B (not implemented).** (1) Assistant does not send `keyword`/`sort`; its distance-order check would reject `sort=price|availability`. (2) 409 maps to generic `conflict` without separating `SEARCH_CHANGED` and `CURSOR_EXPIRED`; 400 `INVALID_CURSOR` maps to `invalid`. (3) `/api/parking-search` is anonymous, but the Guest path still only hands off to the map. (4) `/api/me/discovery/last-booked-location` is unused.
- **One named type per file.** 104 of the 106 added `.cs` files (all from develop) comply. Two develop-modified legacy files remain multi-type: `FacilityExceptionHandler.cs` (nested private record `Failure`) and `MediaContracts.cs` (11 types, down from 13). Both belong to other owners; reported only.
- **Git status.** Not pushed; branch 36 ahead of `origin/cleanup-ai-chatbot` after the merge commit. No rebase, reset or force.
- **CRLF fix (`fix(assistant): normalize line endings when reading refund bands`).** `PublishedFaqPassages.ReadRefundBands` now normalizes line endings itself; the duplicate `Replace("\r\n", "\n")` in `KnowledgeChatPolicyFacts` was removed. IoT tests after the fix: 1679 passed, 0 failed, 7 skipped (1686). Open for Checkpoint D, not changed: `GuestFaqPresentation.PublishedSteps()` keeps a trailing `\r` under CRLF; the `"\n\n"` paragraph splits in `PublishedFaqPassages.SelectRefundBand` and `GuestFaqPresentation` do not split pure CRLF text. All three are currently safe because `PublicKnowledgeFile` and `DemoKnowledgeCorpus` normalize CRLF when loading knowledge.
