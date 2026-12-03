import { useState } from "react"
import type { OperatorSite, OperatorSlot } from "../../../lib/operatorApi"
import { Modal } from "../../../components/ui/Modal"
import { formatStatus } from "../../../lib/formatStatus"
import {
  formatSlotLabel,
  mapSlotVisualState,
  type PhysicalState,
  type ReservationState,
} from "@/lib/operationalLayout"
import { SLOT_VISUAL_STATE_HEX } from "@/lib/3d/parking3DConfig"

const PHYSICAL_STATE_LABELS: Record<PhysicalState, string> = {
  AVAILABLE: "AVAILABLE",
  OCCUPIED: "OCCUPIED",
  MAINTENANCE: "UNDER MAINTENANCE",
  UNAVAILABLE: "OUT OF SERVICE",
  UNKNOWN: "STATE UNKNOWN",
}

const RESERVATION_STATE_LABELS: Record<ReservationState, string> = {
  UNRESERVED: "None",
  RESERVED: "Reserved",
  PROTECTED: "Protected hold",
  BACKUP: "Backup hold",
}

const RESERVATION_STATE_TONE: Record<ReservationState, string> = {
  UNRESERVED: "text-[var(--muted)]",
  RESERVED: "bg-[var(--status-reserved-bg)] text-[var(--reserved)]",
  PROTECTED: "bg-[var(--status-reserved-bg)] text-[var(--reserved)]",
  // Painted from SLOT_VISUAL_STATE_HEX.backup below, so the chip matches the
  // 3D mesh, the 2D grid and the legend instead of reusing the amber reserved
  // tone (the original defect) or the muted `--backup` theme violet.
  BACKUP: "",
}

