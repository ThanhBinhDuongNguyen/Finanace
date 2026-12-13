# Finance — implementation and acceptance

Updated 2026-11-25. Baseline: Finance workbook sheets MoSCoW build, BR FIN, Handoff and UAT r2. This is an implementation record, not evidence that every business rule or legal requirement has passed.

## Implemented controls

| Area | Implementation | Verification |
| --- | --- | --- |
| Access | Cookie identity, API role checks, scoped EF queries, scoped CSV/download | API authentication/scope tests |
| DoA | Configured role/operation approval limits; no client-supplied identity; independent payout receiving-account change with history/stale proposal guard | API monetary-limit test and extension account/refund tests |
| Import | Read-only preview, explicit commit, canonical fingerprint, row source identity, quarantine, legacy source-key lookup | API preview/idempotency tests, CSV parser tests |
| Classification | Effective mapping, no overlap/version collision, retry Unmapped, use event date, transactional exceptions | API reclassification test |
| Reconciliation | Signed statement allocations, order links, one/many bank allocations, bank/statement/order caps, server policy tolerance, independent checker | API allocation tests and browser workflow |
| Exceptions | Open/WaitingExternal/PendingApproval/Closed, verified result or accept-variance proposal, independent reviewer, evidence and activity history | API state transition tests |
| Ledger | Balanced debit/credit, event unique key, conflicting retry rejection, month normalization, transactional period recheck, reversal, approved reopen | API journal/period tests |
| Refund | External confirmation, remaining eligible cap, source retry, independent internal request approval, no payment execution or physical inventory update | Extension SQLite tests |
| Cost | Frozen FIFO/weighted-average policy, receipt layers, provisional/final delta, return QC restock cost reversal and quantity cap | Extension SQLite tests |
| Delivery fee | Source event dedup, evidence, links existing statement or posts a single fee journal; future duplicated fee import rejected for manual linking | Extension SQLite tests |
| Documents | Bytes/hash, versions, immutable reviewed revisions, independent review, scoped download | Extension SQLite tests |
| Reports | Ledger accounts, management revenue/cost/profit, matched bank cash, source status, snapshot/definition, scoped CSV and journal drill-down | API cash/scope tests |
| Source authority | Version/checkpoint/mapping/open-work manifest, Admin proposal and Checker approval, old writer locked, rollback guarded | API source-switch test |

## Acceptance boundaries requiring further evidence

- Legal invoice issuance, statutory fields/timing, signing/provider integration and retention policy require a confirmed provider and legal validation. Document verification currently confirms evidence review only.
- H02 and H07–H13 have local finance models and related controls, but live OMS/WMS/Procurement transport, schema/envelope/retry interoperability and real-shop UAT are not accepted by local tests.
- Source switching preserves local IDs and an open-work/mapping manifest. Live connector checkpoint handover, historical alias transformation and external writer shutdown require connector-specific acceptance.
- P&L, cash flow, trial-balance movements and journal quality now use the scoped management-report API. Retail/channel/store/customer/inventory charts remain labelled illustrative. Complete statutory statements require approved account mappings, confirmed opening balances and operational source coverage.
- Reconciliation API supports multiple bank allocations; the first UI uses one selected bank transaction. Allocation evidence is user-supplied and independently reviewed, not automatically validated against external platforms.
- DoA has configurable role/operation monetary limits and a payout-account proposal/review workflow. The approved company policy, currency-specific limits, permission administration, splitting-detection policy and actual independent bank/channel validation still require business signoff and further acceptance.
- Core API activities and extension actions are recorded, but a tamper-resistant external audit archive and retention administration are not implemented.
- No real transfers, tax filing, marketplace refund execution or automatic inventory adjustment are performed.

## UAT mapping

