import { describe, it, expect, vi, beforeEach } from "vitest"
import { appealsApi } from "@/lib/appealsApi"
import { supportTicketsApi } from "@/lib/supportTicketsApi"
import { notificationsApi } from "@/lib/notificationsApi"

const mockFetch = vi.fn()
globalThis.fetch = mockFetch as unknown as typeof fetch

function jsonOk(data: unknown) {
  return new Response(JSON.stringify({ success: true, data }), {
    status: 200,
    headers: { "Content-Type": "application/json" },
  })
}

describe("Part D: Appeals, General Support & Notifications API clients", () => {
  beforeEach(() => {
    mockFetch.mockReset()
  })

  it("appealsApi.submit forwards Idempotency-Key header and payload", async () => {
    mockFetch.mockResolvedValueOnce(
      jsonOk({
        appealId: "a1",
        appealNumber: "APL-20261201-001",
        status: "SUBMITTED",
      }),
    )

    const result = await appealsApi.submit(
      {
        targetType: "ISSUED_UNPAID_FINE",
        targetId: "f1",
        sessionFineId: "f1",
        reason: "Barrier fault caused overstay charge",
        requestedAdjustmentAmount: 20000,
      },
      "idem-appeal-1",
    )

    expect(result.status).toBe("SUBMITTED")
    const [url, init] = mockFetch.mock.calls[0]
    expect(String(url)).toContain("/api/v1/me/appeals")
    expect(init.method).toBe("POST")
    expect(init.headers["Idempotency-Key"]).toBe("idem-appeal-1")
  })

  it("supportTicketsApi.create calls NotificationAuditService /api/v1/support-tickets without refund authority", async () => {
    mockFetch.mockResolvedValueOnce(
      jsonOk({
        ticketId: "t1",
        ticketNumber: "SUP-20261201-001",
        status: "OPEN",
        grantsRefundAuthority: false,
      }),
    )

    const result = await supportTicketsApi.create(
      {
        category: "GENERAL_INQUIRY",
        subject: "Scanner question",
        description: "Gate B scanner did not beep",
      },
      "idem-sup-1",
    )

    expect(result.grantsRefundAuthority).toBe(false)
    expect(result.status).toBe("OPEN")
    const [url, init] = mockFetch.mock.calls[0]
    expect(String(url)).toContain("/api/v1/support-tickets")
    expect(init.headers["Idempotency-Key"]).toBe("idem-sup-1")
  })

  it("notificationsApi marks notifications read against backend REST API", async () => {
    mockFetch.mockResolvedValueOnce(jsonOk([{ id: "n1", title: "Updated", isRead: false }]))
    mockFetch.mockResolvedValueOnce(jsonOk({ id: "n1", isRead: true }))
    mockFetch.mockResolvedValueOnce(jsonOk({ markedCount: 1 }))

    const items = await notificationsApi.list(20)
    expect(items).toHaveLength(1)

    await notificationsApi.markRead("n1")
    await notificationsApi.markAllRead()

    expect(String(mockFetch.mock.calls[1][0])).toContain("/api/v1/notifications/n1/read")
    expect(mockFetch.mock.calls[1][1].method).toBe("PATCH")
    expect(String(mockFetch.mock.calls[2][0])).toContain("/api/v1/notifications/mark-all-read")
    expect(mockFetch.mock.calls[2][1].method).toBe("POST")
  })
})
