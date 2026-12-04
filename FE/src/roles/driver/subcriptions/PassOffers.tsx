import { useEffect, useState } from "react"
import { getSessionGeneration } from "../../../lib/authApi"
import { useApp } from "../../../context/AppContext"
import { announceMonthlyPassActivation, isMonthlyPassPending, passSubscriptionsChangedEvent, rememberMonthlyPassReturn } from "../../../lib/monthlyPassConfirmation"
import { passPlansApi, resolvePassServiceSiteId, type PassOffer, type PassVehicleType } from "../../../lib/passPlansApi"
import { findBlockingPassSubscription, passSubscriptionsApi, type PassSubscriptionStatus, type PassSubscriptionSummary } from "../../../lib/passSubscriptionsApi"
import { vehiclesApi, type RegisteredVehicle, formatVietnamesePlate } from "../../../lib/vehiclesApi"
import { Modal } from "../../../components/ui/Modal"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PaymentCheckout } from "../payments/PaymentCheckout"
import { MonthlyPassProgress } from "./MonthlyPassProgress"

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
    <PassOffers key={siteId} siteId={siteId} siteName={name} onRegisterVehicle={() => {
      onClose()
      window.dispatchEvent(new CustomEvent("sp:driver-profile", { detail: "vehicles" }))
    }} />
  </Modal>
}

