import { useState, useEffect, useRef } from "react"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { ParkingHistory, type ParkingHistoryRecord } from "../../../components/history/ParkingHistory"
import { PageHeader } from "../../../components/ui/PageHeader"
import { AuthApiError } from "../../../lib/authApi"
import { showUiToast } from "../../../lib/uiToast"
import { formatStatus } from "../../../lib/formatStatus"
import {
  reservationApi,
  type OperatorSite,
  type ParkingSessionHistoryEntry,
  type WalkInParkingSession,
  paymentApi,
} from "../../../lib/operatorApi"
import {
  invalidateOperatorParkingSessions,
  subscribeOperatorParkingSessions,
} from "../../../lib/operatorRealtimeResources"
import { filterPendingCheckInsOnCheckout } from "../parking-lot/useLotStatus"
import { PlateScanPanel } from "./PlateScanPanel"
import type { Booking } from "../../../lib/types"

type GateAction = "check-in" | "check-out"
type CheckoutPayment = "CASH" | "PAYOS" | "DEMO" | "PAYOS_TEST"
const historyDateTime = new Intl.DateTimeFormat("en-US", { dateStyle: "medium", timeStyle: "short" })
type QuickGateResult =
  | { kind: "reservation"; booking: Booking; action: GateAction }
  | { kind: "walk-in"; plate: string; session: WalkInParkingSession | null; action: GateAction; vehicleType?: string }

function notifyDemoSlotScan(
  siteId: string,
  action: GateAction,
  plate: string,
  imageUrl?: string,
  session?: {
    id: string
    reservationId?: string | null
    entryTime: string
    entryImageUrl: string | null
    vehicleType: string
    ticketReference?: string
    originalPlate?: string
    normalizedPlate?: string
    status?: string
    slotId?: string | null
    recordedSlotId?: string | null
  },
) {
  if (action === "check-in" && !session?.recordedSlotId && typeof window !== "undefined") {
    const storageKey = `smartpark:demo-pending-checkins:${siteId}`
    const pending = JSON.parse(window.localStorage.getItem(storageKey) ?? "[]") as Array<{
      plate: string
      imageUrl?: string
      vehicleType?: string
      slotId?: string | null
      session?: object
    }>
    pending.push({
      plate,
      imageUrl,
      vehicleType: session?.vehicleType,
      slotId: session?.slotId ?? undefined,
      session,
    })
    window.localStorage.setItem(storageKey, JSON.stringify(pending))
  } else if (action === "check-out" && typeof window !== "undefined") {
    const storageKey = `smartpark:demo-pending-checkins:${siteId}`
    try {
      const pending = JSON.parse(window.localStorage.getItem(storageKey) ?? "[]") as Array<{
        plate: string
        slotId?: string | null
        session?: {
          id?: string
          reservationId?: string | null
          originalPlate?: string
          normalizedPlate?: string
        }
      }>
      const filtered = filterPendingCheckInsOnCheckout(pending, {
        siteId,
        plate,
        sessionId: session?.id,
        reservationId: session?.reservationId,
        slotId: session?.slotId,
      })
      window.localStorage.setItem(storageKey, JSON.stringify(filtered))
    } catch {
      // ignore parse errors
    }
  }
  window.dispatchEvent(new CustomEvent(
    action === "check-in" ? "smartpark:demo-check-in" : "smartpark:demo-check-out",
    {
      detail: {
        siteId,
        plate,
        imageUrl,
        vehicleType: session?.vehicleType,
        sessionId: session?.id,
        reservationId: session?.reservationId,
        slotId: session?.slotId ?? undefined,
        recordedSlotId: session?.recordedSlotId ?? undefined,
        session: session
          ? {
              id: session.id,
              reservationId: session.reservationId,
              originalPlate: session.originalPlate ?? plate,
              normalizedPlate: session.normalizedPlate ?? plate.replace(/[^a-zA-Z0-9]/g, "").toUpperCase(),
              vehicleType: session.vehicleType,
              ticketReference: session.ticketReference ?? `WALKIN-${session.id.slice(0, 8).toUpperCase()}`,
              entryTime: session.entryTime,
              exitTime: null,
              status: session.status ?? "ACTIVE",
              entryImageUrl: session.entryImageUrl ?? imageUrl ?? null,
              exitImageUrl: null,
            }
          : undefined,
      },
    },
  ))
}

interface CheckInOutProps {
  mode: "check-in" | "check-out"
  lot: OperatorSite | null
  initialPlateQuery?: string
  realtimeRevision?: number
  onDataChanged?: () => void
}

