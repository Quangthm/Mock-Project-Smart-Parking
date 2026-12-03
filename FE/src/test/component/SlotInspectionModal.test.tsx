import type { ReactNode } from "react"
import { render, screen } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { describe, expect, it, vi } from "vitest"
import type { OperatorSite, OperatorSlot } from "@/lib/operatorApi"
import { SlotInspectionModal } from "@/roles/operator/parking-lot/SlotInspectionModal"

vi.mock("@/components/ui/Modal", () => ({
  Modal: ({ children, title }: { children: ReactNode; title: string }) => (
    <section aria-label={title} role="dialog">{children}</section>
  ),
}))

const lot: OperatorSite = {
  id: "site-1",
  tenantId: "tenant-1",
  code: "SITE-1",
  name: "Test Site",
  address: "Test address",
  latitude: null,
  longitude: null,
  isActive: true,
  totalSlots: 1,
  floors: 1,
  configuredBackupCount: 0,
  slots: [],
  units: [],
}

const availableSlot: OperatorSlot = {
  id: "slot-1",
  number: "A01",
  floor: 1,
  status: "available",
  unitId: "unit-1",
  vehicleType: "CAR",
  operationalStatus: "AVAILABLE",
  isPhysicallyOccupied: false,
  reservationState: "UNRESERVED",
  physicalState: "AVAILABLE",
  isBookable: true,
}

describe("SlotInspectionModal manual scan", () => {
  it("submits a trimmed plate for an unassigned available slot and shows success", async () => {
    const user = userEvent.setup()
    const onManualScan = vi.fn(async () => {})
    render(
      <SlotInspectionModal
        lot={lot}
        inspectedSlot={availableSlot}
        isOutdoor
        onClose={() => {}}
        onManualScan={onManualScan}
      />,
    )

    await user.type(screen.getByRole("textbox", { name: "Vehicle license plate" }), " 29A-12345 ")
    await user.click(screen.getByRole("button", { name: "Submit" }))

    expect(onManualScan).toHaveBeenCalledWith("29A-12345", availableSlot.id)
    expect((await screen.findByRole("status")).textContent).toContain("assigned to slot A01")
  })

  it("does not offer manual scan for an occupied slot or a slot with an assigned session", () => {
    const onManualScan = vi.fn(async () => {})
    const { rerender } = render(
      <SlotInspectionModal
        lot={lot}
        inspectedSlot={{ ...availableSlot, physicalState: "OCCUPIED" }}
        isOutdoor
        onClose={() => {}}
        onManualScan={onManualScan}
      />,
    )
    expect(screen.queryByRole("textbox", { name: "Vehicle license plate" })).toBeNull()

    rerender(
      <SlotInspectionModal
        lot={lot}
        inspectedSlot={{
          ...availableSlot,
          demoSession: {
            id: "session-1",
            originalPlate: "29A12345",
            normalizedPlate: "29A12345",
            vehicleType: "CAR",
            ticketReference: "WALKIN-1",
            entryTime: "2026-12-03T00:00:00Z",
            exitTime: null,
            status: "ACTIVE",
            entryImageUrl: null,
            exitImageUrl: null,
          },
        }}
        isOutdoor
        onClose={() => {}}
        onManualScan={onManualScan}
      />,
    )
    expect(screen.queryByRole("textbox", { name: "Vehicle license plate" })).toBeNull()

    rerender(
      <SlotInspectionModal
        lot={lot}
        inspectedSlot={{ ...availableSlot, demoImageUrl: "data:image/jpeg;base64,AQ==" }}
        isOutdoor
        onClose={() => {}}
        onManualScan={onManualScan}
      />,
    )
    expect(screen.queryByRole("textbox", { name: "Vehicle license plate" })).toBeNull()
  })

  it("shows a backend failure without claiming the slot was updated", async () => {
    const user = userEvent.setup()
    const onManualScan = vi.fn(async () => {
      throw new Error("No active parking session was found for this plate.")
    })
    render(
      <SlotInspectionModal
        lot={lot}
        inspectedSlot={availableSlot}
        isOutdoor
        onClose={() => {}}
        onManualScan={onManualScan}
      />,
    )

    await user.type(screen.getByRole("textbox", { name: "Vehicle license plate" }), "29A12345")
    await user.click(screen.getByRole("button", { name: "Submit" }))

    expect((await screen.findByRole("alert")).textContent).toContain("No active parking session was found")
    expect(screen.queryByRole("status")).toBeNull()
  })
})
