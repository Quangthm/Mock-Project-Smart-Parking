import { useCallback, useEffect, useRef, useState, type FormEvent } from "react"

import { useApp } from "../../../context/AppContext"

import { driverData as store } from "../data/data"
import { showUiToast } from "../../../lib/uiToast"
import { authApi, getSessionGeneration } from "../../../lib/authApi"
import { resolveBookingSite, validBookingTimes, type BookingEntryIntent, type BookingSite, type GuestBookingIntent } from "../booking/bookingEntry"

import { FindParking } from "../parking/FindParking"

import { BookingFlow } from "../booking/BookingFlow"

import { ActiveBookings } from "../booking/ActiveBookings"

import { Subscriptions } from "../subcriptions/Subscriptions"

import { BookingHistory } from "../history/BookingHistory"

import { DriverSupport } from "../support/DriverSupport"

import { PaymentHistory } from "../payments/PaymentHistory"

import { DashboardSidebar } from "../../../components/layout/DashboardSidebar"

import { UntitledIcon } from "../../../components/icon/UntitledIcon"
import { DriverChatbot } from "../../../components/chat/DriverChatbot"

type Tab = "home" | "subscriptions" | "support" | "payments"

import { VehicleManager } from "./VehicleManager"

import { AccountSecurityPanel } from "../../../components/forms/AccountSecurityPanel"

type HomePanel = "find" | "bookings" | "history"

type ProfileSection = "account" | "security" | "vehicles"

