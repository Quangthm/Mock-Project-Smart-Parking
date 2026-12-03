import { render, screen, waitFor } from "@testing-library/react"
import userEvent from "@testing-library/user-event"
import { beforeEach, describe, expect, it, vi } from "vitest"
import { ReportedIssues } from "@/roles/driver/support/ReportedIssues"
import { ReportedIssuesPanel } from "@/roles/operator/tickets/ReportedIssuesPanel"
import { getSessionGeneration } from "@/lib/authApi"
import { reservationsApi, type OwnReservation } from "@/lib/reservationsApi"
import { reportedIssuesApi, type ReportedIssue } from "@/lib/supportTicketsApi"

vi.mock("@/lib/uiToast", () => ({
  showUiToast: vi.fn(),
}))

const booking: OwnReservation = {
  requestId: null,
  reservationId: "reservation-1",
  state: "CONFIRMED",
  siteId: "site-1",
  requestedSlotId: null,
  start: "2026-12-01T10:00:00Z",
  end: "2026-12-01T11:00:00Z",
  holdExpiresAt: null,
  orderId: null,
  bookedAmount: null,
  depositAmount: null,
  currency: "VND",
  confirmedAt: "2026-12-01T09:00:00Z",
  createdAt: "2026-12-01T09:00:00Z",
  siteName: "Central Parking",
}

const issue: ReportedIssue = {
  id: "issue-1",
  requesterId: "driver-1",
  siteId: "site-1",
  reporterName: "Driver Name",
  reporterPhone: "+84123456789",
  issueType: "LOST_VEHICLE_CARD",
  description: "I lost my card at the exit.",
  status: "OPEN",
  resolvedById: null,
  resolvedByName: null,
  createdAt: "2026-12-01T10:00:00Z",
  resolvedAt: null,
}

describe("Reported issues", () => {
  beforeEach(() => {
    vi.restoreAllMocks()
    vi.spyOn(reservationsApi, "historyPage").mockResolvedValue([booking])
    vi.spyOn(reportedIssuesApi, "listMine").mockResolvedValue([])
  })

  it("submits a report with the driver contact details and selected site", async () => {
    const user = userEvent.setup()
    vi.spyOn(reportedIssuesApi, "create").mockResolvedValue(issue)

    render(
      <ReportedIssues
        generation={getSessionGeneration()}
        reporterName="Driver Name"
        reporterPhone="+84123456789"
      />,
    )

    await user.selectOptions(await screen.findByLabelText(/Parking site/), "site-1")
    await user.type(screen.getByLabelText(/Details/), "I lost my card at the exit.")
    await user.click(screen.getByRole("button", { name: "Submit report" }))

    await waitFor(() => {
      expect(reportedIssuesApi.create).toHaveBeenCalledWith({
        siteId: "site-1",
        reporterName: "Driver Name",
        reporterPhone: "+84123456789",
        issueType: "LOST_VEHICLE_CARD",
        description: "I lost my card at the exit.",
      })
    })
    expect(await screen.findByText("Report submitted. You can track it below.")).toBeTruthy()
    expect(await screen.findByRole("heading", { name: "Lost vehicle card" })).toBeTruthy()
  })

  it("lets a Driver hide their report from personal history", async () => {
    const user = userEvent.setup()
    vi.spyOn(reportedIssuesApi, "listMine").mockResolvedValue([issue])
    vi.spyOn(reportedIssuesApi, "hideMine").mockResolvedValue(true)

    render(
      <ReportedIssues
        generation={getSessionGeneration()}
        reporterName="Driver Name"
        reporterPhone="+84123456789"
      />,
    )

    expect(await screen.findByText("I lost my card at the exit.")).toBeTruthy()
    await user.click(screen.getByRole("button", { name: "Delete" }))
    await user.click(screen.getByRole("button", { name: "Confirm delete" }))

    await waitFor(() => expect(reportedIssuesApi.hideMine).toHaveBeenCalledWith(issue.id))
    await waitFor(() => expect(screen.queryByText("I lost my card at the exit.")).toBeNull())
  })

  it("records the resolving staff name in the Operator view", async () => {
    const user = userEvent.setup()
    vi.spyOn(reportedIssuesApi, "listForSite").mockResolvedValue([issue])
    vi.spyOn(reportedIssuesApi, "resolve").mockResolvedValue({
      ...issue,
      status: "RESOLVED",
      resolvedById: "operator-1",
      resolvedByName: "Operator Name",
      resolvedAt: "2026-12-01T11:00:00Z",
    })

    render(<ReportedIssuesPanel siteId="site-1" />)

    expect(await screen.findByText(/Driver Name/)).toBeTruthy()
    await user.click(await screen.findByRole("button", { name: "Resolved" }))

    await waitFor(() => expect(reportedIssuesApi.resolve).toHaveBeenCalledWith(issue.id, "site-1"))
    expect(await screen.findByText("Operator Name")).toBeTruthy()
  })
})