| Case | Evidence available | Remaining evidence |
| --- | --- | --- |
| FIN-IM / IT-11 | Preview, duplicate batch/event controls, row quarantine tests | Real channel file schemas and adjustment mapping samples |
| IT-06 / FIN-SA | Dispute/tolerance guard and order/statement/bank allocation controls | Same-period real shop settlement and bank sources |
| FIN-EX | WaitingExternal and closure result/independent review tests | Real external ticket and recovery outcome verification |
| FIN-SC | API/read/export scoped tests | Full role/DoA policy signed off by owner |
| FIN-SW | Versioned local authority-switch test | Live connector checkpoint and writer handover |
| IT-04 / AC05 | Refund dedup/cap and return cost tests; no physical stock writes | Actual RMA/QC integration and real-shop reconciliation |

Do not infer full UAT acceptance from build, lint or happy-path browser tests. Test reports are generated locally and ignored by Git; CI generates its own artifacts when run remotely.

## Verification record

- Backend regression: 22 passing tests, 0 failures/skips after final migration `ApprovalAccountsAndJournalEvidence` (2026-11-25).
- CSV parser: 3 passing tests, including BOM/CRLF/quotes, missing ID quarantine input, invalid money/date rejection.
- Browser regression: 4/4 Chromium tests passed on 2026-11-25: real login/import/commit/order/statement/bank approval, journal balancing and monthly lock, classification/external waiting/exception approval, and payout-account approval. Results must be regenerated after UI changes.
- Migrations preserve developer database files; the tests use their own temporary databases. No deletion or reset of the developer database was needed for this implementation.
- `.db-wal` and `.db-shm` sidecars were removed from the Git index; existing local files were not deleted by that operation.

## Kiểm chứng local ngày 12/12/2026

- Backend: 23 test pass; frontend: lint/build và 3 test CSV pass.
- Tổng quan có báo cáo sổ quản trị dùng API: chọn shop, tháng, tiền tệ; xuất journal đúng bộ lọc. Kỳ không có journal hiển thị thiếu nguồn.
- Các biểu đồ bán lẻ chưa có nguồn kế toán tương ứng vẫn là minh họa, được ghi nhãn và thu gọn riêng; không suy thành báo cáo tài chính đã xác nhận.
- Browser xác nhận CSV đúng kỳ/tiền tệ, missing journal không hiển thị như báo cáo hoàn chỉnh, mất cookie quay lại login chung. Có nút đăng xuất trên shell; bỏ form login thứ hai trong màn nghiệp vụ.
- Responsive/motion được kiểm tra chung với Growth tại 360, 390, 768, 1024, 1440px. Báo cáo chi tiết nằm trong artifacts/growth-finance-20261211 ở workspace.
- Test nhanh: chạy START-LOCAL.cmd; maker / FinanceDemo!2026. Vào Tổng quan, chọn tháng có journal và đối chiếu file xuất. Dùng checker/controller cho nghiệp vụ phê duyệt/khóa kỳ theo quyền hiện có.

## Hoàn thiện báo cáo sổ ngày 12/12/2026

- Bốn trang Lãi lỗ, Cân đối kế toán, Lưu chuyển tiền và Sức khỏe tài chính dùng `/api/finance/reports/management` và CSV cùng nguồn; lọc shop, năm, tiền tệ, có snapshot/version/unknownCount. Tháng thiếu journal giữ trống; tỷ lệ có mẫu số bằng 0 giữ thiếu.
- Trang Cân đối hiện là phát sinh tài khoản, chưa có số dư đầu kỳ được xác nhận. Thu ngân hàng đã đối soát được trình bày riêng; chuyển nội bộ 111/112 không làm tăng dòng tiền thu/chi.
- Truy ngược tháng sang journal giữ bộ lọc; đổi tab nghiệp vụ giữ kỳ đã chọn.
- Kiểm chứng: 25 test backend, 3 test CSV frontend, lint/build pass; 5 nhóm kiểm tra browser pass, gồm 4 báo cáo tại 360/390/768/1024/1440px. Dữ liệu chạy thử nằm trên bản sao DB.
