import { useEffect, useState } from "react"
import { getSessionGeneration } from "../../../lib/authApi"
import { passPlansApi, resolvePassServiceSiteId, type PassOffer, type PassVehicleType } from "../../../lib/passPlansApi"
import { findBlockingPassSubscription, passSubscriptionsApi, type PassSubscriptionStatus, type PassSubscriptionSummary } from "../../../lib/passSubscriptionsApi"
import { vehiclesApi, type RegisteredVehicle, formatVietnamesePlate } from "../../../lib/vehiclesApi"
import { Modal } from "../../../components/ui/Modal"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PaymentCheckout } from "../payments/PaymentCheckout"

const vehicleLabels: Record<PassVehicleType, string> = {
  CAR: "Ô tô", MOTORCYCLE: "Xe máy", OVERSIZED: "Xe quá khổ",
}

export function PassOffersDialog({ siteId, name, address, onClose }: {
  siteId: string
  name: string
  address: string
  onClose: () => void
}) {
  return <Modal title={name + " — Gói gửi xe"} lang="vi" className="max-w-[820px]!" onClose={onClose}>
    <p className="mb-4 flex items-start gap-2 text-sm text-[var(--muted)]">
      <UntitledIcon name="map-pin" size={16} aria-hidden="true" /> {address}
    </p>
    <PassOffers key={siteId} siteId={siteId} />
  </Modal>
}

