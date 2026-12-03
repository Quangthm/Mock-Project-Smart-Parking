# API Design Specifications

This directory contains the detailed API design specifications for SmartPark service capabilities, as well as the standard design template for authoring new endpoint contracts.

## Standard Template

All new API endpoint specifications and refactors must follow the standard template:
- [API Design Template](api-design-template.md)

## Active API Designs

| Domain / Capability | Document | Owning Service |
|---|---|---|
| Reservation admission and first-slice contracts | [reservation-first-slice-api-design.md](reservation-first-slice-api-design.md) | Operations / UserService; finalization gated |
| Owned avatar and vehicle images | [user-images-api-design.md](user-images-api-design.md) | UserService |
| Assistant end-to-end S01 (v0.4.1; in review, not implemented) | [assistant-s01-end-to-end-api-design.md](assistant-s01-end-to-end-api-design.md) | IoT + domain service owners |
| Driver Assistant FAQ (option B; in review) | [iot-assistant-p0-api-design.md](iot-assistant-p0-api-design.md) | IoTService |
| Partner / Owner Registration & First Lot Setup | [owner-register-api-design.md](owner-register-api-design.md) | UserService |
| Admin Review & Owner Approval | [admin-approve-owner-api-design.md](admin-approve-owner-api-design.md) | UserService |
| Driver Registration & Verification | [driver-register-api-design.md](driver-register-api-design.md) | UserService |
| Public Auth Bot Protection — SPARK-257 (Cloudflare Turnstile, cross-cutting) | [bot-protection-spark-257-api-design.md](bot-protection-spark-257-api-design.md) | UserService |
| Owner Create Operator & Invitation | [owner-create-operator-api-design.md](owner-create-operator-api-design.md) | UserService |
| Admin User Directory & Role Management | [admin-manage-users-api-design.md](admin-manage-users-api-design.md) | UserService |
| Parking Structure & Slot Capacity | [parking-structure-api-design.md](parking-structure-api-design.md) | FacilityService |
| Vehicle Registration / Private Claims (SPARK-243); Removal Deferred | [vehicle-registration-api-design.md](vehicle-registration-api-design.md) | UserService |
| Owner Parking Lot Policies & Operational Bounds | [operation-service/owner-parking-lot-policy-api-design.md](operation-service/owner-parking-lot-policy-api-design.md) | OperationService |
| 3D Digital Twin & Operational Layout Projection (hub) | [3d-digital-twin-api-design.md](3d-digital-twin-api-design.md) | FacilityService (transitional: ParkingService) |
| Own Normal Profile & Name Update | [own-profile-api-design.md](own-profile-api-design.md) | UserService |
| Driver Maps & Recorded Vehicle Location | [driver-maps-vehicle-location-api-design.md](driver-maps-vehicle-location-api-design.md) | OperationService (discovery/location) + FacilityService (layout projection) |
| Driver Payment History & Server-Side PDF Invoices | [driver-payment-history-and-pdf-invoice-api-design.md](driver-payment-history-and-pdf-invoice-api-design.md) | PaymentService |
| Admin Audit Search & Inspection (`SPARK-338`) | [admin-audit-search-api-design.md](admin-audit-search-api-design.md) | NotificationAuditService |
| Monthly & Yearly Parking Products (Configuration & Handoff Contract — SPARK-331) | [monthly-yearly-parking-products-api-design.md](monthly-yearly-parking-products-api-design.md) | OperationService (plan & entitlement) + PaymentService (financial terms & refunds) |
| Owner Site Retail Parking Tariffs (Read, Upsert & Revision History) | [owner-site-retail-tariffs-api-design.md](owner-site-retail-tariffs-api-design.md) | PaymentService |

> **Machine-Readable Specifications:** The OpenAPI 3.1 contract for the 3D Digital Twin subsystem is located at [3d-digital-twin-openapi.yaml](3d-digital-twin-openapi.yaml).
> **Task-Specific History:** Historical task split specs (SPARK-228, SPARK-244) are preserved in [../../archive/api/](../../archive/api/README.md).

## Availability reads

| Caller → receiver | Purpose and exact contract |
|---|---|
| Public client → Operations | Anonymous site/category aggregate, current or paired interval. [Parking search by release](SPARK-272-parking-search.md) |
| Facility → Operations | Authorized CAR site evaluation with independent visible observations. Default-disabled. [Private resource availability](SPARK-272-resource-availability.md) |
| Operations → Facility | Structural candidate retrieval for public search. [Private Facility evidence](SPARK-272-parking-search.md#private-facility-evidence) |
