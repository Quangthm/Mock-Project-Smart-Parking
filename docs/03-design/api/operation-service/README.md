# Operation Service — API Design Specifications

Thư mục này chứa các tài liệu đặc tả thiết kế chi tiết (Endpoint-level API Designs) cho **Operation Service**, tuân thủ nghiêm ngặt theo biểu mẫu chuẩn [`docs/03-design/api/api-design-template.md`](../api-design-template.md) và các quy chuẩn kỹ thuật của dự án.

---

## Danh mục Thiết kế API (Active API Designs)

| Mã Jira | Tên Thiết kế / Khả năng | Tài liệu chi tiết | Trạng thái | Owning Service |
| :---: | :--- | :--- | :---: | :--- |
| `SPARK-233` / `SPARK-230` | **Owner Configures Parking Lot Policies** | [owner-parking-lot-policy-api-design.md](owner-parking-lot-policy-api-design.md) | `APPROVED` | `OperationService` |
| `SPARK-336` / `SPARK-356` | **Driver Reservation Cancellation & Refund Tracking** | [reservation-cancellation-and-refund-api-design.md](reservation-cancellation-and-refund-api-design.md) | `DRAFT` | `OperationService` & `PaymentService` |

---

## Chuẩn mực Tham chiếu (Standards & References)

- **Biểu mẫu chuẩn:** [API Design Template](../api-design-template.md)
- **Hợp đồng kiến trúc:** [docs/02-architecture/api/operation-service/01-owner-parking-lot-policies.contract.md](../../02-architecture/api/operation-service/01-owner-parking-lot-policies.contract.md)
- **Danh mục chính sách:** [docs/01-requirements/business-rules/policy-catalogue.md](../../01-requirements/business-rules/policy-catalogue.md)