export function CheckInOut({
  mode,
  lot,
  initialPlateQuery = "",
  realtimeRevision = 0,
  onDataChanged,
}: CheckInOutProps) {
  // Quick lookup state
  const [quickInput, setQuickInput] = useState(initialPlateQuery)
  const [quickResult, setQuickResult] = useState<QuickGateResult | null>(null)
  const [preferredWalkInSlotId, setPreferredWalkInSlotId] = useState("")
  const [omitCheckInImage, setOmitCheckInImage] = useState(false)
  const [quickResultNoImage, setQuickResultNoImage] = useState(false)
  const [quickError, setQuickError] = useState("")
  const [latestScanImage, setLatestScanImage] = useState("")
  const [latestImageIsUpload, setLatestImageIsUpload] = useState(false)

  // Confirmation modal state for check-in / check-out
  const [confirmingAction, setConfirmingAction] = useState<{
    booking: Booking
    action: "check-in" | "check-out"
    imageData?: string
  } | null>(null)
  const [actionLoading, setActionLoading] = useState(false)
  const [actionFeedback, setActionFeedback] = useState<{
    type: "success" | "error"
    message: string
  } | null>(null)
  const [lookupLoading, setLookupLoading] = useState(false)
  const [sessionsLoading, setSessionsLoading] = useState(false)
  const [sessionsError, setSessionsError] = useState("")

  const [sessions, setSessions] = useState<ParkingSessionHistoryEntry[]>([])
  const [paymentMessage, setPaymentMessage] = useState("")
  const [preparedCheckout, setPreparedCheckout] = useState<{
    siteId: string
    referenceId: string
    isTest: boolean
    imageData?: string
    result: Awaited<ReturnType<typeof paymentApi.prepare>>
  } | null>(null)
  const checkoutReference = confirmingAction?.booking.id ??
    (quickResult?.kind === "reservation" ? quickResult.booking.id : quickResult?.session?.id)
  const [feePreview, setFeePreview] = useState<{ siteId: string; referenceId: string; amount: number } | null>(null)
  const previewRequest = useRef(0)
  const currentPrepared = preparedCheckout?.siteId === lot?.id && preparedCheckout?.referenceId === checkoutReference
    ? preparedCheckout : null
  const checkoutPrice = currentPrepared
    ? currentPrepared.result.isMonthlyCovered ? 0 : currentPrepared.result.order?.amount ?? null
    : feePreview?.siteId === lot?.id && feePreview?.referenceId === checkoutReference ? feePreview?.amount ?? null : null
  const checkoutFeeLabel = currentPrepared ? "Amount due" : "Estimated parking fee"
  const isCheckoutPending = Boolean(checkoutReference && (sessions.some(session =>
    session.siteId === lot?.id && session.status === "PENDING_PAYMENT" &&
    (session.id === checkoutReference || session.reservationId === checkoutReference)) ||
    (quickResult?.kind === "reservation" && quickResult.booking.paymentStatus === "pending")))
  const checkoutCloseLabel = currentPrepared || isCheckoutPending ? "Close" : "Cancel"
  const checkoutIsMonthlyCovered = preparedCheckout && preparedCheckout.siteId === lot?.id &&
    preparedCheckout.referenceId === checkoutReference
    ? preparedCheckout.result.isMonthlyCovered
    : false
  const [pricingLoading, setPricingLoading] = useState(false)
  const canStartCheckout = !pricingLoading && (checkoutPrice !== null || isCheckoutPending)

  useEffect(() => {
    setFeePreview(null)
    setPricingLoading(false)
    return () => { previewRequest.current++ }
  }, [lot?.id, mode])

  function dismissQuickResult() {
    previewRequest.current++
    setPricingLoading(false)
    setQuickResult(null)
  }

  function walkInSlotCandidates(vehicleType?: string) {
    const normalizedVehicleType = vehicleType?.toUpperCase().includes("MOTO") ||
      vehicleType?.toUpperCase().includes("BIKE")
      ? "MOTORCYCLE"
      : vehicleType?.toUpperCase().includes("CAR")
        ? "CAR"
        : undefined
    return (lot?.slots ?? []).filter((slot) => slot.status === "available" &&
      slot.physicalState !== "OCCUPIED" &&
      (!slot.reservationState || slot.reservationState === "UNRESERVED") &&
      slot.isBookable !== false &&
      (slot.vehicleType === "ANY" || !normalizedVehicleType || slot.vehicleType.toUpperCase() === normalizedVehicleType))
  }

  useEffect(() => setPreferredWalkInSlotId(""), [lot?.id])

  function slotLabel(booking: Booking) {
    return lot?.slots.find((slot) => slot.id === booking.slotId)?.number ?? booking.slotNumber
  }

  function sessionSlotLabel(session: ParkingSessionHistoryEntry) {
    return (
      lot?.slots.find((slot) => slot.id === session.currentSlotId)?.number ??
      session.slotNumber ??
      "—"
    )
  }

  useEffect(() => {
    if (!lot) {
      setSessions([])
      setSessionsLoading(false)
      setSessionsError("")
      return
    }
    let active = true
    const siteId = lot.id
    setSessions(current => current.filter(session => session.siteId === siteId))
    setSessionsLoading(true)
    setSessionsError("")
    const unsubscribe = subscribeOperatorParkingSessions(siteId, (snapshot) => {
      if (!active) return
      if (snapshot.data) {
        setSessions(snapshot.data)
      }
      if (snapshot.lastOutcome === "error") {
        setSessionsError(
          snapshot.lastError instanceof Error
            ? snapshot.lastError.message
            : "Could not load parking history.",
        )
        setSessionsLoading(false)
        return
      }
      if (snapshot.lastOutcome === "synced") {
        setSessionsError("")
        setSessionsLoading(false)
        return
      }
      setSessionsLoading(snapshot.inFlight && !snapshot.data)
    })
    invalidateOperatorParkingSessions(siteId, "initial")
    return () => {
      active = false
      unsubscribe()
    }
  }, [lot?.id])

  useEffect(() => {
    if (!lot || sessions.length === 0) return
    try {
      const pending = JSON.parse(localStorage.getItem("smartpark.pendingCheckout") ?? "null") as
        { siteId?: string; referenceId?: string } | null
      if (pending?.siteId !== lot.id || !pending.referenceId) return
      const completed = sessions.some(session => session.status === "COMPLETED" &&
        (session.id === pending.referenceId || session.reservationId === pending.referenceId))
      if (!completed) return

      localStorage.removeItem("smartpark.pendingCheckout")
      setPreparedCheckout(null)
      setPaymentMessage("Payment confirmed. Checkout is complete.")
      setActionFeedback({ type: "success", message: "Payment confirmed and checkout completed." })
      setQuickResult(null)
      setQuickInput("")
      setConfirmingAction(null)
      showUiToast("Checkout completed", "Payment confirmation has been processed.")
      onDataChanged?.()
    } catch {
      localStorage.removeItem("smartpark.pendingCheckout")
    }
  }, [lot?.id, sessions, realtimeRevision, onDataChanged])

  useEffect(() => {
    if (!lot) return
    let active = true
    const raw = localStorage.getItem("smartpark.pendingCheckout")
    if (!raw) return
    try {
      const pending = JSON.parse(raw) as { siteId?: string; transactionId?: string }
      if (pending.siteId !== lot.id || !pending.transactionId) return
      void paymentApi.status(pending.transactionId).then((status) => {
        if (!active) return
        setPaymentMessage(
          status.status === "SUCCESS" && status.isAuthoritative
            ? "Payment confirmed. Parking history has been updated."
            : "A payment is still pending. The checkout state was restored.",
        )
      }).catch(() => {
        if (!active) return
        setPaymentMessage("A pending checkout was found. Check payOS status before retrying.")
      })
    } catch {
      localStorage.removeItem("smartpark.pendingCheckout")
    }
    return () => { active = false }
  }, [lot?.id, realtimeRevision])

  useEffect(() => {
    if (initialPlateQuery && lot) {
      setQuickInput(initialPlateQuery)
      void handleQuickSearch(initialPlateQuery)
    }
  }, [initialPlateQuery, lot?.id])

  async function handleQuickSearch(
    inputToUse?: string,
    autoCheckIn = false,
    imageData?: string,
    vehicleType?: string,
    omitImage = false,
  ) {
    setQuickError("")
    dismissQuickResult()
    setQuickResultNoImage(omitImage)
    setFeePreview(null)
    setPreparedCheckout(null)
    setPaymentMessage("")
    const term = (inputToUse ?? quickInput).trim()

    if (!lot) {
      setQuickError("Please select a parking lot first.")
      return
    }
    if (!term) {
      setQuickError("Please enter a valid license plate or booking ID.")
      return
    }

    setLookupLoading(true)
    try {
      const match = await reservationApi.lookup(lot.id, term)
      const expectedStatus = mode === "check-in" ? "confirmed" : "checked-in"
      if (match.status !== expectedStatus) {
        setQuickError(`Reservation ${match.id} is ${formatStatus(match.status)} and cannot use this gate.`)
        return
      }
      const result: QuickGateResult = {
        kind: "reservation",
        booking: match,
        action: mode,
      }
      setQuickResult(result)
      if (mode === "check-out") await loadCheckoutFee(result)

      if (autoCheckIn && mode === "check-in") {
        await executeCheckAction(match, "check-in", imageData)
      }
    } catch (error) {
      if (!(error instanceof AuthApiError) || error.status !== 404) {
        setQuickError(error instanceof Error ? error.message : "Could not find an active reservation.")
        return
      }

      if (/^[0-9a-f]{8}-[0-9a-f-]{27}$/i.test(term)) {
        setQuickError("No reservation was found for this ID.")
        return
      }

      try {
        const activeSession = await reservationApi.walkInLookup(lot.id, term)
        if (mode === "check-in") {
          setQuickError("This vehicle already has an active parking session. Use Gate Check-Out.")
          return
        }
        const assignedSlot = activeSession.slotId
          ? lot.slots.find((slot) => slot.id === activeSession.slotId)
          : undefined
        const result: QuickGateResult = {
          kind: "walk-in",
          plate: activeSession.licensePlate,
          session: assignedSlot
            ? { ...activeSession, slotNumber: assignedSlot.number }
            : activeSession,
          action: mode,
        }
        setQuickResult(result)
        await loadCheckoutFee(result)
      } catch (walkInError) {
        if (!(walkInError instanceof AuthApiError) || walkInError.status !== 404) {
          setQuickError(walkInError instanceof Error ? walkInError.message : "Could not look up the active parking session.")
          return
        }
        if (mode === "check-out") {
          setQuickError("No active parking session was found for this plate.")
          return
        }
        const result: QuickGateResult = {
          kind: "walk-in",
          plate: term,
          session: null,
          action: "check-in",
          vehicleType,
        }
        setQuickResult(result)
        await executeWalkInAction(result, "check-in", imageData, vehicleType)
      }
    } finally {
      setLookupLoading(false)
    }
  }

  async function executeCheckAction(
    booking: Booking,
    action: "check-in" | "check-out",
    imageData?: string,
    payment: CheckoutPayment = "CASH",
  ) {
    setActionLoading(true)
    setActionFeedback(null)

    try {
      if (!lot) throw new Error("Select a parking site before processing the gate action.")
      let settlement: "PAID" | "PENDING" | "FREE" = "PAID"
      if (action === "check-out") {
        settlement = await settleCheckout(payment, {
          referenceId: booking.id,
          accountId: booking.driverId,
          vehicleType: booking.vehicleType ?? "CAR",
          entryTime: booking.entryTime ?? booking.startTime,
          reservationId: booking.id,
          plateNumber: booking.licensePlate,
          imageData,
        })
        if (settlement !== "FREE") return
      }
      const updatedBooking = action === "check-in"
        ? await reservationApi.checkIn(lot.id, booking.id, booking.licensePlate, imageData)
        : settlement === "FREE"
          ? await reservationApi.checkOut(lot.id, booking.id, booking.licensePlate, imageData)
          : booking

      if (!onDataChanged) invalidateOperatorParkingSessions(lot.id, "mutation")
      setActionFeedback({
        type: "success",
        message: `${action === "check-in" ? "Check-in" : "Check-out"} completed for ${updatedBooking.licensePlate} (${slotLabel(updatedBooking)}).`,
      })
      showUiToast(action === "check-in" ? "Check-in complete" : "Check-out complete", `${updatedBooking.licensePlate} · ${slotLabel(updatedBooking)}`)
      setConfirmingAction(null)
      setQuickResult(null)
      setQuickInput("")
      if (action === "check-in") setPreferredWalkInSlotId("")
      setLatestScanImage("")
      setLatestImageIsUpload(false)
      notifyDemoSlotScan(lot.id, action, updatedBooking.licensePlate, imageData, {
        id: updatedBooking.id,
        reservationId: updatedBooking.id,
        entryTime: updatedBooking.startTime,
        entryImageUrl: updatedBooking.entryImageUrl ?? null,
        vehicleType: updatedBooking.vehicleType ?? "CAR",
        originalPlate: updatedBooking.licensePlate,
        slotId: updatedBooking.slotId,
      })
      onDataChanged?.()
    } catch (error) {
      showUiToast("Gate action failed", error instanceof Error ? error.message : "Failed to execute gate action.", "error")
      setActionFeedback({
        type: "error",
        message: error instanceof Error ? error.message : "Failed to execute gate action.",
      })
    } finally {
      setActionLoading(false)
    }

  }

  async function loadCheckoutFee(result: QuickGateResult) {
    if (!lot || actionLoading) return
    const session = result.kind === "walk-in" ? result.session : null
    const booking = result.kind === "reservation" ? result.booking : null
    const referenceId = booking?.id ?? session?.id
    if (!referenceId) return

    const requestId = ++previewRequest.current
    setFeePreview(null)
    setPricingLoading(true)
    setPaymentMessage("")
    try {
      const entryTime = booking?.entryTime ?? session?.entryTime
      if (!entryTime || !Number.isFinite(Date.parse(entryTime))) {
        throw new Error("A valid check-in time is required to estimate the parking fee.")
      }
      const estimate = await paymentApi.calculate({
        tenantId: lot.tenantId,
        siteId: lot.id,
        vehicleType: booking?.vehicleType ?? session?.vehicleType ?? "CAR",
        entryTime,
        exitTime: new Date().toISOString(),
        reservationId: booking?.id,
        sessionId: session?.id,
      })
      if (!Number.isFinite(estimate.finalAmountVnd) || estimate.finalAmountVnd < 0 || estimate.currency !== "VND") {
        throw new Error("Payment Service returned an invalid estimate.")
      }
      if (previewRequest.current === requestId)
        setFeePreview({ siteId: lot.id, referenceId, amount: estimate.finalAmountVnd })
    } catch (error) {
      if (previewRequest.current === requestId)
        setPaymentMessage(error instanceof Error ? error.message : "Could not estimate the parking fee.")
    } finally {
      if (previewRequest.current === requestId) setPricingLoading(false)
    }
  }
  async function settleCheckout(payment: CheckoutPayment, input: {
    referenceId: string
    accountId?: string
    vehicleType: string
    entryTime: string
    plateNumber?: string
    sessionId?: string
    reservationId?: string
    imageData?: string
  }): Promise<"REVIEW" | "PENDING" | "FREE"> {
    if (!lot) throw new Error("Select a parking site before processing payment.")
    const isTestPayOs = payment === "PAYOS_TEST"
    const reviewedAmount = currentPrepared?.isTest === isTestPayOs ? checkoutPrice : isTestPayOs ? 2000 : checkoutPrice
    if (checkoutPrice === null && !isCheckoutPending) throw new Error("Review the parking fee before collecting payment.")

    setPaymentMessage(isTestPayOs ? "Preparing a 2,000 VND PayOS test payment..." : "Preparing checkout…")
    let prepared: Awaited<ReturnType<typeof paymentApi.prepare>>
    const reusable = currentPrepared !== null && currentPrepared.isTest === isTestPayOs &&
      currentPrepared.imageData === input.imageData &&
      (currentPrepared.result.isMonthlyCovered ||
        Date.parse(currentPrepared.result.order?.expiresAt ?? "") > Date.now())
    try {
      prepared = reusable ? currentPrepared.result : await paymentApi.prepare({
        siteId: lot.id,
        referenceId: input.referenceId,
        vehicleType: input.vehicleType || "CAR",
        entryTime: input.entryTime,
        sessionId: input.sessionId,
        reservationId: input.reservationId,
        plateNumber: input.plateNumber,
        imageData: input.imageData,
        developmentTestPayOs: isTestPayOs,
      })
    } catch (error) {
      if (isTestPayOs && error instanceof AuthApiError && error.status === 404)
        throw new Error("The test checkout route is unavailable. Ensure OperationService is running the updated Development build.")
      throw error
    }
    const amount = prepared.isMonthlyCovered ? 0 : prepared.order?.amount
    if (amount === undefined || !Number.isFinite(amount) || amount < 0 || prepared.pricing.currency !== "VND")
      throw new Error("Payment Service returned an invalid amount.")

    setPreparedCheckout({ siteId: lot.id, referenceId: input.referenceId, isTest: isTestPayOs, imageData: input.imageData, result: prepared })
    if (prepared.order?.status === "PAID") {
      setPaymentMessage("Payment is already recorded. Refreshing parking history…")
      setHistoryRefresh(current => current + 1)
      onDataChanged?.()
      return "PENDING"
    }
    if (amount !== reviewedAmount) {
      setPaymentMessage(reviewedAmount === null
        ? "Review the amount due and select the payment action again."
        : "The final amount differs from the estimate. Review it and select the payment action again.")
      return "REVIEW"
    }
    if (prepared.isMonthlyCovered) {
      setPaymentMessage("Monthly coverage applies. Amount due: 0 VND.")
      return "FREE"
    }
    if (!prepared.order) throw new Error("Payment Service did not return a checkout order.")
    setPaymentMessage(isTestPayOs
      ? "Test payment. The session completes after PayOS confirms payment."
      : `Amount due: ${amount.toLocaleString("vi-VN")} VND`)
    const key = `checkout:${lot.id}:${input.referenceId}${isTestPayOs ? ":development-test-2000" : ""}`
    const order = prepared.order
    localStorage.setItem("smartpark.pendingCheckout", JSON.stringify({
      orderId: order.orderId, referenceId: input.referenceId, siteId: lot.id, paymentMethod: isTestPayOs ? "PAYOS" : payment,
    }))
    if (payment === "CASH") {
      const paid = await paymentApi.cash(order.orderId, key)
      rememberCheckoutTransaction(order.orderId, paid.transactionId)
      setPaymentMessage("Cash payment accepted. Waiting for checkout completion.")
      return "PENDING"
    } else if (payment === "DEMO") {
      const paid = await paymentApi.demoPay(order.orderId)
      rememberCheckoutTransaction(order.orderId, paid.transactionId)
      setPaymentMessage("Demo payment accepted. Waiting for checkout completion.")
      return "PENDING"
    } else {
      const checkout = await paymentApi.initiate(order.orderId, key, lot.id)
      localStorage.setItem("smartpark.pendingCheckout", JSON.stringify({
        orderId: order.orderId, transactionId: checkout.paymentTransactionId,
        referenceId: input.referenceId, siteId: lot.id, paymentMethod: isTestPayOs ? "PAYOS" : payment,
      }))
      // Keep the Operator sessionStorage in this tab for the PayOS return navigation.
      window.location.assign(checkout.checkoutUrl)
      setPaymentMessage("PayOS is pending. You can still choose Confirm to collect cash instead.")
      return "PENDING"
    }
    return "PENDING"
  }

  function rememberCheckoutTransaction(orderId: string, transactionId: string) {
    try {
      const pending = JSON.parse(localStorage.getItem("smartpark.pendingCheckout") ?? "null") as
        { orderId?: string } | null
      if (pending?.orderId !== orderId) return
      localStorage.setItem("smartpark.pendingCheckout", JSON.stringify({
        ...pending,
        transactionId,
      }))
    } catch {
      // OperationService still completes the session from the RabbitMQ event.
    }
  }

  async function executeWalkInAction(
    result: Extract<QuickGateResult, { kind: "walk-in" }>,
    action: GateAction,
    imageData?: string,
    vehicleType?: string,
    payment: CheckoutPayment = "CASH",
  ) {
    setActionLoading(true)
    setActionFeedback(null)

    try {
      if (!lot) throw new Error("Select a parking site before processing the gate action.")
      let session: WalkInParkingSession
      if (action === "check-in") {
        const selectedSlotId = import.meta.env.DEV ? preferredWalkInSlotId || undefined : undefined
        const selectedSlotType = lot.slots.find((slot) => slot.id === selectedSlotId)?.vehicleType
        const requestedVehicleType = vehicleType ?? result.vehicleType ??
          (selectedSlotType === "CAR" || selectedSlotType === "MOTORCYCLE" ? selectedSlotType : "CAR")
        session = await reservationApi.walkInCheckIn(
          lot.id,
          result.plate,
          imageData,
          requestedVehicleType,
          selectedSlotId,
        )
      } else {
        if (!result.session) throw new Error("The active walk-in session was not found.")
        const settlement = await settleCheckout(payment, {
          referenceId: result.session.id,
          vehicleType: result.session.vehicleType,
          entryTime: result.session.entryTime,
          sessionId: result.session.id,
          plateNumber: result.plate,
          imageData,
        })
        if (settlement === "PENDING") {
          if (payment === "CASH") invalidateOperatorParkingSessions(lot.id, "mutation")
          return
        }
        session = settlement === "FREE"
          ? await reservationApi.walkInCheckOut(lot.id, result.session.id, result.plate, imageData)
          : result.session
      }
      if (!onDataChanged) invalidateOperatorParkingSessions(lot.id, "mutation")
      setActionFeedback({
        type: "success",
        message: action === "check-in"
          ? `Walk-in check-in completed for ${session.licensePlate} (${session.slotNumber ?? "No slot assigned"}).`
          : `Walk-in check-out completed for ${session.licensePlate} (${session.slotNumber ?? "No slot assigned"}).`,
      })
      showUiToast(action === "check-in" ? "Walk-in checked in" : "Walk-in checked out", `${session.licensePlate} · ${session.slotNumber ?? "No slot assigned"}`)
      setQuickResult(null)
      setQuickInput("")
      if (action === "check-in") setPreferredWalkInSlotId("")
      setLatestScanImage("")
      setLatestImageIsUpload(false)
      notifyDemoSlotScan(lot.id, action, session.licensePlate, imageData, {
        id: session.id,
        entryTime: session.entryTime,
        entryImageUrl: session.entryImageUrl,
        vehicleType: session.vehicleType,
        ticketReference: `WALKIN-${session.id.slice(0, 8).toUpperCase()}`,
        originalPlate: session.licensePlate,
        slotId: session.slotId,
        recordedSlotId: session.slotId,
      })
      onDataChanged?.()
    } catch (error) {
      showUiToast("Walk-in action failed", error instanceof Error ? error.message : "Failed to execute walk-in gate action.", "error")
      setActionFeedback({
        type: "error",
        message: error instanceof Error ? error.message : "Failed to execute walk-in gate action.",
      })
    } finally {
      setActionLoading(false)
    }
  }

  const historyRecords: ParkingHistoryRecord[] = sessions.map((session) => ({
    id: session.id,
    plate: session.originalPlate || session.normalizedPlate || "",
    title: session.accountId ? `Account ${session.accountId.slice(0, 8)}` : "Walk-in driver",
    subtitle: session.reservationId ? "Reserved visit" : "Walk-in visit",
    slot: sessionSlotLabel(session),
    vehicleType: session.vehicleType,
    status: session.status,
    kind: session.reservationId ? "Reserved" : "Walk-in",
    startedAt: session.entryTime,
    endedAt: session.exitTime,
    showDuration: true,
    details: [
      { label: "Session ID", value: session.id },
      { label: "Reservation ID", value: session.reservationId },
      { label: "Tenant ID", value: session.tenantId },
      { label: "Site ID", value: session.siteId },
      { label: "Access Item ID", value: session.accessItemId },
      { label: "Account ID", value: session.accountId },
      { label: "Original Plate", value: session.originalPlate },
      { label: "Normalized Plate", value: session.normalizedPlate },
      { label: "Vehicle Type", value: session.vehicleType },
      { label: "Ticket Reference", value: session.ticketReference },
      { label: "Created At", value: Number.isNaN(new Date(session.createdAt).getTime()) ? "—" : historyDateTime.format(new Date(session.createdAt)) },
    ],
    evidence: [
      { label: "Check-in scan", image: session.entryImageUrl },
      { label: "Check-out scan", image: session.exitImageUrl },
    ],
  }))

  if (!lot) {
    return (
      <div className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-8 text-center text-sm text-[var(--muted)]">
        No active parking lot selected. Please choose a parking lot from the site selector.
      </div>
    )
  }

  return (
    <div className="min-w-0 space-y-5">
      <PageHeader title={mode === "check-in" ? "Gate Check-In" : "Gate Check-Out"} description={mode === "check-in" ? `Register incoming vehicles for ${lot.name}.` : `Verify outgoing vehicles and compare their entry image for ${lot.name}.`} />
      {!quickResult && paymentMessage && <p role="status" className="rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 text-sm text-[var(--fg)]">{paymentMessage}</p>}

      {/* Action Feedback Banner */}
      {actionFeedback && (
        <div
          role="status"
          className={`flex items-center justify-between rounded-xl border p-4 text-sm ${
            actionFeedback.type === "success"
              ? "border-green-500/30 bg-green-500/10 text-green-600"
              : "border-red-500/30 bg-red-500/10 text-red-600"
          }`}
        >
          <div className="flex items-center gap-2">
            <UntitledIcon
              name={actionFeedback.type === "success" ? "check-circle" : "alert"}
              size={18}
            />
            <span>{actionFeedback.message}</span>
          </div>
          <button
            type="button"
            onClick={() => setActionFeedback(null)}
            className="text-xs font-semibold hover:underline"
          >
            Dismiss
          </button>
        </div>
      )}

      <PlateScanPanel
        siteId={lot.id}
        tenantId={lot.tenantId}
        direction={mode === "check-in" ? "INBOUND" : "OUTBOUND"}
        mode={mode}
        onImageCaptured={(imageData) => {
          setLatestScanImage(imageData)
          setLatestImageIsUpload(true)
        }}
        onPlateRecognized={async (plate, confidence, imageData, vehicleType, isUploadedImage) => {
          setLatestScanImage(imageData ?? "")
          setLatestImageIsUpload(isUploadedImage ?? false)
          setQuickInput(plate)
          await handleQuickSearch(
            plate,
            mode === "check-in" &&
              typeof confidence === "number" &&
              Number.isFinite(confidence) &&
              confidence >= 0.9,
            imageData,
            vehicleType,
          )
        }}
      />

      {/* Manual entry follows the camera workflow in both directions. */}
      <div className="min-w-0 rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 sm:p-5">
        {mode === "check-in" && import.meta.env.DEV && (
          <select
            aria-label="Choose a parking slot (optional)"
            className="mb-3 max-w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm text-[var(--fg)] sm:min-w-64"
            value={preferredWalkInSlotId}
            onChange={(event) => setPreferredWalkInSlotId(event.target.value)}
          >
            <option value="">Assign during slot scan</option>
            {walkInSlotCandidates().map((slot) => (
              <option key={slot.id} value={slot.id}>{slot.number} · {slot.vehicleType}</option>
            ))}
          </select>
        )}
        <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
          <div className="flex min-w-0 items-center gap-3">
            <div className="rounded-lg bg-[var(--primary)]/10 p-2 text-[var(--primary)]">
              <UntitledIcon name="car" size={20} />
            </div>
            <div>
              <h2 className="text-base font-bold text-[var(--fg)]">
                {mode === "check-in" ? "Manual Check-In" : "Manual Check-Out"}
              </h2>
              <p className="text-xs text-[var(--muted)]">
                {mode === "check-in"
                  ? "Enter a license plate when you need to check in a vehicle manually."
                  : "Enter a license plate to find and confirm its check-out manually."}
              </p>
            </div>
          </div>
        </div>

        <div className="flex flex-col gap-3 sm:flex-row sm:items-stretch">
          <div className="relative min-w-0 flex-1">
            <label htmlFor="gate-plate-input" className="sr-only">Enter vehicle license plate manually</label>
            <input
              id="gate-plate-input"
              className="w-full rounded-lg border border-[var(--border)] bg-[var(--bg)] px-3 py-2.5 text-sm text-[var(--fg)] outline-none focus:border-[var(--primary)] uppercase font-mono tracking-wider"
              value={quickInput}
              onChange={(e) => {
                setQuickInput(e.target.value)
                if (!latestImageIsUpload) setLatestScanImage("")
              }}
              onKeyDown={(e) => e.key === "Enter" && handleQuickSearch(undefined, false, undefined, undefined, omitCheckInImage)}
              placeholder="Enter license plate"
            />
          </div>
          <button
            type="button"
            className="btn-primary justify-center px-6 py-2.5 text-sm sm:shrink-0"
            onClick={() => handleQuickSearch(undefined, false, undefined, undefined, omitCheckInImage)}
          >
            <UntitledIcon name="search" size={16} /> {mode === "check-in" ? "Check-In" : "Check-Out"}
          </button>
        </div>
        {mode === "check-in" && (
          <label className="mt-3 flex cursor-pointer items-start gap-2 text-xs text-[var(--muted)]">
            <input
              aria-label="Do not attach a check-in image"
              checked={omitCheckInImage}
              className="mt-0.5 accent-[var(--primary)]"
              onChange={(event) => setOmitCheckInImage(event.target.checked)}
              type="checkbox"
            />
            <span>Do not attach a check-in image</span>
          </label>
        )}
      </div>

      {quickError && (
        <div role="alert" className="flex items-center gap-1.5 text-xs font-medium text-red-600">
          <UntitledIcon name="alert" size={14} />
          <span>{quickError}</span>
        </div>
      )}

        {/* Lookup result is limited to the active direction. */}
        {quickResult && (
          <div className="min-w-0 rounded-xl border border-[var(--border)] bg-[var(--card)] p-4 animate-in sm:p-5">
            <div className="flex flex-wrap items-start justify-between gap-2 border-b border-[var(--border)] pb-3">
            <div className="flex items-start gap-3">
              <div className="grid justify-items-start gap-1">
                <span className="font-mono text-base font-bold bg-[var(--card)] px-2.5 py-1 rounded border border-[var(--border)] text-[var(--fg)]">
                  {quickResult.kind === "reservation" ? quickResult.booking.licensePlate : quickResult.plate}
                </span>
                {mode === "check-out" && checkoutIsMonthlyCovered &&
                  <span className="rounded-full border border-[var(--border)] px-2 py-0.5 text-[10px] font-semibold text-[var(--primary)]">
                    Monthly pass
                  </span>}
              </div>
                <span
                  className={`rounded-full px-2.5 py-0.5 text-xs font-bold uppercase ${
                    quickResult.action === "check-in"
                      ? "bg-green-500/15 text-green-600"
                      : "bg-blue-500/15 text-blue-600"
                  }`}
                >
                  Action: {quickResult.action.toUpperCase()}
                </span>
              </div>
              <span className="text-xs text-[var(--muted)] font-mono">
                {quickResult.kind === "reservation"
                  ? `Booking #${quickResult.booking.id}`
                  : quickResult.session
                    ? `Walk-in session #${quickResult.session.id}`
                    : "No reservation — walk-in vehicle"}
              </span>
            </div>

            {mode === "check-out" && (
              <div className="mt-4 grid gap-3 sm:grid-cols-2">
                <EvidenceImage
                  label="Check-in image"
                  image={quickResult.kind === "reservation"
                    ? quickResult.booking.entryImageUrl ?? null
                    : quickResult.session?.entryImageUrl ?? null}
                />
                <EvidenceImage label="Current check-out scan" image={latestScanImage || null} />
              </div>
            )}

            {quickResult.kind === "reservation" ? (
              <div className="mt-3 grid grid-cols-2 gap-3 sm:grid-cols-4 text-xs">
                <div>
                  <span className="text-[var(--muted)] block">Assigned Slot:</span>
                  <span className="font-bold text-[var(--fg)] text-sm">{slotLabel(quickResult.booking)}</span>
                </div>
                <div>
                  <span className="text-[var(--muted)] block">Booking Window:</span>
                  <span className="font-medium text-[var(--fg)]">
                    {new Date(quickResult.booking.startTime).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })} –{" "}
                    {new Date(quickResult.booking.endTime).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })}
                  </span>
                </div>
                <div>
                  <span className="text-[var(--muted)] block">Driver ID:</span>
                  <span className="font-mono text-[var(--fg)]">{quickResult.booking.driverId.slice(0, 10)}...</span>
                </div>
                <div>
                  <span className="text-[var(--muted)] block">Payment status:</span>
                  <span className="font-bold text-[var(--fg)]">
                    {quickResult.booking.paymentStatus ? formatStatus(quickResult.booking.paymentStatus) : "Managed by Payment Service"}
                  </span>
                </div>
              </div>
            ) : (
              <div className="mt-3 grid grid-cols-2 gap-3 text-xs">
                <div>
                  <span className="text-[var(--muted)] block">Slot:</span>
                  <span className="font-bold text-[var(--fg)] text-sm">
                    {quickResult.session?.slotNumber ?? "Not assigned"}
                  </span>
                </div>
                {quickResult.session && (
                  <div>
                    <span className="text-[var(--muted)] block">Entry Time:</span>
                    <span className="font-medium text-[var(--fg)]">
                      {new Date(quickResult.session.entryTime).toLocaleString()}
                    </span>
                  </div>
                )}
                <p className="col-span-2 text-[var(--muted)]">
                  Walk-in parking fees are handled by the payment workflow at check-out.
                </p>
              </div>
            )}

            {quickResult.action === "check-out" && (
              <div className="mt-4 rounded-lg border border-blue-500/30 bg-blue-500/10 px-3 py-2">
                <span className="text-xs text-[var(--muted)]">{checkoutFeeLabel}</span>
                <div className="text-xl font-bold text-[var(--fg)]">
                  {pricingLoading
                    ? "Calculating..."
                    : checkoutPrice === null
                      ? paymentMessage ? "Fee unavailable" : "Loading parking fee…"
                      : `${checkoutPrice.toLocaleString("vi-VN")} VND`}
                </div>
                {paymentMessage && <p role="status" className="mt-2 text-xs text-[var(--muted)]">{paymentMessage}</p>}
                {checkoutPrice === null && paymentMessage && !pricingLoading && <button type="button" className="btn-outline mt-3" disabled={actionLoading || lookupLoading}
                  onClick={() => void loadCheckoutFee(quickResult)}>Retry loading fee</button>}
              </div>
            )}

            <div className="mt-4 flex flex-wrap justify-end gap-2">
              <button
                type="button"
                className="btn-outline text-xs py-1.5 px-3"
                disabled={actionLoading}
                onClick={dismissQuickResult}
              >
                {quickResult.action === "check-out" ? checkoutCloseLabel : "Cancel"}
              </button>
              {quickResult.action === "check-in"
                ? (quickResult.kind === "reservation" ? (
                <button
                  type="button"
                  className="btn-primary justify-center px-4 py-2 text-xs sm:shrink-0"
                  disabled={actionLoading || lookupLoading}
                  onClick={() => setConfirmingAction({
                    ...quickResult,
                    imageData: quickResultNoImage ? undefined : latestScanImage || undefined,
                  })}
                >
                  Confirm Check-In
                </button>
                ) : null)
                : quickResult.kind === "walk-in" ? (
                <>
                  <button
                    type="button"
                    className="rounded-lg bg-blue-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-blue-700"
                    disabled={actionLoading || lookupLoading || !canStartCheckout}
                    onClick={() => void executeWalkInAction(quickResult, "check-out", latestScanImage || undefined, quickResult.vehicleType, "PAYOS")}
                  >
                    Transfer Money
                  </button>
                  <button
                    type="button"
                    className="rounded-lg bg-green-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-green-700"
                    disabled={actionLoading || lookupLoading || !canStartCheckout}
                    onClick={() => void executeWalkInAction(quickResult, "check-out", latestScanImage || undefined, quickResult.vehicleType, "CASH")}
                  >
                    Confirm Cash
                  </button>
                  <button
                    type="button"
                    className="rounded-lg border border-amber-500 px-4 py-1.5 text-xs font-semibold text-amber-600 hover:bg-amber-500/10"
                    disabled={actionLoading || lookupLoading || !canStartCheckout}
                    onClick={() => void executeWalkInAction(quickResult, "check-out", latestScanImage || undefined, quickResult.vehicleType, "DEMO")}
                  >
                    Demo payOS
                  </button>
                  {import.meta.env.DEV && (
                    <button
                      type="button"
                      className="rounded-lg border border-violet-500 px-4 py-1.5 text-xs font-semibold text-violet-600 hover:bg-violet-500/10"
                      disabled={actionLoading || lookupLoading || !canStartCheckout}
                      onClick={() => void executeWalkInAction(quickResult, "check-out", latestScanImage || undefined, quickResult.vehicleType, "PAYOS_TEST")}
                    >
                      Test PayOS · 2,000 VND
                    </button>
                  )}
                </>
              ) : (
                <button
                  type="button"
                  className="rounded-lg bg-blue-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-blue-700"
                  disabled={actionLoading || lookupLoading}
                  onClick={() => setConfirmingAction({ ...quickResult, imageData: latestScanImage || undefined })}
                >
                  Continue to Payment
                </button>
              )}
            </div>
          </div>
        )}
      <ParkingHistory
        title="Parking History"
        scope={lot.name}
        scopeKey={lot.id}
        records={historyRecords}
        dateLabel="Entry"
        emptyMessage="Parking sessions for this site will appear here after check-in."
        loading={sessionsLoading}
        quietLoading
        error={sessionsError}
        onRetry={() => {
          if (lot) invalidateOperatorParkingSessions(lot.id, "mutation")
        }}
        showVehicleFilter
      />
      {/* MODAL 2: Action Confirmation Dialog */}
      {confirmingAction && (
        <div
          role="presentation"
          className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm"
          onMouseDown={(e) => !actionLoading && e.target === e.currentTarget && setConfirmingAction(null)}
        >
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="confirm-gate-title"
            className={`w-full rounded-2xl border border-[var(--border)] bg-[var(--card)] shadow-2xl animate-in text-sm text-[var(--fg)] ${
              confirmingAction.action === "check-out"
                ? "max-h-[calc(100dvh-2rem)] max-w-2xl overflow-y-auto p-4 sm:p-6"
                : "max-w-md p-6"
            }`}
          >
            <div className="flex items-center gap-3">
              <div
                className={`rounded-xl p-3 ${
                  confirmingAction.action === "check-in"
                    ? "bg-green-500/10 text-green-600"
                    : "bg-blue-500/10 text-blue-600"
                }`}
              >
                <UntitledIcon
                  name={confirmingAction.action === "check-in" ? "check-circle" : "car"}
                  size={24}
                />
              </div>
              <div>
                <h3 id="confirm-gate-title" className="text-base font-bold text-[var(--fg)]">
                  Confirm Gate {confirmingAction.action === "check-in" ? "Check-In" : "Check-Out"}
                </h3>
                <p className="text-xs text-[var(--muted)]">
                  Verify vehicle details before opening barrier gate
                </p>
              </div>
            </div>

            <div className="mt-4 space-y-2 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3.5 text-xs [&>div]:gap-3 [&>div>span:first-child]:shrink-0 [&>div>span:last-child]:min-w-0 [&>div>span:last-child]:text-right [&>div>span:last-child]:[overflow-wrap:anywhere]">
              <div className="flex justify-between">
                <span className="text-[var(--muted)]">Vehicle Plate:</span>
                <span className="font-mono font-bold text-[var(--fg)]">
                  <span className="block">{confirmingAction.booking.licensePlate}</span>
                  {confirmingAction.action === "check-out" && checkoutIsMonthlyCovered &&
                  <span className="mt-1 inline-block rounded-full border border-[var(--border)] px-2 py-0.5 text-[10px] font-sans font-semibold text-[var(--primary)]">
                      Monthly pass
                    </span>}
                </span>
              </div>
              <div className="flex justify-between">
                <span className="text-[var(--muted)]">Slot Number:</span>
                <span className="font-bold text-[var(--primary)]">
                  {confirmingAction.booking.slotNumber || "Not assigned"}
                </span>
              </div>
              <div className="flex justify-between">
                <span className="text-[var(--muted)]">Facility:</span>
                <span>{confirmingAction.booking.lotName}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-[var(--muted)]">Current Status:</span>
                <span className="font-semibold">{formatStatus(confirmingAction.booking.status)}</span>
              </div>
            </div>

            {confirmingAction.action === "check-out" && (
              <div className="mt-4 grid gap-3 sm:grid-cols-2">
                <EvidenceImage
                  label="Check-in image"
                  image={confirmingAction.booking.entryImageUrl ?? null}
                />
                <EvidenceImage label="Current check-out scan" image={confirmingAction.imageData ?? null} />
              </div>
            )}

            <p className="mt-3 text-xs text-[var(--muted)]">
              {confirmingAction.action === "check-in"
                ? "This will set slot status to OCCUPIED and mark the booking as CHECKED-IN."
                : "Review the amount due before collecting payment. Operations completes checkout after recording departure."}
            </p>

            {confirmingAction.action === "check-out" && (
              <div className="mt-4 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-3">
                <p className="text-xs text-[var(--muted)]">{checkoutFeeLabel}</p>
                <p className="text-xl font-bold text-[var(--fg)]">
                  {pricingLoading
                    ? "Calculating..."
                    : checkoutPrice === null
                      ? paymentMessage ? "Fee unavailable" : "Loading parking fee…"
                      : `${checkoutPrice.toLocaleString("vi-VN")} VND`}
                </p>
                {paymentMessage && <p role="status" className="mt-2 text-xs text-[var(--muted)]">{paymentMessage}</p>}
                {checkoutPrice === null && paymentMessage && !pricingLoading && <button type="button" className="btn-outline mt-3" disabled={actionLoading}
                  onClick={() => void loadCheckoutFee({ kind: "reservation", booking: confirmingAction.booking, action: "check-out" })}>Retry loading fee</button>}
              </div>
            )}

            <div className="mt-5 flex flex-wrap justify-end gap-2">
              <button
                type="button"
                className="btn-outline text-xs py-1.5 px-3"
                disabled={actionLoading}
                onClick={() => setConfirmingAction(null)}
              >
                {confirmingAction.action === "check-out" ? checkoutCloseLabel : "Cancel"}
              </button>
              {confirmingAction.action === "check-in" ? (
                <button
                  type="button"
                  className="rounded-lg bg-green-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-green-700"
                  disabled={actionLoading}
                  onClick={() => void executeCheckAction(confirmingAction.booking, "check-in", confirmingAction.imageData)}
                >
                  {actionLoading ? "Processing..." : "Confirm Check-In"}
                </button>
              ) : (
                <>
                  <button
                    type="button"
                    className="rounded-lg bg-blue-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-blue-700"
                    disabled={actionLoading || !canStartCheckout}
                    onClick={() => void executeCheckAction(confirmingAction.booking, "check-out", confirmingAction.imageData, "PAYOS")}
                  >
                    Transfer Money
                  </button>
                  <button
                    type="button"
                    className="rounded-lg bg-green-600 px-4 py-1.5 text-xs font-semibold text-white hover:bg-green-700"
                    disabled={actionLoading || !canStartCheckout}
                    onClick={() => void executeCheckAction(confirmingAction.booking, "check-out", confirmingAction.imageData, "CASH")}
                  >
                    Confirm Cash
                  </button>
                  <button
                    type="button"
                    className="rounded-lg border border-amber-500 px-4 py-1.5 text-xs font-semibold text-amber-600 hover:bg-amber-500/10"
                    disabled={actionLoading || !canStartCheckout}
                    onClick={() => void executeCheckAction(confirmingAction.booking, "check-out", confirmingAction.imageData, "DEMO")}
                  >
                    Demo payOS
                  </button>
                </>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  )
}

function EvidenceImage({ label, image }: { label: string; image: string | null }) {
  return (
    <div className="min-w-0">
      <p className="mb-1 text-xs font-semibold text-[var(--muted)]">{label}</p>
      {image ? (
        <img
          src={image}
          alt={label}
          className="h-40 w-full rounded-lg border border-[var(--border)] bg-black object-contain"
        />
      ) : (
        <div className="flex h-40 items-center justify-center rounded-lg border border-dashed border-[var(--border)] bg-[var(--card)] px-3 text-center text-xs text-[var(--muted)]">
          No image saved for this session.
        </div>
      )}
    </div>
  )
}
