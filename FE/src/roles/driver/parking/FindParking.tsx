import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useEffect, useMemo, useRef, useState } from "react"
import * as maptilersdk from "@maptiler/sdk"
import { animate } from "animejs"
import "@maptiler/sdk/dist/maptiler-sdk.css"
import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { PageHeader } from "../../../components/ui/PageHeader"
import { getDrivingRoute, type DrivingRoute } from "../../../lib/routingApi"
import { ParkingDetailsPanel } from "./ParkingDetailsPanel"
import { useApp } from "../../../context/AppContext"
import { DiscoveryError, discoveryAvailabilityLabel, discoveryPriceLabel, getLastBookedLocation, searchDiscoveryLots, type DiscoveryLotItem, type DiscoveryLotType, type DiscoverySearchParams, type DiscoverySort, type DiscoveryVehicleType } from "../../../lib/driverDiscoveryApi"
import type { BookingEntryIntent } from "../booking/bookingEntry"
import { validCoordinates, type LatLng } from "../../../lib/parkingCoordinates"

type MapState = "loading" | "ready" | "missing-key" | "error"
type MapStyleName = "streets" | "satellite" | "hybrid"
const mapStyleIds: Record<MapStyleName, string> = { streets: "streets-v4", satellite: "satellite-v4", hybrid: "hybrid-v4" }
function mapStyleUrl(style: MapStyleName, apiKey: string, theme: "light" | "dark") {
  const styleId = style === "streets" && theme === "dark" ? "streets-v4-dark" : mapStyleIds[style]
  return `https://api.maptiler.com/maps/${styleId}/style.json?key=${encodeURIComponent(apiKey)}`
}
const lotTypeLabels: Record<DiscoveryLotType, string> = { outdoor: "Outdoor", basement: "Underground", multi_storey: "Indoor (Multi-storey)" }
const defaultCenter = { lat: 10.7769, lng: 106.7009 }
const routeSourceId = "smartparking-driving-route"
const routeLayerId = "smartparking-driving-route-line"
type MapLot = DiscoveryLotItem & LatLng & { id: string }
type SearchOrigin = { point: LatLng; label: string }

