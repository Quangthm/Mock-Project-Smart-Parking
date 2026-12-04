function record(value: unknown): Record<string, unknown> {
  if (!value || typeof value !== "object" || Array.isArray(value)) return {}
  const result: Record<string, unknown> = { ...value }
  for (const [key, entry] of Object.entries(value)) {
    const wire = key.charAt(0).toLowerCase() + key.slice(1)
    if (!(wire in result)) result[wire] = entry
  }
  return result
}

export type AssistantSiteSelection = {
  siteId: string; name: string; vehicleType: string; startAt?: string; endAt?: string
}

export function assistantParkingCard(value: unknown) {
  const card = record(value), parking = record(card.parking)
  const availability = record(parking.availability), price = record(parking.price)
  const fields = record(parking.fieldStatus)
  const availabilityFresh = record(fields.availability).freshness === "fresh"
  const priceFresh = record(fields.price).freshness === "fresh"
  const interval = availability.kind === "interval"
  const count = availability.availableCount
  const minimum = availability.minimumAvailableCount
  const exact = availability.countQuality == null && minimum == null
    || availability.countQuality === "exact" && minimum === count
  let capacity = "Chưa xác định khả năng tiếp nhận; không có nghĩa là hết chỗ."
  if (record(fields.availability).freshness === "stale") capacity = "Dữ liệu khả năng tiếp nhận đã cũ; chưa xác định, không có nghĩa là hết chỗ."
  else if (availabilityFresh && exact && Number.isSafeInteger(count) && (count as number) >= 0) {
    capacity = availability.reason === "closed" ? "Bãi đang đóng cửa theo thông tin đã công bố."
      : count === 0 ? (interval ? "Không còn khả năng đặt cho toàn bộ khung giờ này." : "Không còn khả năng tiếp nhận thêm xe thông thường tại thời điểm tra cứu.")
        : interval ? `Có thể đặt cho toàn bộ khung giờ: ${count} xe (tham khảo).` : `Có thể tiếp nhận thêm ${count} xe thông thường (tham khảo).`
  }
  else if (availabilityFresh && availability.countQuality === "lowerBound" && count == null
    && availability.reason == null && Number.isSafeInteger(minimum) && (minimum as number) > 0) {
    capacity = interval ? `Ít nhất ${minimum} xe cho toàn bộ khung giờ (tham khảo, không phải số chỗ chính xác).`
      : `Ít nhất ${minimum} xe thông thường có thể được tiếp nhận thêm (tham khảo, không phải số chỗ chính xác).`
  }
  let pricing = record(fields.price).freshness === "stale" ? "Giá đã cũ, hiện chưa có giá xác nhận." : "Chưa có giá."
  if (priceFresh && typeof price.amountVnd === "number" && Number.isSafeInteger(price.amountVnd) && price.amountVnd >= 0) {
    const amount = price.amountVnd.toLocaleString("vi-VN") + " ₫"
    if (price.kind === "tariff" && price.billingUnit === "hour") pricing = `Giá theo giờ: ${amount}/giờ.`
    if (price.kind === "estimate" && price.billingUnit === "total") pricing = `Ước tính tổng cho cả khung giờ: ${amount}; chưa phải báo giá đặt chỗ.`
  }
  const siteId = typeof parking.siteId === "string" && /^(?!00000000-0000-0000-0000-000000000000$)[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(parking.siteId) ? parking.siteId : null
  const selection: AssistantSiteSelection | null = siteId && typeof parking.name === "string" ? {
    siteId, name: parking.name, vehicleType: typeof card.vehicleType === "string" ? card.vehicleType : "",
    ...(typeof card.startAt === "string" && typeof card.endAt === "string" ? { startAt: card.startAt, endAt: card.endAt } : {}),
  } : null
  return { capacity, pricing, selection, kind: interval ? "Khung giờ" : "Hiện tại" }
}
