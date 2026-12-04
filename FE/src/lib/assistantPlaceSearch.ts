import type { AssistantOrigin } from "./assistantApi"

export type AssistantPlace = { id: string; name: string; address: string; origin: AssistantOrigin; distanceMeters?: number }
export type AssistantPlaceAction = { type: "origin_place_query"; query: string; searchMessage: string }

export function assistantPlaceLocale(message: string, fallback: "vi" | "en" = "vi"): "vi" | "en" {
  if (/\b(?:answer|respond|reply)(?: me)? in english\b|trả lời (?:bằng )?tiếng anh/i.test(message)) return "en"
  if (/\b(?:answer|respond|reply)(?: me)? in vietnamese\b|trả lời (?:bằng )?tiếng việt/i.test(message)) return "vi"
  if (/^(?:please |help me )?(?:find|search|parking|cheapest|nearest|most available)\b/i.test(message.trim())) return "en"
  if (/^(?:tìm bãi|tim bai|bãi|bai)\b/i.test(message.trim())) return "vi"
  return fallback
}

export function assistantUsesCurrentLocation(message: string): boolean {
  const text = message.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase().replace(/đ/g, "d")
  return /\b(?:gan toi|gan day|vi tri (?:hien tai|cua toi)|near me|nearby|my (?:current )?location|use current location)\b/.test(text)
}

export function assistantIsParkingSearch(message: string): boolean {
  const text = message.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase().replace(/đ/g, "d").trim()
  return /^(?:(?:giup toi |toi muon )?tim bai|bai\b|(?:please |help me )?(?:find|search|parking|cheapest|nearest|most available)\b)/.test(text)
}

export function assistantVehicleQuery(value: unknown): string | null {
  if (!value || typeof value !== "object") return null
  const action = value as Record<string, unknown>, message = action.searchMessage ?? action.SearchMessage
  return (action.type ?? action.Type) === "parking_vehicle_query" && typeof message === "string" && message.trim().length > 0 && message.length <= 4000 ? message : null
}

export function assistantSearchWithVehicle(message: string, vehicle: "CAR" | "MOTORCYCLE"): string {
  const english = assistantPlaceLocale(message) === "en", type = english ? vehicle === "CAR" ? "car" : "motorcycle" : vehicle === "CAR" ? "ô tô" : "xe máy"
  const named = /\b(?:bãi\s+tên|bai\s+ten|parking named|site named)\s+/i.exec(message)
  const prefix = (named ? message.slice(0, named.index) : message).replace(/(^|\s)(?:car|motorcycle|ô tô|o to|xe hơi|xe hoi|xe máy|xe may)(?=\s|$)/gi, "$1").trim()
  if (named) {
    const filters = prefix.replace(english ? /^(?:please |help me )?(?:find|search)\s*(?:parking)?\s*/i : /^(?:(?:giúp tôi|giup toi|tôi muốn|toi muon)\s+)?(?:tìm|tim)\s*(?:bãi|bai)?\s*/i, "").trim()
    // Keep the named-site prefix anchored: policy words inside a literal site name are not FAQ intent.
    return `${english ? "find parking named" : "tìm bãi tên"} ${message.slice(named.index + named[0].length)} ${english ? "for" : "cho"} ${type} ${filters}`.trim()
  }
  return english ? prefix.replace(/\bparking\b/i, `${type} parking`) : prefix.replace(/\b(?:bãi|bai)\b/i, `bãi ${type}`)
}

export function assistantPlaceAction(value: unknown): AssistantPlaceAction | null {
  if (!value || typeof value !== "object") return null
  const action = value as Record<string, unknown>
  const type = action.type ?? action.Type, query = action.query ?? action.Query, message = action.searchMessage ?? action.SearchMessage
  return type === "origin_place_query" && typeof query === "string" && query.trim().length > 0 && query.length <= 100 &&
    typeof message === "string" && message.trim().length > 0 && message.length <= 4000
    ? { type, query, searchMessage: message } : null
}

export async function searchAssistantPlaces(query: string, options: {
  signal: AbortSignal; locale?: "vi" | "en"; proximity?: AssistantOrigin; key?: string; fetcher?: typeof fetch
}): Promise<AssistantPlace[]> {
  const key = options.key ?? import.meta.env.VITE_MAPTILER_API_KEY
  if (!key?.trim()) throw new Error("PLACE_KEY_MISSING")
  const text = query.trim()
  if (!text || text.length > 100) throw new Error("PLACE_QUERY_INVALID")
  const params = new URLSearchParams({ key, country: "vn", language: options.locale ?? "vi", types: "poi,address", limit: "5" })
  const gps = options.proximity
  if (gps && Number.isFinite(gps.latitude) && Number.isFinite(gps.longitude) && Math.abs(gps.latitude) <= 90 && Math.abs(gps.longitude) <= 180)
    params.set("proximity", `${gps.longitude},${gps.latitude}`)
  try {
    const response = await (options.fetcher ?? fetch)(`https://api.maptiler.com/geocoding/${encodeURIComponent(text)}.json?${params}`, { signal: options.signal, credentials: "omit" })
    if (!response.ok) throw new Error()
    const data: unknown = await response.json()
    options.signal.throwIfAborted()
    const features = (data as { features?: unknown[] } | null)?.features
    if (!Array.isArray(features)) throw new Error()
    return features.flatMap((value, index): AssistantPlace[] => {
      if (!value || typeof value !== "object") return []
      const item = value as { center?: unknown[]; place_name?: unknown; text?: unknown; place_type?: unknown[] }
      const center = item.center
      if (!Array.isArray(center) || center.length !== 2 || typeof center[0] !== "number" || typeof center[1] !== "number" ||
          !Number.isFinite(center[0]) || !Number.isFinite(center[1]) || Math.abs(center[0]) > 180 || Math.abs(center[1]) > 90 ||
          typeof item.place_name !== "string" || !item.place_name.trim() || item.place_name.length > 1000 ||
          (!Array.isArray(item.place_type) || !item.place_type.some(type => type === "poi" || type === "address"))) return []
      const origin: AssistantOrigin = { latitude: center[1], longitude: center[0], source: "manual" }
      let distanceMeters: number | undefined
      if (gps) {
        const rad = Math.PI / 180, dlat = (origin.latitude - gps.latitude) * rad, dlon = (origin.longitude - gps.longitude) * rad
        const a = Math.sin(dlat / 2) ** 2 + Math.cos(gps.latitude * rad) * Math.cos(origin.latitude * rad) * Math.sin(dlon / 2) ** 2
        distanceMeters = 6371000 * 2 * Math.asin(Math.sqrt(Math.min(1, a)))
      }
      return [{ id: String(index), name: typeof item.text === "string" ? item.text : item.place_name, address: item.place_name, origin, distanceMeters }]
    }).slice(0, 5)
  } catch {
    options.signal.throwIfAborted()
    // Never expose a provider URL (it contains the browser API key), body or exception.
    throw new Error("PLACE_SEARCH_UNAVAILABLE")
  }
}