export function FindParking({ onBook, onDetailsOpenChange, visible = true, guest = false, bookingBusy = false }: {
  onBook: (intent: BookingEntryIntent) => void
  onDetailsOpenChange?: (open: boolean) => void
  visible?: boolean
  guest?: boolean
  bookingBusy?: boolean
}) {
  const { theme, user } = useApp()
  const [items, setItems] = useState<DiscoveryLotItem[]>([])
  const [resultsKey, setResultsKey] = useState("")
  const [origin, setOrigin] = useState<SearchOrigin | null>(null)
  const [vehicleType, setVehicleType] = useState<DiscoveryVehicleType | "">("")
  const [radiusKm, setRadiusKm] = useState(5)
  const [sort, setSort] = useState<DiscoverySort>("distance")
  const [stay, setStay] = useState({ mode: "current", start: "", end: "", minPrice: "", maxPrice: "" })
  const [keyword, setKeyword] = useState("")
  const [cursor, setCursor] = useState<string | null>(null)
  const [searchLoading, setSearchLoading] = useState(false)
  const [searchError, setSearchError] = useState("")
  const [searched, setSearched] = useState(false)
  const [searchNotice, setSearchNotice] = useState("")
  const searchRequest = useRef<AbortController | null>(null)
  const originRequest = useRef<AbortController | null>(null)
  const pageRequest = useRef<{ key: string; cursor: string } | null>(null)
  const mapElement = useRef<HTMLDivElement>(null)
  const mapFrameRef = useRef<HTMLDivElement>(null)
  const mapMenuRef = useRef<HTMLDivElement>(null)
  const mapStyleRef = useRef<HTMLDivElement>(null)
  const searchPanelRef = useRef<HTMLElement>(null)
  const detailsPanelRef = useRef<HTMLDivElement>(null)
  const mapInstance = useRef<maptilersdk.Map | null>(null)
  const appliedMapStyleRef = useRef("")
  const markersRef = useRef(new Map<string, maptilersdk.Marker>())
  const locationMarkerRef = useRef<maptilersdk.Marker | null>(null)
  const routeRequestRef = useRef<AbortController | null>(null)
  const routeSequenceRef = useRef(0)
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [detailsOpen, setDetailsOpen] = useState(false)
  const [searchCollapsed, setSearchCollapsed] = useState(true)
  const [resultsOpen, setResultsOpen] = useState(false)
  const [filtersOpen, setFiltersOpen] = useState(false)
  const [coordinateError, setCoordinateError] = useState("")
  const [query, setQuery] = useState("")
  const [availableOnly, setAvailableOnly] = useState(false)
  const [lotType, setLotType] = useState<DiscoveryLotType | "all">("all")
  const [location, setLocation] = useState<LatLng | null>(null)
  const [locationAccuracy, setLocationAccuracy] = useState<number | null>(null)
  const [locationError, setLocationError] = useState("")
  const [manualOrigin, setManualOrigin] = useState("")
  const [manualError, setManualError] = useState("")
  const [manualLoading, setManualLoading] = useState(false)
  const [locating, setLocating] = useState(false)
  const [mapState, setMapState] = useState<MapState>("loading")
  const [mapStyle, setMapStyle] = useState<MapStyleName>("streets")
  const [mapMenuOpen, setMapMenuOpen] = useState(false)
  const [mapStyleOpen, setMapStyleOpen] = useState(false)
  const [route, setRoute] = useState<DrivingRoute | null>(null)
  const [routeStatus, setRouteStatus] = useState<"idle" | "locating" | "loading" | "ready" | "error">("idle")
  const [routeError, setRouteError] = useState("")
  useEffect(() => {
    if (detailsOpen) {
      setMapMenuOpen(false)
      setMapStyleOpen(false)
    }
  }, [detailsOpen])
  useEffect(() => {
    if (searchCollapsed || !searchPanelRef.current || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return
    const entrance = animate(searchPanelRef.current, { opacity: [0, 1], y: [-8, 0], duration: 220, ease: "outCubic" })
    return () => { entrance.cancel() }
  }, [searchCollapsed])
  const starts = new Date(stay.start).getTime()
  const ends = new Date(stay.end).getTime()
  const interval = stay.mode === "interval" && Number.isFinite(starts) && Number.isFinite(ends) &&
    starts < ends && ends - starts <= 86_400_000
    ? { startAt: new Date(starts).toISOString(), endAt: new Date(ends).toISOString() }
    : null
  const minPrice = stay.minPrice === "" ? undefined : Number(stay.minPrice)
  const maxPrice = stay.maxPrice === "" ? undefined : Number(stay.maxPrice)
  const validPrice = (minPrice === undefined || Number.isSafeInteger(minPrice)) &&
    (maxPrice === undefined || Number.isSafeInteger(maxPrice)) &&
    (minPrice === undefined || maxPrice === undefined || minPrice <= maxPrice)
  const params: DiscoverySearchParams | null = origin && vehicleType && (stay.mode === "current" || (interval && validPrice)) ? {
    lat: origin.point.lat, lon: origin.point.lng, vehicleType, radiusKm, availableOnly, keyword, sort,
    lotType: lotType === "all" ? undefined : lotType,
    ...(interval ? { ...interval, timeZone: "Asia/Ho_Chi_Minh", minTotalVnd: minPrice, maxTotalVnd: maxPrice } : {}),
  } : null
  const paramsKey = params ? JSON.stringify(params) : ""
  const lots = useMemo<MapLot[]>(() => resultsKey === paramsKey
    ? items.map(item => ({ ...item, id: item.siteId, lat: item.latitude, lng: item.longitude })) : [], [items, resultsKey, paramsKey])
  const validLots = useMemo(() => lots.filter(validCoordinates), [lots])
  const selected = lots.find(lot => lot.id === selectedId)

  async function loadPage(request: DiscoverySearchParams, continuation: string | null, controller: AbortController) {
    setSearchLoading(true)
    setSearchError("")
    if (!continuation) {
      setItems([])
      setCursor(null)
      pageRequest.current = null
      setSearchNotice("")
    }
    try {
      let page
      try {
        page = await searchDiscoveryLots({ ...request, cursor: continuation ?? undefined }, controller.signal)
      } catch (error) {
        if (!continuation || controller.signal.aborted || !(error instanceof DiscoveryError) ||
          !["SEARCH_CHANGED", "CURSOR_EXPIRED", "INVALID_CURSOR"].includes(error.code)) throw error
        setItems([])
        setCursor(null)
        pageRequest.current = null
        setSearchNotice("Results changed. Showing the first page again.")
        page = await searchDiscoveryLots(request, controller.signal)
        continuation = null
      }
      if (controller.signal.aborted) return
      setResultsKey(JSON.stringify(request))
      setItems(prior => continuation
        ? [...prior, ...page.items.filter(item => !prior.some(existing => existing.siteId === item.siteId))]
        : page.items)
      setCursor(page.nextCursor)
      pageRequest.current = page.nextCursor ? { key: JSON.stringify(request), cursor: page.nextCursor } : null
      setSearched(true)
    } catch (error) {
      if (controller.signal.aborted) return
      const code = error instanceof DiscoveryError ? error.code : ""
      setSearchError(code === "RATE_LIMITED" ? "Too many searches. Try again in a moment."
        : code === "VALIDATION_FAILED" ? "Check the dates and search filters."
          : code === "DEPENDENCY_TIMEOUT" ? "Parking search timed out. Try again."
            : "Unable to load parking information. Try again.")
    } finally {
      if (!controller.signal.aborted) setSearchLoading(false)
    }
  }

  const [searchVersion, setSearchVersion] = useState(0)
  useEffect(() => {
    if (!visible || !paramsKey) {
      setSearchLoading(false)
      if (!paramsKey) { setItems([]); setCursor(null); setSearched(false); setSearchError(""); setSearchNotice(""); pageRequest.current = null }
      return
    }
    const controller = new AbortController()
    searchRequest.current = controller
    const next: DiscoverySearchParams = JSON.parse(paramsKey)
    const frame = requestAnimationFrame(() => { void loadPage(next, null, controller) })
    return () => {
      cancelAnimationFrame(frame)
      controller.abort()
      if (searchRequest.current !== controller) searchRequest.current?.abort()
    }
  }, [paramsKey, visible, searchVersion])

  useEffect(() => {
    const timer = window.setTimeout(() => setKeyword(query.trim()), 350)
    return () => window.clearTimeout(timer)
  }, [query])

  function loadMore() {
    if (!params || !cursor || searchLoading || pageRequest.current?.key !== paramsKey ||
      pageRequest.current.cursor !== cursor || query.trim() !== keyword) return
    searchRequest.current?.abort()
    const controller = new AbortController()
    searchRequest.current = controller
    void loadPage(params, cursor, controller)
  }

  function cameraPadding() {
    const mobile = window.matchMedia("(max-width: 900px)").matches
    const searchRect = searchPanelRef.current?.getBoundingClientRect()
    const detailsRect = detailsPanelRef.current?.getBoundingClientRect()
    return mobile
      ? { top: searchCollapsed ? 116 : (searchRect?.height ?? 0) + 32, right: 102, bottom: detailsOpen ? (detailsRect?.height ?? 0) + 32 : 108, left: 102 }
      : { top: 128, right: detailsOpen ? (detailsRect?.width ?? 0) + 48 : 112, bottom: 122, left: searchCollapsed ? 112 : (searchRect?.width ?? 0) + 48 }
  }

  useEffect(() => { onDetailsOpenChange?.(detailsOpen) }, [onDetailsOpenChange, detailsOpen])
  useEffect(() => {
    if (!mapMenuOpen) return
    const dismiss = (event: PointerEvent) => {
      if (!mapMenuRef.current?.contains(event.target as Node)) setMapMenuOpen(false)
    }
    const escape = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setMapMenuOpen(false)
        mapMenuRef.current?.querySelector<HTMLButtonElement>(".find-parking-map-menu-trigger")?.focus()
      }
    }
    document.addEventListener("pointerdown", dismiss)
    document.addEventListener("keydown", escape)
    return () => { document.removeEventListener("pointerdown", dismiss); document.removeEventListener("keydown", escape) }
  }, [mapMenuOpen])
  useEffect(() => {
    if (!mapStyleOpen) return
    const dismiss = (event: PointerEvent) => {
      if (!mapStyleRef.current?.contains(event.target as Node)) setMapStyleOpen(false)
    }
    const escape = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        setMapStyleOpen(false)
        mapStyleRef.current?.querySelector<HTMLButtonElement>(".find-parking-map-style-trigger")?.focus()
      }
    }
    document.addEventListener("pointerdown", dismiss)
    document.addEventListener("keydown", escape)
    return () => { document.removeEventListener("pointerdown", dismiss); document.removeEventListener("keydown", escape) }
  }, [mapStyleOpen])
  useEffect(() => {
    if (selectedId && !selected && searched && resultsKey === paramsKey && !searchLoading && !searchError) {
      closeDirections()
      setSelectedId(null)
      setDetailsOpen(false)
    }
  }, [selectedId, selected, searched, resultsKey, paramsKey, searchLoading, searchError])
  useEffect(() => () => {
    routeSequenceRef.current += 1
    routeRequestRef.current?.abort()
    originRequest.current?.abort()
    searchRequest.current?.abort()
  }, [])
  useEffect(() => {
    if (!visible) return
    const frame = requestAnimationFrame(() => mapInstance.current?.resize())
    const timer = window.setTimeout(() => mapInstance.current?.resize(), 260)
    return () => { cancelAnimationFrame(frame); window.clearTimeout(timer) }
  }, [visible, searchCollapsed, detailsOpen])
  useEffect(() => {
    const apiKey = import.meta.env.VITE_MAPTILER_API_KEY
    if (!apiKey) { setMapState("missing-key"); return }
    const container = mapElement.current
    if (!container) return
    let cancelled = false
    // StrictMode cancels its probe before a map starts downloading style assets.
    const initializeFrame = requestAnimationFrame(() => {
    try {
      maptilersdk.config.apiKey = apiKey
      const initialStyle = mapStyleUrl("streets", apiKey, theme)
      appliedMapStyleRef.current = initialStyle
      const map = new maptilersdk.Map({
        container, style: initialStyle,
        center: [defaultCenter.lng, defaultCenter.lat], zoom: 12,
        navigationControl: false, geolocateControl: false, fullscreenControl: false,
      })
      mapInstance.current = map
      map.on("load", () => {
        if (cancelled) return
        setMapState("ready")
      })
      map.on("error", () => { if (!cancelled && !map.loaded()) setMapState("error") })
    } catch { if (!cancelled) setMapState("error") }
    })
    return () => {
      cancelled = true
      cancelAnimationFrame(initializeFrame)
      markersRef.current.forEach((marker) => marker.remove())
      markersRef.current.clear()
      locationMarkerRef.current?.remove()
      locationMarkerRef.current = null
      mapInstance.current?.remove()
      mapInstance.current = null
      routeRequestRef.current?.abort()
    }
  }, [])
  useEffect(() => {
    const map = mapInstance.current
    const apiKey = import.meta.env.VITE_MAPTILER_API_KEY
    if (!map || !apiKey || mapState !== "ready") return
    const nextStyle = mapStyleUrl(mapStyle, apiKey, theme)
    if (appliedMapStyleRef.current === nextStyle) return
    appliedMapStyleRef.current = nextStyle
    map.setStyle(nextStyle)
  }, [mapStyle, mapState, theme])
  useEffect(() => {
    if (mapState !== "ready" || !mapInstance.current) return
    const map = mapInstance.current
    markersRef.current.forEach((marker) => marker.remove())
    markersRef.current.clear()
    validLots.forEach((lot) => {
      const element = document.createElement("div")
      element.className = "parking-map-marker"
      const button = document.createElement("button")
      button.type = "button"
      button.className = "parking-map-label"
      button.setAttribute("aria-describedby", `parking-hover-${lot.id.replace(/[^a-zA-Z0-9_-]/g, "-")}`)
      const count = document.createElement("span")
      count.className = "parking-map-label-count"
      const copy = document.createElement("span")
      copy.className = "parking-map-label-copy"
      const name = document.createElement("strong")
      name.textContent = lot.name
      const available = document.createElement("span")
      available.className = "parking-map-label-meta"
      copy.append(name, available)
      button.append(count, copy)
      const hover = document.createElement("div")
      hover.className = "parking-map-hover"
      hover.id = `parking-hover-${lot.id.replace(/[^a-zA-Z0-9_-]/g, "-")}`
      const hoverName = document.createElement("strong")
      hoverName.textContent = lot.name
      const hoverAddress = document.createElement("span")
      hoverAddress.textContent = lot.address
      const hoverStatus = document.createElement("span")
      hoverStatus.className = "parking-map-hover-status"
      hover.append(hoverName, hoverAddress, hoverStatus)
      element.append(button, hover)
      button.addEventListener("click", () => selectLot(lot))
      const positionHover = () => {
        const frame = map.getContainer().getBoundingClientRect()
        const marker = button.getBoundingClientRect()
        element.classList.toggle("hover-below", marker.top - frame.top < 185)
        element.classList.toggle("hover-align-right", marker.left - frame.left > frame.width - 270)
      }
      element.addEventListener("mouseenter", positionHover)
      button.addEventListener("focus", positionHover)
      // Keep the marker's tip on its geographic point at every zoom level.
      const marker = new maptilersdk.Marker({ element, anchor: "bottom", offset: [0, 0] })
        .setLngLat([lot.lng, lot.lat])
        .addTo(map)
      markersRef.current.set(lot.id, marker)
    })
    return () => {
      markersRef.current.forEach((marker) => marker.remove())
      markersRef.current.clear()
    }
  }, [mapState, validLots])
  useEffect(() => {
    for (const lot of lots) {
      const element = markersRef.current.get(lot.id)?.getElement()
      const button = element?.querySelector(".parking-map-label")
      if (!element || !button) continue
      const label = discoveryAvailabilityLabel(lot)
      const available = lot.fieldStatus.availability.freshness === "stale" ? null : lot.availability.availableCount
      const level = available === null ? "unknown" : available > 0 ? "open" : "full"
      const count = button.querySelector(".parking-map-label-count")
      const meta = button.querySelector(".parking-map-label-meta")
      const hover = element.querySelector(".parking-map-hover-status")
      element.className = `parking-map-marker is-${level}`
      button.className = `parking-map-label is-${level}`
      button.classList.toggle("is-selected-parking-marker", detailsOpen && lot.id === selectedId)
      button.setAttribute("aria-label", lot.name + ", " + label + ". View parking details")
      if (count) count.textContent = available === null ? "?" : String(available)
      if (meta) meta.textContent = label
      if (hover) {
        hover.className = "parking-map-hover-status is-" + level
        hover.textContent = label
      }
    }
  }, [lots, mapState, selectedId, detailsOpen])
  useEffect(() => {
    const element = mapElement.current
    if (!element || !window.ResizeObserver) return
    const observer = new ResizeObserver(() => mapInstance.current?.resize())
    observer.observe(element)
    return () => observer.disconnect()
  }, [])
  useEffect(() => {
    if (!visible || !detailsOpen || !selected || !validCoordinates(selected)) return
    const map = mapInstance.current
    if (!map) return
    const reduced = window.matchMedia("(prefers-reduced-motion: reduce)").matches
    map.flyTo({ center: [selected.lng, selected.lat], zoom: Math.max(map.getZoom(), 15),
      padding: cameraPadding(), duration: reduced ? 0 : 850, essential: false })
  }, [selectedId, selected?.lng, selected?.lat, mapState, searchCollapsed, detailsOpen, visible])
  useEffect(() => {
    locationMarkerRef.current?.remove()
    locationMarkerRef.current = null
    if (!location || mapState !== "ready" || !mapInstance.current) return
    const marker = new maptilersdk.Marker({ color: "#2563eb" }).setLngLat([location.lng, location.lat]).addTo(mapInstance.current)
    marker.getElement().setAttribute("aria-label", "Your current location")
    locationMarkerRef.current = marker
    return () => { marker.remove(); if (locationMarkerRef.current === marker) locationMarkerRef.current = null }
  }, [location, mapState])
  function closeDirections() {
    routeSequenceRef.current += 1
    routeRequestRef.current?.abort()
    routeRequestRef.current = null
    setRoute(null)
    setRouteStatus("idle")
    setRouteError("")
  }
  function startDirections() {
    if (!selected) return
    if (!validCoordinates(selected)) {
      setRouteStatus("error")
      setRouteError("This parking lot has invalid coordinates. Directions are unavailable.")
      return
    }
    routeRequestRef.current?.abort()
    const controller = new AbortController()
    routeRequestRef.current = controller
    const sequence = ++routeSequenceRef.current
    setRoute(null)
    setRouteStatus("locating")
    setRouteError("")
    if (!navigator.geolocation) {
      setRouteStatus("error")
      setRouteError("Location is unavailable in this browser.")
      return
    }
    navigator.geolocation.getCurrentPosition(async ({ coords }) => {
      if (sequence !== routeSequenceRef.current) return
      const current = { lat: coords.latitude, lng: coords.longitude }
      if (!validCoordinates(current)) {
        setRouteStatus("error")
        setRouteError("Your current location could not be determined.")
        return
      }
      setLocation(current)
      setLocationAccuracy(coords.accuracy)
      setRouteStatus("loading")
      let timedOut = false
      const timeout = window.setTimeout(() => { timedOut = true; controller.abort() }, 12000)
      try {
        const nextRoute = await getDrivingRoute(current, selected, controller.signal)
        if (sequence !== routeSequenceRef.current) return
        setRoute(nextRoute)
        setRouteStatus("ready")
      } catch (error) {
        if (sequence !== routeSequenceRef.current) return
        setRouteStatus("error")
        setRouteError(timedOut ? "Directions timed out. Please try again." : error instanceof Error ? error.message : "Directions are unavailable. Please try again.")
      } finally {
        window.clearTimeout(timeout)
      }
    }, (error) => {
      if (sequence !== routeSequenceRef.current) return
      setRouteStatus("error")
      setRouteError(error.code === 1 ? "Allow location access to show driving directions." : "Your current location could not be determined. Please try again.")
    }, { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 })
  }
  useEffect(() => {
    const map = mapInstance.current
    if (!map || mapState !== "ready") return
    const draw = () => {
      if (map.getLayer(routeLayerId)) map.removeLayer(routeLayerId)
      if (map.getSource(routeSourceId)) map.removeSource(routeSourceId)
      if (!route) return
      map.addSource(routeSourceId, { type: "geojson", data: { type: "Feature", properties: {}, geometry: { type: "LineString", coordinates: route.coordinates } } })
      map.addLayer({ id: routeLayerId, type: "line", source: routeSourceId, layout: { "line-cap": "round", "line-join": "round" }, paint: { "line-color": "#2563eb", "line-width": 6, "line-opacity": 0.9 } })
      const bounds = new maptilersdk.LngLatBounds()
      route.coordinates.forEach((point) => bounds.extend(point))
      if (!bounds.isEmpty() && visible) map.fitBounds(bounds, { padding: cameraPadding(), maxZoom: 16, duration: window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : 700 })
    }
    if (map.isStyleLoaded()) draw()
    map.on("style.load", draw)
    return () => { map.off("style.load", draw) }
  }, [route, mapState, mapStyle, searchCollapsed, detailsOpen, visible])
  function applyOrigin(point: LatLng, label: string, zoom = 14) {
    setOrigin({ point, label })
    mapInstance.current?.flyTo({ center: [point.lng, point.lat], zoom, duration: 0 })
  }

  function findMyLocation(allowHistory = false) {
    originRequest.current?.abort()
    const controller = new AbortController()
    originRequest.current = controller
    setManualLoading(false)
    setLocating(true)
    setLocationError("")
    const fallback = async (message: string) => {
      if (controller.signal.aborted) return
      setLocationError(message)
      if (allowHistory && !guest && user?.role === "driver") {
        try {
          const last = await getLastBookedLocation(controller.signal)
          if (controller.signal.aborted) return
          if (last && validCoordinates({ lat: last.latitude, lng: last.longitude })) {
            applyOrigin({ lat: last.latitude, lng: last.longitude }, "Previous booking location")
            setLocationError("")
          }
        } catch {
          if (!controller.signal.aborted) setLocationError("Could not load your previous booking location. Choose an address or map area.")
        }
      }
      if (!controller.signal.aborted) setLocating(false)
    }
    if (!navigator.geolocation) { void fallback("Location is unavailable in this browser. Choose an address or map area."); return }
    navigator.geolocation.getCurrentPosition(({ coords }) => {
      if (controller.signal.aborted) return
      const point = { lat: coords.latitude, lng: coords.longitude }
      if (!validCoordinates(point) || !Number.isFinite(coords.accuracy) || coords.accuracy > 5000) {
        void fallback("Device location is too approximate. Choose an address or map area.")
        return
      }
      setLocation(point)
      setLocationAccuracy(coords.accuracy)
      setLocating(false)
      applyOrigin(point, "Your location")
    }, error => {
      void fallback(error.code === 1 ? "Location permission was denied. Choose an address or map area."
        : error.code === 3 ? "Finding your location timed out. Choose an address or map area."
          : "Your device location is unavailable. Choose an address or map area.")
    }, { enableHighAccuracy: true, timeout: 7000, maximumAge: 30_000 })
  }

  useEffect(() => {
    const frame = requestAnimationFrame(() => findMyLocation(true))
    return () => { cancelAnimationFrame(frame); originRequest.current?.abort() }
  }, [guest, user?.id])

  function searchThisArea() {
    originRequest.current?.abort()
    setLocating(false)
    setManualLoading(false)
    setManualError("")
    setLocationError("")
    const center = mapInstance.current?.getCenter()
    const point = center ? { lat: center.lat, lng: center.lng } : origin?.point ?? defaultCenter
    if (!validCoordinates(point)) return
    setOrigin({ point, label: "Selected map area" })
    setSearchVersion(value => value + 1)
    setResultsOpen(true)
  }

  async function searchByManualOrigin() {
    const address = manualOrigin.trim()
    const apiKey = import.meta.env.VITE_MAPTILER_API_KEY
    if (!address || !apiKey) { setManualError("Enter an address with MapTiler configured, or search the map area."); return }
    originRequest.current?.abort()
    const controller = new AbortController()
    originRequest.current = controller
    setLocating(false)
    setManualLoading(true)
    setManualError("")
    setLocationError("")
    try {
      const response = await fetch("https://api.maptiler.com/geocoding/" + encodeURIComponent(address) + ".json?key=" + encodeURIComponent(apiKey) + "&limit=1", {
        signal: AbortSignal.any([controller.signal, AbortSignal.timeout(10_000)]),
      })
      if (!response.ok) throw new Error("Geocoding failed")
      const body = await response.json() as { features?: Array<{ center?: [number, number] }> }
      const center = body.features?.[0]?.center
      if (controller.signal.aborted) return
      if (!center || !validCoordinates({ lat: center[1], lng: center[0] })) {
        setManualError("No matching address was found. Try a nearby landmark.")
        return
      }
      applyOrigin({ lat: center[1], lng: center[0] }, address)
      setResultsOpen(true)
    } catch {
      if (!controller.signal.aborted) setManualError("Address search is unavailable. Try again or select a map area.")
    } finally {
      if (!controller.signal.aborted) setManualLoading(false)
    }
  }
  function changeMapStyle(style: MapStyleName) {
    setMapStyle(style)
  }
  function useMapControl(action: "zoom-in" | "zoom-out" | "reset" | "location" | "fullscreen") {
    mapMenuRef.current?.querySelector<HTMLButtonElement>(".find-parking-map-menu-trigger")?.focus()
    setMapMenuOpen(false)
    const map = mapInstance.current
    const duration = window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : 300
    if (action === "zoom-in") map?.zoomIn({ duration })
    if (action === "zoom-out") map?.zoomOut({ duration })
    if (action === "reset") map?.easeTo({ bearing: 0, pitch: 0, duration })
    if (action === "location") findMyLocation()
    if (action === "fullscreen") {
      if (document.fullscreenElement) void document.exitFullscreen()
      else void mapFrameRef.current?.requestFullscreen()
      window.setTimeout(() => map?.resize(), 200)
    }
  }
  function selectLot(lot: MapLot) {
    closeDirections()
    setSelectedId(lot.id)
    setCoordinateError(validCoordinates(lot) ? "" : "This parking lot has invalid coordinates. The map cannot move to it.")
    setDetailsOpen(true)
    if (window.matchMedia("(max-width: 900px)").matches) collapseSearch()
  }

  function collapseSearch() {
    setSearchCollapsed(true)
    setResultsOpen(false)
  }

  return (
    <section className={`find-parking${searchCollapsed ? " is-search-collapsed" : ""}${detailsOpen ? " has-details" : ""}`} aria-label="Find parking">
      {searchCollapsed && <button type="button" className="find-parking-reopen" onClick={() => { setSearchCollapsed(false); setResultsOpen(false); if (window.matchMedia("(max-width: 900px)").matches) { closeDirections(); setDetailsOpen(false) } }} aria-label="Open parking search"><UntitledIcon name="search" size={18} /><span>Search Parking</span></button>}
      <aside ref={searchPanelRef} className="find-parking-panel" aria-label="Search parking" hidden={searchCollapsed}>
        <div className="find-parking-search">
          <div className="find-parking-search-heading">
            <PageHeader title="Search Parking" variant="compact" />
            <div className="find-parking-search-tools">
              <button type="button" className="find-parking-location" onClick={collapseSearch} aria-label="Collapse parking search" title="Collapse parking search"><span className="find-parking-collapse-icon"><UntitledIcon name="chevron-down" size={18} /></span></button>
            </div>
          </div>
          <div className="find-parking-search-controls" role="group" aria-label="Parking search options">
            <form className="find-parking-location-form" onSubmit={event => { event.preventDefault(); void searchByManualOrigin() }}>
              <input aria-label="Address or landmark" className="input sp-search-input" value={manualOrigin} onChange={event => setManualOrigin(event.target.value)} placeholder="Address or landmark" />
              <button className="find-parking-address-submit" type="submit" disabled={manualLoading || !manualOrigin.trim()}
                aria-label={manualLoading ? "Locating address" : "Locate address"} title="Locate address">
                <UntitledIcon name="map-pin" size={18} />
              </button>
            </form>
            <div className="find-parking-search-selects">
              <RoundedSelect className="min-w-0 w-full" aria-label="Vehicle type" value={vehicleType} onChange={event => setVehicleType(event.target.value as DiscoveryVehicleType)}>
                <option value="" disabled>Vehicle type</option><option value="CAR">Car</option><option value="MOTORCYCLE">Motorcycle</option>
              </RoundedSelect>
              <button type="button" className="find-parking-filter-toggle" aria-expanded={filtersOpen} aria-controls="find-parking-filter-options" onClick={() => setFiltersOpen(open => !open)}>
                <UntitledIcon name="filter" size={16} /><span>Filters · {radiusKm} km</span><UntitledIcon name="chevron-down" size={15} />
              </button>
            </div>
            {filtersOpen && <div id="find-parking-filter-options" className="find-parking-filters" role="group" aria-label="Parking filters">
              <div className="find-parking-filter-field">
                <span>Search radius</span>
                <RoundedSelect aria-label="Search radius" value={radiusKm} onChange={event => setRadiusKm(Number(event.target.value))}>
                  {[5, 10, 20, 50].map(km => <option key={km} value={km}>{km} km</option>)}
                </RoundedSelect>
              </div>
              <div className="find-parking-filter-field">
                <span>Sort by</span>
                <RoundedSelect aria-label="Sort parking" value={sort} onChange={event => setSort(event.target.value as DiscoverySort)}>
                  <option value="distance">Nearest</option><option value="price">Lowest price</option><option value="availability">Most available</option>
                </RoundedSelect>
              </div>
              <div className="find-parking-filter-field col-span-full">
                <span>Parking type</span>
                <RoundedSelect aria-label="Parking type" value={lotType} onChange={event => setLotType(event.target.value as DiscoveryLotType | "all")}>
                  <option value="all">All parking types</option>
                  {Object.entries(lotTypeLabels).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </RoundedSelect>
              </div>
              <div className="find-parking-filter-field col-span-full">
                <span>Availability</span>
                <RoundedSelect aria-label="Availability mode" value={stay.mode} onChange={event => setStay(value => ({ ...value, mode: event.target.value }))}>
                  <option value="current">Current availability</option><option value="interval">Choose a stay</option>
                </RoundedSelect>
              </div>
              {stay.mode === "interval" && <div className="col-span-full grid min-w-0 gap-2">
                <label>Arrival<input type="datetime-local" className="input w-full min-w-0" value={stay.start} onChange={event => setStay(value => ({ ...value, start: event.target.value }))} /></label>
                <label>Departure<input type="datetime-local" className="input w-full min-w-0" value={stay.end} onChange={event => setStay(value => ({ ...value, end: event.target.value }))} /></label>
                <label>Minimum total (VND)<input inputMode="numeric" className="input w-full" value={stay.minPrice} onChange={event => setStay(value => ({ ...value, minPrice: event.target.value.replace(/[^0-9]/g, "") }))} /></label>
                <label>Maximum total (VND)<input inputMode="numeric" className="input w-full" value={stay.maxPrice} onChange={event => setStay(value => ({ ...value, maxPrice: event.target.value.replace(/[^0-9]/g, "") }))} /></label>
              </div>}
              <div className="find-parking-filter-actions col-span-full">
                <label>
                  <input type="checkbox" checked={availableOnly} onChange={event => setAvailableOnly(event.target.checked)} />
                  Available only
                </label>
                <button type="button" className="find-parking-filter-location" onClick={() => findMyLocation()} disabled={locating}>
                  <UntitledIcon name="target" size={16} />{locating ? "Locating…" : "Use my location"}
                </button>
              </div>
            </div>}
            {manualLoading && <p role="status">Locating address…</p>}
            {locating && <p role="status">Finding a search location…</p>}
            {origin && <div className="find-parking-search-scope">
              <span aria-hidden="true"><UntitledIcon name="map-pin" size={17} /></span>
              <span><span>Search center</span><strong>{origin.label}</strong></span>
            </div>}
            {(locationError || manualError) && <p className="find-parking-location-error" role="status">{manualError || locationError}</p>}
            {!vehicleType && <p className="text-sm text-[var(--muted)]">Select a vehicle type to see nearby parking.</p>}
            {stay.mode === "interval" && !interval && <p className="text-sm text-[var(--muted)]">Choose arrival and departure up to 24 hours apart.</p>}
            {stay.mode === "interval" && !validPrice && <p className="text-sm text-[var(--muted)]">Enter a valid minimum and maximum total.</p>}
            {searchError && <p className="find-parking-location-error" role="alert">{searchError} <button type="button" className="underline" onClick={() => setSearchVersion(value => value + 1)}>Retry</button></p>}
            {searchNotice && <p role="status">{searchNotice}</p>}
            <button type="button" className="btn-primary justify-center" onClick={searchThisArea}>Search this area</button>
          </div>
        </div>
        <div className={resultsOpen ? "find-parking-results is-open" : "find-parking-results"}>
          <button type="button" className="find-parking-result-count" aria-expanded={resultsOpen} aria-controls="find-parking-result-list" onClick={() => setResultsOpen(open => !open)}>
            <span>{searchLoading ? "Searching…" : lots.length + (lots.length === 1 ? " parking lot" : " parking lots")}</span>
            <UntitledIcon name="chevron-down" size={16} />
          </button>
          <div id="find-parking-result-list" className="find-parking-result-list" hidden={!resultsOpen}>
            <label className="find-parking-result-search">
              <span aria-hidden="true"><UntitledIcon name="search" size={17} /></span>
              <input aria-label="Search by parking name" className="input sp-search-input" value={query} maxLength={100}
                onChange={event => setQuery(event.target.value)} placeholder="Search by parking name" />
            </label>
            <div className="grid gap-2" aria-live="polite">
              {lots.map(lot => <button key={lot.id} type="button" className={selected?.id === lot.id ? "find-parking-result is-selected" : "find-parking-result"} onClick={() => { selectLot(lot); setResultsOpen(false) }}>
                <span className="find-parking-result-top"><strong>{lot.name}</strong><span>{(lot.distanceMeters / 1000).toFixed(1)} km</span></span>
                <span className="find-parking-address">{lot.address}</span>
                <span className="find-parking-result-bottom">
                  <span><span>Availability</span><strong>{discoveryAvailabilityLabel(lot)}</strong></span>
                  <span><span>Pricing</span><strong>{discoveryPriceLabel(lot)}</strong></span>
                </span>
              </button>)}
              {searched && !searchLoading && !searchError && !lots.length && <p className="find-parking-empty">{availableOnly ? "No confirmed available parking found." : "No parking lots match this search."}</p>}
              {cursor && <button type="button" className="btn-outline" onClick={loadMore} disabled={searchLoading || query.trim() !== keyword}>Load more</button>}
            </div>
          </div>
        </div>
      </aside>
      <div ref={mapFrameRef} className="find-parking-map">
        <div ref={mapElement} className="find-parking-map-canvas" aria-label="MapTiler parking locations" />
        <div className="find-parking-map-toolbar">
          <div ref={mapStyleRef} className="find-parking-map-style">
            <button type="button" className="find-parking-map-style-trigger" aria-label={`Map type: ${mapStyle === "streets" ? "Street" : mapStyle === "satellite" ? "Satellite" : "Hybrid"}`} aria-haspopup="menu" aria-expanded={mapStyleOpen} aria-controls="find-parking-map-style-options" disabled={mapState !== "ready"} onClick={() => { setMapMenuOpen(false); setMapStyleOpen((open) => !open) }} onKeyDown={(event) => {
              if (event.key === "ArrowDown" || event.key === "ArrowUp") {
                event.preventDefault()
                const fromStart = event.key === "ArrowDown"
                setMapMenuOpen(false)
                setMapStyleOpen(true)
                requestAnimationFrame(() => {
                  const choices = mapStyleRef.current?.querySelectorAll<HTMLButtonElement>('[role="menuitemradio"]')
                  if (choices?.length) choices[fromStart ? 0 : choices.length - 1]?.focus()
                })
              }
            }}>
              <span className="find-parking-map-style-label">Map</span>
              <span className="find-parking-map-style-value">{mapStyle === "streets" ? "Street" : mapStyle === "satellite" ? "Satellite" : "Hybrid"}</span>
              <UntitledIcon name="chevron-down" size={16} />
            </button>
            <div id="find-parking-map-style-options" className="find-parking-map-style-list" role="menu" aria-label="Map type" data-open={mapStyleOpen} aria-hidden={!mapStyleOpen} inert={!mapStyleOpen} onKeyDown={(event) => {
              if (event.key !== "ArrowDown" && event.key !== "ArrowUp" && event.key !== "Home" && event.key !== "End") return
              event.preventDefault()
              const choices = [...event.currentTarget.querySelectorAll<HTMLButtonElement>('[role="menuitemradio"]')]
              const current = choices.indexOf(document.activeElement as HTMLButtonElement)
              const next = event.key === "Home" ? 0 : event.key === "End" ? choices.length - 1 : (current + (event.key === "ArrowDown" ? 1 : -1) + choices.length) % choices.length
              choices[next]?.focus()
            }}>
              {([ ["streets", "Street"], ["satellite", "Satellite"], ["hybrid", "Hybrid"] ] as const).map(([value, label]) => (
                <button key={value} type="button" role="menuitemradio" aria-checked={mapStyle === value} onClick={() => { changeMapStyle(value); setMapStyleOpen(false); mapStyleRef.current?.querySelector<HTMLButtonElement>(".find-parking-map-style-trigger")?.focus() }}>
                  <span>{label}</span><span className="find-parking-map-style-check" aria-hidden="true">{mapStyle === value ? "✓" : ""}</span>
                </button>
              ))}
            </div>
          </div>
          <div ref={mapMenuRef} className="find-parking-map-menu">
            <button type="button" className="find-parking-map-menu-trigger" aria-label="Map controls" aria-expanded={mapMenuOpen} aria-controls="find-parking-map-controls" onClick={() => { setMapStyleOpen(false); setMapMenuOpen((open) => !open) }}>
              <UntitledIcon name="menu" size={20} />
            </button>
            {mapMenuOpen && <div id="find-parking-map-controls" className="find-parking-map-menu-list" role="group" aria-label="Map controls">
              <button type="button" onClick={() => useMapControl("zoom-in")} disabled={mapState !== "ready"}><UntitledIcon name="plus" size={17} />Zoom in</button>
              <button type="button" onClick={() => useMapControl("zoom-out")} disabled={mapState !== "ready"}><span className="find-parking-minus" aria-hidden="true">−</span>Zoom out</button>
              <button type="button" onClick={() => useMapControl("reset")} disabled={mapState !== "ready"}><UntitledIcon name="target" size={17} />Reset direction</button>
              <button type="button" onClick={() => useMapControl("location")} disabled={mapState !== "ready"}><UntitledIcon name="map-pin" size={17} />My location</button>
              <button type="button" onClick={() => useMapControl("fullscreen")} disabled={mapState !== "ready"}><UntitledIcon name="grid" size={17} />Fullscreen</button>
            </div>}
          </div>
        </div>
        {mapState !== "ready" && <div className="find-parking-map-status" role="status">
          <UntitledIcon name="map" size={24} />
          <strong>{mapState === "missing-key" ? "MapTiler API key required" : mapState === "error" ? "MapTiler is unavailable" : "Loading MapTiler…"}</strong>
          <p>{mapState === "missing-key" ? "Add VITE_MAPTILER_API_KEY to use the map. Parking search remains available." : mapState === "error" ? "Check the map key or connection. Parking search remains available." : "Loading the interactive map."}</p>
        </div>}
        {locating && <span className="find-parking-distance-note" role="status">Finding your location…</span>}
        {!locating && location && <span className="find-parking-distance-note">{locationAccuracy !== null && locationAccuracy > 150 ? `Approximate location (±${locationAccuracy >= 1000 ? `${(locationAccuracy / 1000).toFixed(1)} km` : `${Math.round(locationAccuracy)} m`})` : "Distances from your location"}</span>}
      </div>
      {selected && detailsOpen && <div ref={detailsPanelRef} className="find-parking-details-wrap">
        <ParkingDetailsPanel
          lot={selected}
          guest={guest}
          canBook={vehicleType === "CAR" && selected.supportedVehicleTypes.includes("CAR") &&
            Boolean(paramsKey) && !searchLoading && !bookingBusy && query.trim() === keyword}
          route={route}
          routeStatus={routeStatus}
          routeError={routeError}
          coordinateError={coordinateError}
          onDirection={startDirections}
          onCloseRoute={closeDirections}
          onBook={() => onBook({ siteId: selected.siteId, vehicleType: "CAR", lotType: selected.lotType, ...interval })}
          onClose={() => { closeDirections(); setDetailsOpen(false); setSelectedId(null) }}
        />
      </div>}
    </section>
  )
}
