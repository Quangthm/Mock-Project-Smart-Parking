import { fireEvent, render, screen, waitFor } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { beforeEach, describe, expect, it, vi } from "vitest"
import { CheckInOut } from "@/roles/operator/check-in-out/CheckInOut"
import { AuthApiError } from "@/lib/authApi"
import {
  paymentApi,
  reservationApi,
  type OperatorSite,
  type ParkingSessionHistoryEntry,
} from "@/lib/operatorApi"

vi.mock("@/components/history/ParkingHistory", () => ({
  ParkingHistory: () => null,
}))

vi.mock("@/components/ui/PageHeader", () => ({
  PageHeader: () => null,
}))

vi.mock("@/components/icon/UntitledIcon", () => ({
  UntitledIcon: () => null,
}))

vi.mock("@/roles/operator/check-in-out/PlateScanPanel", () => ({
  PlateScanPanel: () => null,
}))

vi.mock("@/lib/uiToast", () => ({
  showUiToast: vi.fn(),
}))

const site: OperatorSite = {
  id: "site-1",
  tenantId: "tenant-1",
  code: "SITE-1",
  name: "Test Site",
  address: "Test address",
  latitude: null,
  longitude: null,
  isActive: true,
  totalSlots: 0,
  floors: 1,
  configuredBackupCount: 0,
  slots: [],
  units: [],
}

const walkInSession = {
  id: "session-1",
  siteId: site.id,
  slotId: null,
  slotNumber: null,
  licensePlate: "27F-222.27",
  vehicleType: "CAR",
  entryTime: "2026-12-02T03:00:00Z",
  exitTime: null,
  entryImageUrl: null,
  exitImageUrl: null,
}

const completedHistoryEntry: ParkingSessionHistoryEntry = {
  id: walkInSession.id,
  reservationId: null,
  tenantId: site.tenantId,
  siteId: site.id,
  accessItemId: null,
  accountId: null,
  currentSlotId: null,
  slotNumber: null,
  originalPlate: walkInSession.licensePlate,
  normalizedPlate: "27F22227",
  vehicleType: walkInSession.vehicleType,
  ticketReference: "WALKIN-SESSION",
  entryTime: walkInSession.entryTime,
  entryImageUrl: null,
  exitTime: "2026-12-02T04:00:00Z",
  exitImageUrl: null,
  status: "COMPLETED",
  version: 2,
  createdAt: walkInSession.entryTime,
}

describe("CheckInOut walk-in cash checkout", () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    vi.spyOn(reservationApi, "listParkingSessions")
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce([completedHistoryEntry])
    vi.spyOn(reservationApi, "lookup").mockRejectedValue(new AuthApiError("Not found", 404))
    vi.spyOn(reservationApi, "walkInLookup").mockResolvedValue(walkInSession)
    const pricing = {
      finalAmountVnd: 35000,
      currency: "VND",
      totalParkedMinutes: 60,
      isFreeStay: false,
    }
    vi.spyOn(paymentApi, "calculate").mockResolvedValue(pricing)
    vi.spyOn(paymentApi, "prepare").mockResolvedValue({
      pricing,
      order: {
        orderId: "order-1",
        orderCode: "1001",
        amount: 35000,
        status: "PENDING",
        expiresAt: "2026-12-02T05:00:00Z",
      },
      isMonthlyCovered: false,
    })
    vi.spyOn(paymentApi, "cash").mockResolvedValue({
      transactionId: "transaction-1",
      orderId: "order-1",
      amount: 35000,
      status: "SUCCESS",
      paidAt: "2026-12-02T04:00:00Z",
      isAuthoritative: true,
    })
  })

  it("refreshes parking history after cash is accepted and closes when checkout is complete", async () => {
    const user = userEvent.setup()
    render(<CheckInOut mode="check-out" lot={site} />)

    await waitFor(() => expect(reservationApi.listParkingSessions).toHaveBeenCalledTimes(1))
    fireEvent.change(screen.getByLabelText("Enter vehicle license plate manually"), {
      target: { value: walkInSession.licensePlate },
    })
    await user.click(screen.getByRole("button", { name: /check-out/i }))
    await screen.findByText(`Walk-in session #${walkInSession.id}`)

    const confirmCash = await screen.findByRole("button", { name: "Confirm Cash" })
    await waitFor(() => expect(confirmCash.hasAttribute("disabled")).toBe(false))
    await user.click(confirmCash)

    await waitFor(() => expect(reservationApi.listParkingSessions).toHaveBeenCalledTimes(2))
    await waitFor(() => {
      expect(screen.queryByText(`Walk-in session #${walkInSession.id}`)).toBeNull()
    })
    expect(paymentApi.cash).toHaveBeenCalledOnce()
  })
})
