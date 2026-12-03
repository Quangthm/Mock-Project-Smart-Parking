import { request } from "./authApi"

export interface DriverParkingSession {
  id: string
  reservationId?: string | null
  siteId: string
  plate: string
  vehicleType: string
  classification: "RESERVATION" | "WALK_IN"
  entryTime: string
  exitTime?: string | null
  status: string
  duration?: string | null
}

export interface DriverParkingHistoryPage {
  items: DriverParkingSession[]
  page: number
  pageSize: number
  totalCount: number
  hasMore: boolean
}

type ResponseEnvelope<T> = {
  success: boolean
  data: T
  message?: string
}

const userServer = (
  import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5035"
).replace(/\/$/, "")

export const driverApi = {
  async getParkingHistory(options?: {
    vehicleIds?: string[] | null
    status?: "ALL" | "ACTIVE" | "COMPLETED" | "PARKING" | "PENDING_PAYMENT"
    page?: number
    pageSize?: number
  }): Promise<DriverParkingHistoryPage> {
    const response = await request<ResponseEnvelope<DriverParkingHistoryPage>>(
      "/me/parking-sessions/search",
      "POST",
      options ? {
        vehicleIds: options.vehicleIds ?? undefined,
        status: options.status ?? "ALL",
        page: options.page ?? 1,
        pageSize: options.pageSize ?? 20,
      } : undefined,
      "/api",
      userServer,
    )

    if (!response.success || !response.data || !Array.isArray(response.data.items)) {
      throw new Error(response.message || "Failed to load driver parking history.")
    }

    return response.data
  },
}

