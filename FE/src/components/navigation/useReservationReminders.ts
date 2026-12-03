import { useCallback, useEffect, useRef, useState } from "react"

import { getSessionGeneration } from "../../lib/authApi"
import { reservationsApi } from "../../lib/reservationsApi"
import { currentReservationReminders, reservationReminderDetails, reservationReminders, type ReservationReminder } from "../../lib/reservationReminders"
import { parkingApi } from "../../lib/parkingApi"
import { showUiToast } from "../../lib/uiToast"

export function useReservationReminders(enabled: boolean) {
  const [reminders, setReminders] = useState<ReservationReminder[]>([])
  const [visible, setVisible] = useState<ReservationReminder[]>([])
  const [read, setRead] = useState<ReadonlySet<string>>(() => new Set())
  const [siteNames, setSiteNames] = useState<Record<string, string>>({})
  const announced = useRef(new Set<string>())
  const siteReads = useRef(new Map<string, Promise<string | null>>())
  const load = useRef<(() => void) | null>(null)
  const refresh = useCallback(() => load.current?.(), [])

  useEffect(() => {
    if (!enabled) return
    const generation = getSessionGeneration()
    let active = true
    let pending = false

    async function fetchBookings() {
      if (pending || generation !== getSessionGeneration()) return
      pending = true
      try {
        const items = await reservationsApi.list()
        if (active && generation === getSessionGeneration()) setReminders(reservationReminders(items))
      } catch {
        if (active && generation === getSessionGeneration()) setReminders([])
      } finally {
        pending = false
      }
    }

    load.current = () => { void fetchBookings() }
    refresh()
    const restore = () => {
      if (document.visibilityState === "visible") refresh()
    }
    document.addEventListener("visibilitychange", restore)
    return () => {
      active = false
      load.current = null
      document.removeEventListener("visibilitychange", restore)
    }
  }, [enabled, refresh])

  useEffect(() => {
    if (!enabled) return
    const generation = getSessionGeneration()
    let timer: number | undefined
    function update() {
      if (generation !== getSessionGeneration()) return
      const now = Date.now()
      const state = currentReservationReminders(reminders, now)
      setVisible(state.visible)
      if (Number.isFinite(state.nextChange)) {
        timer = window.setTimeout(update, Math.min(state.nextChange - now, 2_147_483_647))
      }
    }
    update()
    return () => window.clearTimeout(timer)
  }, [enabled, reminders])

  useEffect(() => {
    if (!enabled || document.visibilityState !== "visible") return
    const generation = getSessionGeneration()
    let active = true
    const due = visible.filter((item) => !announced.current.has(item.id))
      .sort((a, b) => Number(a.kind === "end") - Number(b.kind === "end") || a.until - b.until)
    const locations = due.map(async (item) => {
      let site = siteReads.current.get(item.siteId)
      // Older booking responses omit the name. Resolve only sites with a due reminder.
      if (!site && item.siteId && !item.siteName) {
        site = parkingApi.operationalLayout(item.siteId).then(
          (layout) => layout.siteId === item.siteId ? layout.siteName : null,
        ).catch(() => null)
        siteReads.current.set(item.siteId, site)
      }
      return { item, name: await site }
    })
    void Promise.all(locations).then((results) => {
      if (!active || generation !== getSessionGeneration() || document.visibilityState !== "visible") return
      for (const { item, name } of results) {
        if (Date.now() >= item.until || announced.current.has(item.id)) continue
        announced.current.add(item.id)
        if (name) setSiteNames((previous) => ({ ...previous, [item.siteId]: name }))
        const { time, location } = reservationReminderDetails(item, name)
        showUiToast(item.title, `${time} · ${location}`, "info", generation)
      }
    })
    return () => { active = false }
  }, [enabled, visible])

  function markRead(ids: string[]) {
    setRead((previous) => new Set([...previous, ...ids]))
  }

  return { visible, read, markRead, refresh, siteNames }
}