export function DriverDashboard({ pendingQuestion, onUseQuestion, guestBooking, onUseGuestBooking }: {
  pendingQuestion?: string
  onUseQuestion?: () => void
  guestBooking?: GuestBookingIntent
  onUseGuestBooking?: () => void
} = {}) {
  const { user, setUser } = useApp()

  const [tab, setTab] = useState<Tab>("home")

  const [homePanel, setHomePanel] = useState<HomePanel>("find")

  const [bookingLot, setBookingLot] = useState<BookingSite | null>(null)
  const [bookingIntent, setBookingIntent] = useState<BookingEntryIntent>()
  const [bookingEntryBusy, setBookingEntryBusy] = useState(false)
  const bookingRead = useRef(0)
  const [parkingDetailsOpen, setParkingDetailsOpen] = useState(false)
  const findingParking = tab === "home" && homePanel === "find" && !bookingLot

  const [profileSection, setProfileSection] = useState<ProfileSection | null>(
    null,
  )

  const [accountForm, setAccountForm] = useState({ name: "", phone: "" })

  const [profileMessage, setProfileMessage] = useState("")
  const [accountSaving, setAccountSaving] = useState(false)
  const [securityDismissBlocked, setSecurityDismissBlocked] = useState(false)

  useEffect(() => {
    setBookingEntryBusy(false)
    return () => { bookingRead.current++ }
  }, [user?.id, tab, homePanel])

  const openBooking = useCallback(async (intent: BookingEntryIntent) => {
    if (user?.role !== "driver") return
    const requestId = ++bookingRead.current
    const generation = getSessionGeneration()
    const current = () => requestId === bookingRead.current && generation === getSessionGeneration()
    setBookingEntryBusy(true)
    try {
      const site = await resolveBookingSite(intent)
      if (!current()) return
      if ("expiresAt" in intent && typeof intent.expiresAt === "number" && intent.expiresAt <= Date.now()) {
        showUiToast("Booking selection expired", "Choose the parking site again to continue.", "error")
        return
      }
      const times = validBookingTimes(intent.startAt, intent.endAt)
      if (!times && (intent.startAt || intent.endAt)) {
        showUiToast("Review parking time", "Choose a new arrival and departure in the booking form.")
      }
      setBookingIntent({ siteId: intent.siteId, vehicleType: "CAR", lotType: intent.lotType, vehicleId: intent.vehicleId, ...times })
      setBookingLot(site)
      setTab("home")
      setHomePanel("find")
    } catch {
      if (current()) {
        setTab("home")
        setHomePanel("find")
        showUiToast("Could not open booking", "The site's registered car spaces could not be loaded. Choose a site again in Search Parking.", "error")
      }
    } finally {
      if (current()) setBookingEntryBusy(false)
    }
  }, [user?.id, user?.role])

  useEffect(() => {
    if (!guestBooking || user?.role !== "driver") return
    const frame = requestAnimationFrame(() => {
      onUseGuestBooking?.()
      if (guestBooking.expiresAt > Date.now()) void openBooking(guestBooking)
      else showUiToast("Booking selection expired", "Choose the parking site again to continue.", "error")
    })
    return () => cancelAnimationFrame(frame)
  }, [guestBooking, user?.role, onUseGuestBooking, openBooking])

  useEffect(() => {
    const onNavigate = (event: Event) => {
      const id = (event as CustomEvent<string>).detail

      if (id === "find" || id === "bookings" || id === "history") {
        setTab("home")
        setHomePanel(id)
        setBookingLot(null)
      }

      if (id === "subscriptions" || id === "support" || id === "payments") {
        setTab(id)
        setBookingLot(null)
      }
    }

    const onProfile = (event: Event) =>
      openProfileSection((event as CustomEvent<ProfileSection>).detail)

    window.addEventListener("sp:dashboard-nav", onNavigate)

    window.addEventListener("sp:driver-profile", onProfile)

    return () => {
      window.removeEventListener("sp:dashboard-nav", onNavigate)
      window.removeEventListener("sp:driver-profile", onProfile)
    }
  })

  function openProfileSection(section: ProfileSection) {
    if (securityDismissBlocked) return
    setProfileSection(section)

    setProfileMessage("")

    if (section === "account") {
      setAccountForm({ name: user?.name ?? "", phone: user?.phone ?? "" })
    }
  }

  async function saveAccount(e: FormEvent<HTMLFormElement>) {
    e.preventDefault()

    if (!user || accountSaving) return

    const name = accountForm.name.trim()

    if (!name) {
      setProfileMessage("Please enter your name.")

      return
    }

    setAccountSaving(true)
    setProfileMessage("")
    try {
      const confirmedName = name === user.name ? name : (await authApi.updateOwnProfile(name)).fullName
      const updatedUser = { ...user, name: confirmedName, phone: accountForm.phone.trim() || undefined }
      store.saveUser(updatedUser)
      setUser(updatedUser)
      setProfileMessage("Name saved to your account. Phone number is stored on this device.")
      showUiToast("Profile saved", "Your display name has been updated.")
    } catch (error) {
      setProfileMessage(error instanceof Error ? error.message : "Unable to save your profile. Please try again.")
    } finally {
      setAccountSaving(false)
    }
  }

  const navGroups = [
    {
      items: [
        {
          id: "find",
          label: "Dashboard",
          icon: "⌂",
          active: tab === "home" && homePanel === "find",
          onClick: () => {
            setTab("home")
            setHomePanel("find")
            setBookingLot(null)
          },
        },
      ],
    },

    {
      label: "Booking",
      items: [
        {
          id: "bookings",
          label: "Current booking",
          icon: "▤",
          active: tab === "home" && homePanel === "bookings",
          onClick: () => {
            setTab("home")
            setHomePanel("bookings")
            setBookingLot(null)
          },
        },

        {
          id: "history",
          label: "Booking history",
          icon: "◷",
          active: tab === "home" && homePanel === "history",
          onClick: () => {
            setTab("home")
            setHomePanel("history")
            setBookingLot(null)
          },
        },

        {
          id: "payments",
          label: "Payment history",
          icon: "banknote",
          active: tab === "payments",
          onClick: () => {
            setTab("payments")
            setBookingLot(null)
          },
        },

        {
          id: "subscriptions",
          label: "Passes",
          icon: "▣",
          active: tab === "subscriptions",
          onClick: () => {
            setTab("subscriptions")
            setBookingLot(null)
          },
        },
      ],
    },

    {
      label: "Help",
      items: [
        {
          id: "support",
          label: "Support",
          icon: "?",
          active: tab === "support",
          onClick: () => {
            setTab("support")
            setBookingLot(null)
          },
        },
      ],
    },
  ]

  return (
    <DashboardSidebar groups={navGroups}>
      <main className={`min-w-0 overflow-y-auto ${findingParking ? "driver-map-main" : "p-4 sm:p-7"}`}>
        {profileSection && (
          <div
            role="presentation"
            onMouseDown={(e) => {
              if (e.target === e.currentTarget && !securityDismissBlocked) setProfileSection(null)
            }}
            style={{
              position: "fixed",

              inset: 0,

              zIndex: 1000,

              display: "flex",

              alignItems: "center",

              justifyContent: "center",

              padding: "1rem",

              background: "rgba(2, 6, 23, 0.62)",

              backdropFilter: "blur(4px)",
            }}
          >
            <section
              role="dialog"
              aria-modal="true"
              aria-labelledby="driver-profile-title"
              style={{
                width: "100%",

                maxWidth: profileSection === "vehicles" ? 1120 : 480,

                maxHeight: profileSection === "vehicles" ? "min(calc(100dvh - 2rem), 920px)" : "min(90vh, 760px)",

                display: profileSection === "vehicles" ? "flex" : undefined,
                flexDirection: profileSection === "vehicles" ? "column" : undefined,
                overflowY: profileSection === "vehicles" ? "hidden" : "auto",

                border: "1px solid var(--border)",

                borderRadius: "1.125rem",

                background: "var(--bg)",

                color: "var(--fg)",

                boxShadow: "0 24px 70px rgba(2, 6, 23, 0.35)",
              }}
            >
              <div
                className={profileSection === "vehicles" ? "shrink-0 px-4 pt-4 pb-4 sm:px-6 sm:pt-6" : undefined}
                style={{
                  display: "flex",
                  alignItems: "flex-start",
                  justifyContent: "space-between",
                  gap: "1rem",
                  padding: profileSection === "vehicles" ? undefined : "1.5rem 1.5rem 1rem",
                }}
              >
                <div>
                  <div
                    style={{
                      color: "var(--primary)",
                      fontSize: "0.72rem",
                      fontWeight: 700,
                      letterSpacing: "0.08em",
                      textTransform: "uppercase",
                    }}
                  >
                    Driver profile
                  </div>
                  <h2
                    id="driver-profile-title"
                    style={{
                      margin: "0.35rem 0 0",
                      fontFamily: "Be Vietnam Pro",
                      fontSize: "1.35rem",
                      fontWeight: 700,
                    }}
                  >
                    {profileSection === "account"
                      ? "My Account Settings"
                      : profileSection === "security"
                        ? "Security Settings"
                        : "My Vehicles"}
                  </h2>
                  {profileSection === "vehicles" && (
                    <p className="mt-1 text-sm text-[var(--muted)]">Manage the vehicles you use to park.</p>
                  )}
                </div>
                <button
                  type="button"
                  aria-label="Close profile window"
                  disabled={securityDismissBlocked}
                  onClick={() => { if (!securityDismissBlocked) setProfileSection(null) }}
                  style={{
                    width: 44,
                    height: 44,
                    border: "1px solid var(--border)",
                    borderRadius: "50%",
                    background: "var(--card)",
                    color: "var(--fg)",
                    cursor: "pointer",
                    display: "flex",
                    alignItems: "center",
                    justifyContent: "center",
                  }}
                >
                  <UntitledIcon name="x" size={18} />
                </button>
              </div>

              {profileSection === "account" && (
                <form
                  onSubmit={saveAccount}
                  style={{
                    display: "grid",
                    gap: "1rem",
                    padding: "0 1.5rem 1.5rem",
                  }}
                >
                  <p
                    style={{
                      margin: 0,
                      color: "var(--muted)",
                      fontSize: "0.85rem",
                      lineHeight: 1.5,
                    }}
                  >
                    Keep your contact details up to date for parking and booking
                    notifications.
                  </p>
                  <label
                    style={{
                      display: "grid",
                      gap: "0.4rem",
                      fontSize: "0.82rem",
                      fontWeight: 600,
                    }}
                  >
                    Full name
                    <input
                      className="input"
                      value={accountForm.name}
                      onChange={(e) =>
                        setAccountForm((form) => ({
                          ...form,
                          name: e.target.value,
                        }))
                      }
                      autoComplete="name"
                    />
                  </label>
                  <label
                    style={{
                      display: "grid",
                      gap: "0.4rem",
                      fontSize: "0.82rem",
                      fontWeight: 600,
                    }}
                  >
                    Email address
                    <input
                      className="input"
                      type="email"
                      value={user?.email ?? ""}
                      readOnly
                      aria-describedby="driver-email-note"
                    />
                    <span
                      id="driver-email-note"
                      style={{
                        color: "var(--muted)",
                        fontSize: "0.72rem",
                        fontWeight: 400,
                      }}
                    >
                      Your email is used to sign in and cannot be changed here.
                    </span>
                  </label>
                  <label
                    style={{
                      display: "grid",
                      gap: "0.4rem",
                      fontSize: "0.82rem",
                      fontWeight: 600,
                    }}
                  >
                    Phone number
                    <input
                      className="input"
                      type="tel"
                      value={accountForm.phone}
                      onChange={(e) =>
                        setAccountForm((form) => ({
                          ...form,
                          phone: e.target.value,
                        }))
                      }
                      autoComplete="tel"
                    />
                  </label>
                  {profileMessage && (
                    <p
                      role="status"
                      style={{
                        margin: 0,
                        color: "var(--primary)",
                        fontSize: "0.82rem",
                      }}
                    >
                      {profileMessage}
                    </p>
                  )}
                  <div
                    style={{
                      display: "flex",
                      justifyContent: "flex-end",
                      gap: "0.625rem",
                      marginTop: "0.25rem",
                    }}
                  >
                    <button
                      className="btn-outline"
                      type="button"
                      onClick={() => setProfileSection(null)}
                    >
                      Cancel
                    </button>
                    <button className="btn-primary" type="submit" disabled={accountSaving}>
                      {accountSaving ? "Saving…" : "Save Changes"}
                    </button>
                  </div>
                </form>
              )}

              {profileSection === "security" && (
                <AccountSecurityPanel key={user?.id} onDismissBlockedChange={setSecurityDismissBlocked} />
              )}

              {profileSection === "vehicles" && (
                <div className="min-h-0 overflow-y-auto overscroll-contain px-4 pb-4 sm:px-6 sm:pb-6">
                  <VehicleManager />
                </div>
              )}
            </section>
          </div>
        )}
        {tab === "home" && homePanel === "find" && (
          <div className={bookingLot ? "driver-parking-suspended" : "animate-in"} aria-hidden={!!bookingLot} inert={!!bookingLot}>
            <FindParking
              visible={!bookingLot}
              onDetailsOpenChange={setParkingDetailsOpen}
              onBook={openBooking}
              bookingBusy={bookingEntryBusy}
            />
          </div>
        )}
        {bookingLot ? (
          <BookingFlow
            lot={bookingLot}
            entryIntent={bookingIntent}
            onDone={() => {
              setBookingLot(null)

              setTab("home")

              setHomePanel("find")
            }}
          />
        ) : (
          <>
            {tab === "home" && homePanel !== "find" && (
              <div key={homePanel} className="animate-in">
                {homePanel === "bookings" ? (
                  <section className="driver-bookings-page">
                    <ActiveBookings onResumeReservation={siteId => {
                      const site = store.getLots().find(lot => lot.id === siteId)
                      if (site) { setBookingIntent(undefined); setBookingLot(site) }
                    }} />
                  </section>
                ) : (
                  <section>
                    <BookingHistory />
                  </section>
                )}
              </div>
            )}
            {tab === "payments" && (
              <div className="animate-in">
                <PaymentHistory />
              </div>
            )}
            {tab === "subscriptions" && (
              <div className="animate-in">
                <Subscriptions />
              </div>
            )}
            {tab === "support" && (
              <div className="animate-in">
                <DriverSupport />
              </div>
            )}
          </>
        )}
      </main>
      {user?.role === "driver" && <div hidden={bookingLot !== null || (findingParking && parkingDetailsOpen)}>
        <DriverChatbot allowBookingPreview pendingQuestion={pendingQuestion} onUseQuestion={onUseQuestion}
          onOpenBooking={openBooking} bookingBusy={bookingEntryBusy} />
      </div>}
    </DashboardSidebar>
  )
}