function PassOffers({ siteId, siteName, onRegisterVehicle }: { siteId: string; siteName: string; onRegisterVehicle: () => void }) {
  const { user } = useApp()
  const [result, setResult] = useState<Awaited<ReturnType<typeof passPlansApi.offers>> | null>(null)
  const [vehicles, setVehicles] = useState<RegisteredVehicle[] | null>(null)
  const [subscriptions, setSubscriptions] = useState<PassSubscriptionSummary[] | null>(null)
  const [selectedVehicleId, setSelectedVehicleId] = useState("")
  const [error, setError] = useState("")
  const [purchaseError, setPurchaseError] = useState("")
  const [purchaseBusy, setPurchaseBusy] = useState(false)
  const [resumeBusy, setResumeBusy] = useState(false)
  const [subscription, setSubscription] = useState<PassSubscriptionStatus | null>(null)
  const [progressOpen, setProgressOpen] = useState(false)
  const [demoRequestId, setDemoRequestId] = useState<string | null>(null)
  const [retry, setRetry] = useState(0)
  const demoEnabled = import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO_PAYMENT === "true"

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
    if (!subscription || !isMonthlyPassPending(subscription.state)) return
    let active = true
    const generation = getSessionGeneration()
    const requestId = subscription.requestId
    let timer: number
    const current = () => active && generation === getSessionGeneration()
    async function refresh() {
      try {
        const value = await passSubscriptionsApi.status(requestId)
        if (!current()) return
        if (value.requestId.toLowerCase() === requestId.toLowerCase()) {
          setSubscription(value)
          if (!isMonthlyPassPending(value.state)) return
        }
      } catch {
        // A temporary status outage does not prove payment failed.
      }
      if (current()) timer = window.setTimeout(refresh, 1500)
    }
    timer = window.setTimeout(refresh, 1500)
    return () => { active = false; window.clearTimeout(timer) }
  }, [subscription?.requestId, subscription?.state])

  useEffect(() => {
    if (subscription?.requestId) window.dispatchEvent(new Event(passSubscriptionsChangedEvent))
  }, [subscription?.requestId, subscription?.state])

  useEffect(() => {
    if (!subscription || !user?.id) return
    if (subscription.state === "PENDING_PAYMENT" && subscription.paymentOrderId) {
      rememberMonthlyPassReturn(user.id, subscription.paymentOrderId, { requestId: subscription.requestId, siteName })
    }
    if (subscription.state === "ACTIVE") announceMonthlyPassActivation(subscription, siteName)
  }, [subscription, siteName, user?.id])

  async function buy(offer: PassOffer, demoPurchase = false) {
    if (!selectedVehicle || purchaseBusy || (demoPurchase && !demoEnabled)) return
    const generation = getSessionGeneration()
    setPurchaseBusy(true)
    setProgressOpen(true)
    setPurchaseError("")
    setSubscription(null)
    setDemoRequestId(null)
    try {
      const result = await passSubscriptionsApi.prepare(siteId, selectedVehicle.id, offer, crypto.randomUUID(), demoPurchase)
      if (generation !== getSessionGeneration()) return
      if (demoPurchase) setDemoRequestId(result.requestId)
      setSubscription(result)
    } catch (failure) {
      if (generation === getSessionGeneration()) setPurchaseError(failure instanceof Error ? failure.message : "Could not start the pass purchase.")
    } finally {
      setPurchaseBusy(false)
    }
  }

  async function continuePending(request: PassSubscriptionSummary) {
    if (purchaseBusy || resumeBusy) return
    const generation = getSessionGeneration()
    setResumeBusy(true)
    setProgressOpen(true)
    setPurchaseError("")
    setSubscription(null)
    try {
      const status = await passSubscriptionsApi.status(request.requestId)
      if (generation !== getSessionGeneration()) return
      if (status.requestId.toLowerCase() !== request.requestId.toLowerCase()) {
        throw new Error("The service returned a different pass request.")
      }
      setSubscription(status)
    } catch (failure) {
      if (generation === getSessionGeneration()) setPurchaseError(failure instanceof Error ? failure.message : "Could not load the pass purchase status.")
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
  const monthlyOffers = result.offers.filter(offer => offer.productType === "MONTHLY")
  const matchingOffers = selectedVehicle
    ? monthlyOffers.filter(offer => offer.vehicleType === selectedVehicle.vehicleType)
    : monthlyOffers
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
  const canonicalSiteId = resolvePassServiceSiteId(siteId)
  const blockingSubscription = selectedVehicle
    ? findBlockingPassSubscription(
      currentSubscriptions,
      canonicalSiteId,
      selectedVehicle.canonicalPlate,
    )
    : undefined
  const canReviewExisting = monthlyOffers.length === 0 && vehicles.some(vehicle =>
    findBlockingPassSubscription(currentSubscriptions, canonicalSiteId, vehicle.canonicalPlate))
  const loadedBlockingStatus = subscription?.requestId === blockingSubscription?.requestId
    ? subscription
    : undefined
  const subscriptionLocked = subscription && (isMonthlyPassPending(subscription.state) || subscription.state === "ACTIVE")
  const demoCheckout = demoEnabled && demoRequestId !== null && subscription?.requestId === demoRequestId
  const purchaseDisabled = !selectedVehicle || purchaseBusy || resumeBusy || !!subscriptionLocked || !!blockingSubscription

  return <div className="grid gap-3">
    {monthlyOffers.length === 0 && <div role="status" className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-sm">
      <p className="m-0 font-semibold">Bãi này chưa mở bán gói tháng.</p>
    </div>}
    {monthlyOffers.length > 0 && vehicles.length === 0 && (
      <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
        <p role="status" className="m-0 text-sm">Đăng ký xe để chọn và mua gói tháng.</p>
        <button type="button" className="btn-outline" onClick={onRegisterVehicle}>Đăng ký xe</button>
      </div>
    )}
    {vehicles.length > 0 && (monthlyOffers.length > 0 || canReviewExisting) && (
      <div className="grid gap-2">
        <label className="grid gap-2 text-sm font-medium">Chọn xe đã đăng ký
          <RoundedSelect className="w-full" value={selectedVehicleId} onChange={event => setSelectedVehicleId(event.target.value)}>
            {vehicles.map(vehicle => <option key={vehicle.id} value={vehicle.id}>
              {formatVietnamesePlate(vehicle)} · {vehicleLabels[vehicle.vehicleType]}
            </option>)}
          </RoundedSelect>
        </label>
        {selectedVehicle && monthlyOffers.length > 0 && matchingOffers.length === 0 &&
          <p role="status" className="m-0 text-sm text-[var(--muted)]">Không có gói tháng phù hợp với loại xe đã chọn.</p>}
      </div>
    )}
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
    {matchingOffers.map(offer => {
      const coverage = offer.ordinaryCoverageRules
      return <article key={`${offer.planId}:${offer.vehicleType}`} className="grid min-w-0 gap-4 rounded-2xl border border-[var(--border)] bg-[var(--card)] p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-x-5 gap-y-3">
          <div className="flex min-w-0 items-center gap-3">
            <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-[var(--raised)] text-[var(--primary)]" aria-hidden="true">
              <UntitledIcon name={offer.vehicleType === "MOTORCYCLE" ? "motorcycle" : offer.vehicleType === "CAR" ? "car" : "parking"} size={20} />
            </span>
            <div className="min-w-0">
              <h3 className="m-0 text-lg font-semibold">Gói tháng</h3>
              <p className="m-0 text-sm text-[var(--muted)]">{vehicleLabels[offer.vehicleType] ?? offer.vehicleType}</p>
            </div>
          </div>
          <div className="flex min-w-0 flex-wrap items-baseline gap-x-1.5">
            <strong className="text-2xl font-bold break-words tabular-nums text-[var(--primary)]">{offer.fullPeriodPrice.toLocaleString("vi-VN")}</strong>
            <span className="text-sm text-[var(--muted)]">{offer.currency} / tháng</span>
          </div>
        </div>
        <ul className="m-0 grid list-none gap-2 rounded-xl bg-[var(--bg)] p-3 text-sm">
          <li className="flex items-start gap-2.5">
            <UntitledIcon className="mt-0.5 shrink-0 text-[var(--primary)]" name="clock" size={16} aria-hidden="true" />
            <span>{coverage.dayCovered && coverage.nightCovered ? "Ban ngày và qua đêm" : coverage.dayCovered ? "Ban ngày" : "Qua đêm"}</span>
          </li>
          <li className="flex items-start gap-2.5">
            <UntitledIcon className="mt-0.5 shrink-0 text-[var(--primary)]" name="map-pin" size={16} aria-hidden="true" />
            <span>{offer.zoneId ? "Áp dụng tại khu vực chỉ định" : coverage.excludedZoneIds.length ? "Áp dụng tại các khu vực đủ điều kiện" : "Áp dụng toàn bãi"}</span>
          </li>
        </ul>
        <div className="grid gap-2 sm:flex sm:flex-wrap">
          <button type="button" className="btn-primary min-h-11 justify-center" disabled={purchaseDisabled} onClick={() => void buy(offer)}>
            {purchaseBusy ? "Đang gửi yêu cầu…" : "Mua gói tháng"}
          </button>
          {demoEnabled && <button type="button" className="btn-outline min-h-11 justify-center" disabled={purchaseDisabled}
            onClick={() => void buy(offer, true)}>
            Mua demo · 2.000đ
          </button>}
        </div>
      </article>
    })}
    {matchingOffers.length > 0 && <p className="text-sm text-[var(--muted)]">Gói chỉ sử dụng khi còn chỗ.</p>}
    {monthlyOffers.length > 0 && result.yearlyBlockedByQ05 && <p className="text-sm text-[var(--muted)]">Gói năm hiện chưa mở bán.</p>}
    {!progressOpen && (subscription || purchaseBusy || resumeBusy || purchaseError) && (
      <button type="button" className="btn-outline justify-self-start" onClick={() => setProgressOpen(true)}>Xem tiến trình mua gói</button>
    )}
    {progressOpen && <Modal title="Monthly pass progress" lang="en"
      className={subscription?.paymentOrderId && subscription.state === "PENDING_PAYMENT" ? "max-w-[840px]!" : "max-w-[640px]!"}
      onClose={() => setProgressOpen(false)}>
      <MonthlyPassProgress status={subscription} error={purchaseError} />
      {subscription?.paymentOrderId && subscription.state === "PENDING_PAYMENT" &&
        <div className="mt-4">
          <PaymentCheckout key={subscription.paymentOrderId} paymentOrderId={subscription.paymentOrderId}
            holdExpiresAt={subscription.paymentExpiresAt} showMethodPicker={!demoCheckout}
            redirectToPayOs={!demoCheckout} allowDemoPay={demoCheckout && Boolean(subscription.paymentExpiresAt)} />
        </div>}
      <div className="reservation-checkout-actions mt-4">
        <button type="button" className="btn-primary" onClick={() => setProgressOpen(false)}>
          {purchaseError || (subscription && !isMonthlyPassPending(subscription.state)) ? "Done" : "Hide progress"}
        </button>
      </div>
    </Modal>}
  </div>
}