export function SlotInspectionModal({ lot, inspectedSlot, isOutdoor, onClose, onManualScan }: {
  lot: OperatorSite
  inspectedSlot: OperatorSlot | null
  isOutdoor: boolean
  onClose: () => void
  onManualScan: (plate: string, slotId: string) => Promise<void>
}) {
  const [manualPlate, setManualPlate] = useState("")
  const [manualError, setManualError] = useState("")
  const [manualSuccess, setManualSuccess] = useState(false)
  const [manualSubmitting, setManualSubmitting] = useState(false)
  const physicalState = inspectedSlot?.physicalState ?? "UNKNOWN"
  const reservationState = inspectedSlot?.reservationState ?? "UNRESERVED"
  const visualState = mapSlotVisualState({ physicalState, reservationState })
  const physicalHex = SLOT_VISUAL_STATE_HEX[visualState]
  const physicalLabel = PHYSICAL_STATE_LABELS[physicalState] ?? "STATE UNKNOWN"
  const reservationLabel = RESERVATION_STATE_LABELS[reservationState] ?? "Unknown"
  const reservationTone = RESERVATION_STATE_TONE[reservationState] ?? "text-[var(--muted)]"
  const reservationStyle =
    reservationState === "BACKUP"
      ? {
          color: SLOT_VISUAL_STATE_HEX.backup,
          backgroundColor: `${SLOT_VISUAL_STATE_HEX.backup}1f`,
        }
      : undefined
  const isBookable = inspectedSlot?.isBookable === true
  const canManualScan = inspectedSlot?.physicalState === "AVAILABLE" &&
    !inspectedSlot.demoSession && !inspectedSlot.demoPlate && !inspectedSlot.demoImageUrl

  async function submitManualScan(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!inspectedSlot || manualSubmitting) return
    setManualError("")
    setManualSuccess(false)
    setManualSubmitting(true)
    try {
      await onManualScan(manualPlate.trim(), inspectedSlot.id)
      setManualSuccess(true)
    } catch (error) {
      setManualError(error instanceof Error ? error.message : "Could not manually scan this parking slot.")
    } finally {
      setManualSubmitting(false)
    }
  }

  if (!inspectedSlot) return null

  return (
    <Modal title={"Slot " + formatSlotLabel(inspectedSlot.number)} className="max-w-2xl! select-text" onClose={onClose}
      portalContainer={document.fullscreenElement ?? undefined}>
      {/* Status Dimensions Table */}
      <div className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 space-y-2.5 text-xs">
        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Physical State:</span>
          <span
            className="font-bold px-2 py-0.5 rounded text-xs uppercase"
            style={{ color: physicalHex, backgroundColor: `${physicalHex}1f` }}
            aria-label={`Physical state: ${physicalLabel}`}
            title={physicalState === "UNKNOWN" ? "No reliable physical reading for this bay" : undefined}
          >
            {physicalLabel}
          </span>
        </div>

        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Reservation / Hold:</span>
          <span
            className={`font-semibold px-2 py-0.5 rounded text-xs ${reservationTone}`}
            style={reservationStyle}
          >
            {reservationLabel}
          </span>
        </div>

        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Bookable:</span>
          <span
            className={`font-semibold ${isBookable ? "text-[var(--available)]" : "text-[var(--muted)]"}`}
            title={isBookable ? "Physically available and unreserved" : "Not bookable in its current state"}
          >
            {isBookable ? "Yes" : "No"}
          </span>
        </div>

        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Vehicle Category:</span>
          <span className="font-medium text-[var(--fg)]">
            {inspectedSlot.vehicleType}
          </span>
        </div>

        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Assigned plate:</span>
          <span className="font-mono font-bold text-[var(--primary)]">
            {inspectedSlot.demoPlate ?? "Not scanned"}
          </span>
        </div>

        <div className="flex justify-between items-center">
          <span className="text-[var(--muted)]">Location:</span>
          <span className="font-medium text-[var(--fg)]">
            {isOutdoor ? "Ground Zone" : `Floor Level ${inspectedSlot.floor}`} · {lot.name}
          </span>
        </div>

      </div>

      {canManualScan && (
        <section className="mt-4 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4">
          <h4 className="text-sm font-bold text-[var(--fg)]">Manual scan (no camera)</h4>
          <p className="mt-1 text-xs leading-5 text-[var(--muted)]">
            Enter the plate of an active session that has not been assigned to a slot. No image will be uploaded.
          </p>
          {!manualSuccess && (
            <form className="mt-3 flex flex-col gap-2 sm:flex-row" onSubmit={submitManualScan}>
              <label className="sr-only" htmlFor="manual-slot-plate">Vehicle license plate</label>
              <input
                id="manual-slot-plate"
                aria-label="Vehicle license plate"
                className="min-w-0 flex-1 rounded-lg border border-[var(--border)] bg-[var(--card)] px-3 py-2 text-sm text-[var(--fg)]"
                autoComplete="off"
                maxLength={50}
                  onChange={(event) => {
                    setManualPlate(event.target.value)
                    setManualError("")
                  }}
                placeholder="Enter license plate"
                required
                value={manualPlate}
              />
              <button
                className="btn-primary shrink-0 text-sm"
                disabled={manualSubmitting || !manualPlate.trim()}
                type="submit"
              >
                {manualSubmitting ? "Submitting…" : "Submit"}
              </button>
            </form>
          )}
        </section>
      )}
      {manualError && <p className="mt-2 text-xs text-red-600" role="alert">{manualError}</p>}
      {manualSuccess && (
        <p className="mt-4 text-xs font-medium text-green-700" role="status">
          Active parking session assigned to slot {formatSlotLabel(inspectedSlot.number)}.
        </p>
      )}

      {(inspectedSlot.demoSession || inspectedSlot.demoImageUrl) && (
        <section className="mt-4">
          <div className="mb-2 flex items-center justify-between">
            <div>
              <span className="text-xs font-bold uppercase tracking-wider text-[var(--primary)]">
                Parking Session
              </span>
              <h4 className="text-sm font-bold text-[var(--fg)]">
                {inspectedSlot.demoSession ? "Session details" : "Check-in image awaiting scan"}
              </h4>
            </div>
            {inspectedSlot.demoSession && (
              <span className="rounded px-2 py-1 text-xs font-bold uppercase text-green-500 bg-green-500/10">
                {formatStatus(inspectedSlot.demoSession.status)}
              </span>
            )}
          </div>
          <div className="grid gap-3 md:grid-cols-2">
            {inspectedSlot.demoSession ? (
              <div className="grid grid-cols-2 gap-x-4 gap-y-3 rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-xs">
                <SessionField label="Session ID" value={inspectedSlot.demoSession.id} mono />
                <SessionField label="Ticket Reference" value={inspectedSlot.demoSession.ticketReference} mono />
                <SessionField label="Original Plate" value={inspectedSlot.demoSession.originalPlate} mono />
                <SessionField label="Normalized Plate" value={inspectedSlot.demoSession.normalizedPlate} mono />
                <SessionField label="Vehicle Type" value={inspectedSlot.demoSession.vehicleType} />
                <SessionField label="Entry Time" value={formatDate(inspectedSlot.demoSession.entryTime)} />
                <SessionField label="Exit Time" value={inspectedSlot.demoSession.exitTime ? formatDate(inspectedSlot.demoSession.exitTime) : "Still inside"} />
                <SessionField label="Parking Slot" value={inspectedSlot.number} mono />
              </div>
            ) : (
              <div className="rounded-xl border border-[var(--border)] bg-[var(--bg)] p-4 text-xs text-[var(--muted)]">
                Plate recognition has not run yet. Scan this slot to confirm the vehicle and mark it occupied.
              </div>
            )}
            <div className="overflow-hidden rounded-xl border border-[var(--border)] bg-[var(--bg)]">
              {inspectedSlot.demoSession?.entryImageUrl || inspectedSlot.demoImageUrl ? (
                <img
                  src={inspectedSlot.demoSession?.entryImageUrl ?? inspectedSlot.demoImageUrl}
                  alt={`Check-in scan for slot ${inspectedSlot.number}`}
                  className="h-full min-h-48 w-full object-cover"
                />
              ) : (
                <div className="flex min-h-48 items-center justify-center p-4 text-xs text-[var(--muted)]">
                  No check-in image saved for this session.
                </div>
              )}
              <p className="border-t border-[var(--border)] px-3 py-2 text-xs text-[var(--muted)]">
                Check-in scan / demo camera image
              </p>
            </div>
          </div>
        </section>
      )}

      <p className="mt-4 rounded-lg border border-[var(--border)] bg-[var(--bg)] p-3 text-xs text-[var(--muted)]">
        Manual scan links an active session to this slot. Physical occupancy and maintenance state remain controlled by their authoritative service.
      </p>
    </Modal>
  )
}

function formatDate(value: string) {
  return new Date(value).toLocaleString()
}

function SessionField({ label, value, mono = false }: {
  label: string
  value: string
  mono?: boolean
}) {
  return (
    <div className="min-w-0">
      <span className="block text-xs text-[var(--muted)]">{label}</span>
      <strong className={`block truncate text-xs text-[var(--fg)] ${mono ? "font-mono" : ""}`}>
        {value}
      </strong>
    </div>
  )
}