function PassOffers({ siteId }: { siteId: string }) {
  const [result, setResult] = useState<Awaited<ReturnType<typeof passPlansApi.offers>> | null>(null)
  const [vehicles, setVehicles] = useState<RegisteredVehicle[] | null>(null)
  const [subscriptions, setSubscriptions] = useState<PassSubscriptionSummary[] | null>(null)
  const [selectedVehicleId, setSelectedVehicleId] = useState("")
  const [error, setError] = useState("")
  const [purchaseError, setPurchaseError] = useState("")
  const [purchaseBusy, setPurchaseBusy] = useState(false)
  const [resumeBusy, setResumeBusy] = useState(false)
  const [subscription, setSubscription] = useState<PassSubscriptionStatus | null>(null)
  const [retry, setRetry] = useState(0)

  useEffect(() => {
    let active = true
    const generation = getSessionGeneration()
    const current = () => active && generation === getSessionGeneration()
    void Promise.all([passPlansApi.offers(siteId), vehiclesApi.list(), passSubscriptionsApi.mine()])
      .then(([offers, registeredVehicles, ownSubscriptions]) => {
        if (!current()) return
        setResult(offers)
        setVehicles(registeredVehicles)
        setSubscriptions(ownSubscriptions)
        setSelectedVehicleId(currentId => registeredVehicles.some(vehicle => vehicle.id === currentId)
          ? currentId : registeredVehicles[0]?.id ?? "")
      })
      .catch(() => { if (current()) setError("Không tải được gói, danh sách xe hoặc trạng thái gói hiện có. Vui lòng thử lại.") })
    return () => { active = false }
  }, [siteId, retry])

  useEffect(() => {
    if (!subscription || !["PENDING_AUTHORIZATION", "PENDING_ORDER", "PENDING_PAYMENT"].includes(subscription.state)) return
    let active = true
    const generation = getSessionGeneration()
    const timer = window.setInterval(() => {
      void passSubscriptionsApi.status(subscription.requestId)
        .then(value => { if (active && generation === getSessionGeneration()) setSubscription(value) })
        .catch(() => { /* A temporary status outage does not prove payment failed. */ })
    }, 1500)
    return () => { active = false; window.clearInterval(timer) }
  }, [subscription?.requestId, subscription?.state])

  async function buy(offer: PassOffer, demoPurchase = false) {
    if (!selectedVehicle || purchaseBusy) return
    setPurchaseBusy(true)
    setPurchaseError("")
    setSubscription(null)
    try {
      const result = await passSubscriptionsApi.prepare(siteId, selectedVehicle.id, offer, crypto.randomUUID(), demoPurchase)
      setSubscription(result)
    } catch (failure) {
      setPurchaseError(failure instanceof Error ? failure.message : "Không thể tạo yêu cầu mua gói.")
    } finally {
      setPurchaseBusy(false)
    }
  }

  async function continuePending(request: PassSubscriptionSummary) {
    if (purchaseBusy || resumeBusy) return
    setResumeBusy(true)
    setPurchaseError("")
    setSubscription(null)
    try {
      setSubscription(await passSubscriptionsApi.status(request.requestId))
    } catch (failure) {
      setPurchaseError(failure instanceof Error ? failure.message : "Không thể tải trạng thái yêu cầu hiện có.")
    } finally {
      setResumeBusy(false)
    }
  }

  if (error) return <div className="flex flex-wrap items-center gap-3">
    <p role="alert">{error}</p>
    <button type="button" className="btn-outline" onClick={() => {
      setError("")
      setRetry(value => value + 1)
    }}>Thử lại</button>
  </div>
  if (!result || !vehicles || !subscriptions) return <p role="status">Đang tải gói gửi xe, danh sách xe và trạng thái gói…</p>

  const selectedVehicle = vehicles.find(vehicle => vehicle.id === selectedVehicleId)
  const currentSubscriptions = subscriptions.map(item =>
    subscription?.requestId === item.requestId
      ? {
        ...item,
        state: subscription.state,
        activeAt: subscription.activeAt,
        expireAt: subscription.expireAt,
        paymentExpiresAt: subscription.paymentExpiresAt,
      }
      : item)
  const blockingSubscription = selectedVehicle
    ? findBlockingPassSubscription(
      currentSubscriptions,
      resolvePassServiceSiteId(siteId),
      selectedVehicle.canonicalPlate,
    )
    : undefined
  const loadedBlockingStatus = subscription?.requestId === blockingSubscription?.requestId
    ? subscription
    : undefined
  const subscriptionLocked = subscription && ["PENDING_AUTHORIZATION", "PENDING_ORDER", "PENDING_PAYMENT", "ACTIVE"].includes(subscription.state)

  return <div className="grid gap-3">
    {vehicles.length === 0
      ? <p role="status">Bạn chưa đăng ký xe. Hãy đăng ký xe trước khi mua gói tháng.</p>
      : <label className="grid gap-2 text-sm font-medium">Chọn xe đã đăng ký
        <select className="input" value={selectedVehicleId} onChange={event => setSelectedVehicleId(event.target.value)}>
          {vehicles.map(vehicle => <option key={vehicle.id} value={vehicle.id}>
            {formatVietnamesePlate(vehicle)} · {vehicleLabels[vehicle.vehicleType]}
          </option>)}
        </select>
      </label>}
    {blockingSubscription && <div className="grid gap-2">
      <p role="status" className="text-sm text-[var(--muted)]">
        {blockingSubscription.state === "ACTIVE"
          ? "Xe này đã có gói gửi xe đang hiệu lực tại bãi."
          : "Xe này đang có yêu cầu gói gửi xe chưa hoàn tất tại bãi."}
      </p>
      {blockingSubscription.state !== "ACTIVE" &&
        (!loadedBlockingStatus ||
          loadedBlockingStatus.state === "PENDING_AUTHORIZATION" ||
          loadedBlockingStatus.state === "PENDING_ORDER" ||
          loadedBlockingStatus.state === "PENDING_PAYMENT" && !loadedBlockingStatus.paymentOrderId) &&
        <button type="button" className="btn-outline justify-self-start" disabled={purchaseBusy || resumeBusy}
          aria-busy={resumeBusy} onClick={() => void continuePending(blockingSubscription)}>
          {resumeBusy ? "Đang kiểm tra yêu cầu…" : loadedBlockingStatus ? "Kiểm tra lại trạng thái" : "Tiếp tục yêu cầu hiện có"}
        </button>}
    </div>}
    {result.offers.filter(offer => offer.productType === "MONTHLY").length === 0 && <p role="status">Bãi này hiện chưa có gói tháng mở bán.</p>}
    {result.offers.filter(offer => offer.productType === "MONTHLY" && (!selectedVehicle || offer.vehicleType === selectedVehicle.vehicleType)).map(offer => {
      const coverage = offer.ordinaryCoverageRules
      return <article key={`${offer.planId}:${offer.vehicleType}`} className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div>
            <h3 className="font-semibold">{offer.productType === "MONTHLY" ? "Gói tháng" : "Gói năm"}</h3>
            <p className="text-sm text-[var(--muted)]">{vehicleLabels[offer.vehicleType] ?? offer.vehicleType}</p>
          </div>
          <strong className="text-lg text-[var(--primary)]">{offer.fullPeriodPrice.toLocaleString("vi-VN")} {offer.currency}</strong>
        </div>
        <p className="mt-2 text-sm">
          {coverage.dayCovered && coverage.nightCovered ? "Ban ngày và qua đêm" : coverage.dayCovered ? "Ban ngày" : "Qua đêm"}
          {" · "}{offer.zoneId ? "Áp dụng tại khu vực chỉ định" : coverage.excludedZoneIds.length ? "Áp dụng tại các khu vực đủ điều kiện" : "Áp dụng toàn bãi"}
        </p>
        <button type="button" className="btn-primary mt-4" disabled={!selectedVehicle || purchaseBusy || resumeBusy || !!subscriptionLocked || !!blockingSubscription}
          onClick={() => void buy(offer)}>
          {purchaseBusy ? "Đang gửi yêu cầu…" : "Mua gói tháng"}
        </button>
        {(import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO_PAYMENT === "true") && <button type="button"
          className="btn-outline mt-2 w-full" disabled={!selectedVehicle || purchaseBusy || resumeBusy || !!subscriptionLocked || !!blockingSubscription}
          onClick={() => void buy(offer, true)}>
          Demo mua gói tháng · 2.000đ
        </button>}
      </article>
    })}
    {selectedVehicle && result.offers.some(offer => offer.productType === "MONTHLY") &&
      result.offers.filter(offer => offer.productType === "MONTHLY").every(offer => offer.vehicleType !== selectedVehicle.vehicleType) &&
      <p role="status">Không có gói tháng phù hợp với loại xe đã chọn.</p>}
    {result.offers.some(offer => offer.productType === "MONTHLY") && <p className="text-sm text-[var(--muted)]">Gói chỉ sử dụng khi còn chỗ.</p>}
    {result.yearlyBlockedByQ05 && <p className="text-sm text-[var(--muted)]">Gói năm hiện chưa mở bán.</p>}
    {purchaseError && <p role="alert">{purchaseError}</p>}
    {subscription && <section className="mt-2 rounded-xl border border-[var(--border)] p-4" aria-live="polite">
      <h3 className="font-semibold">Trạng thái mua gói</h3>
      {subscription.state === "PENDING_AUTHORIZATION" && <p role="status">Đang xác minh tài khoản. Vui lòng chờ…</p>}
      {subscription.state === "PENDING_ORDER" && <p role="status">Đã xác minh tài khoản, đang tạo đơn thanh toán…</p>}
      {subscription.state === "PENDING_PAYMENT" && <p role="status">{subscription.paymentOrderId
        ? "Đơn thanh toán đã sẵn sàng. Hoàn tất thanh toán trước hạn để kích hoạt gói."
        : "Đang đồng bộ đơn thanh toán. Trạng thái sẽ tự cập nhật."}</p>}
      {subscription.state === "EXPIRED" && <p role="alert">Đơn thanh toán đã hết hạn. Bạn có thể tạo yêu cầu mua mới.</p>}
      {subscription.state === "ACTIVE" && <p role="status">Gói đã kích hoạt đến {subscription.expireAt ? new Date(subscription.expireAt).toLocaleString("vi-VN") : ""}.</p>}
      {subscription.state === "REFUND_REQUESTED" && <p role="status">{subscription.code === "PAYMENT_MISMATCH"
        ? "Thông tin giao dịch chưa khớp; yêu cầu hoàn tiền đã được ghi nhận. Gói chưa được kích hoạt."
        : "Giao dịch hoàn tất sau thời hạn thanh toán; yêu cầu hoàn tiền đã được ghi nhận. Gói chưa được kích hoạt."}</p>}
      {subscription.state === "DENIED" && <p role="alert">Tài khoản hiện không đủ điều kiện mua gói. ({subscription.code})</p>}
      {subscription.state === "FAILED_DEPENDENCY" && <p role="alert">Chưa thể hoàn tất yêu cầu. Vui lòng kiểm tra lại trạng thái sau. ({subscription.code})</p>}
      {subscription.paymentOrderId && subscription.state === "PENDING_PAYMENT" &&
        <PaymentCheckout paymentOrderId={subscription.paymentOrderId} holdExpiresAt={subscription.paymentExpiresAt}
          redirectToPayOs allowDemoPay={false} />}
    </section>}
  </div>
}
