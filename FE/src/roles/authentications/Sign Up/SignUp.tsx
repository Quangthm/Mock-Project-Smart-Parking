import { rememberIdentityDemo } from "../../../lib/identityDemo"
import { VNeIDSimulation } from "../../../components/ui/VNeIDSimulation"
import { RoundedSelect } from "../../../components/ui/RoundedSelect"
import { useState, useRef } from "react"

import { useApp } from "../../../context/AppContext"
import { PageHeader } from "../../../components/ui/PageHeader"

import { ownerApi } from "../../../lib/ownerApi"

import type { LotType } from "../../../lib/types"

import { BrandLogo, BrandWordmark } from "../../../components/brand/BrandLogo"

import { PasswordVisibilityButton, PasswordVisibilityIcon } from "../../../components/forms/PasswordVisibilityIcon"

import { UntitledIcon } from "../../../components/icon/UntitledIcon"

import { authApi, AuthApiError, type DriverRegistration } from "../../../lib/authApi"
import { TurnstileWidget, type TurnstileWidgetRef } from "../../../components/common/TurnstileWidget"
import { showUiToast } from "../../../lib/uiToast"

import {
  DriverOtpForm,
  pendingDriverKey,
  restoreDriverRegistration,
  type PendingDriverRegistration,
} from "./DriverOtpForm"

import { OwnerVerification } from "./OwnerVerification"
import { OwnerRegistrationRecovery } from "./OwnerRegistrationRecovery"
import { restoreOwnerRegistration, ownerRegistrationStage, ensureOwnerRegistrationStorage, type PendingOwnerRegistration } from "../../../lib/ownerRegistration"

type Tab = "driver" | "business"

function validatePassword(pw: string) {
  const errors: string[] = []

  if (pw.length < 8) errors.push("At least 8 characters")

  if (pw.length > 15) errors.push("Maximum 15 characters")

  if (!/[A-Z]/.test(pw)) errors.push("One uppercase letter")

  if (!/[a-z]/.test(pw)) errors.push("One lowercase letter")

  if (!/[0-9]/.test(pw)) errors.push("One number")

  if (!/[^A-Za-z0-9]/.test(pw)) errors.push("One special character")

  return errors
}

function PasswordStrength({ pw }: { pw: string }) {
  const errs = validatePassword(pw)

  if (!pw) return null

  const ok = 6 - errs.length

  const color = ok <= 2 ? "#ef4444" : ok <= 4 ? "#f59e0b" : "#22c55e"

  const RULES = [
    "At least 8 characters",
    "Maximum 15 characters",
    "One uppercase letter",
    "One lowercase letter",
    "One number",
    "One special character",
  ]

  return (
    <div style={{ marginTop: "0.5rem" }}>
      <div
        style={{
          height: "4px",
          background: "var(--border)",
          borderRadius: "2px",
          overflow: "hidden",
        }}
      >
        <div
          style={{
            height: "100%",
            width: `${(ok / 6) * 100}%`,
            background: color,
            transition: "width 0.3s",
          }}
        />
      </div>
      <div
        style={{
          display: "flex",
          flexWrap: "wrap",
          gap: "0.3rem",
          marginTop: "0.375rem",
        }}
      >
        {RULES.map((r) => {
          const passed = !errs.includes(r)

          return (
            <span
              key={r}
              style={{
                fontSize: "0.72rem",
                color: passed ? "#22c55e" : "var(--muted)",
                display: "flex",
                alignItems: "center",
                gap: "0.2rem",
              }}
            >
              {passed ? (
                <UntitledIcon name="check" size={13} />
              ) : (
                <span aria-hidden="true">○</span>
              )}{" "}
              {r}
            </span>
          )
        })}
      </div>
    </div>
  )
}

// T&C scroll-to-read modal

const PARTNER_TNC = `THỎA THUẬN ĐỐI TÁC SMARTPARKING

Phiên bản: Dự thảo để xem trước trong quá trình đăng ký

1. TỔNG QUAN
Nội dung này mô tả các nguyên tắc hợp tác dự kiến giữa đơn vị vận hành SmartParking và tổ chức/cá nhân đăng ký quản lý bãi đỗ xe ("Đối tác"). Thông tin pháp nhân và các điều khoản thương mại sẽ được hoàn thiện trong hợp đồng chính thức.

2. PHẠM VI HỢP TÁC
• Đối tác đồng ý cung cấp dịch vụ đỗ xe thông qua nền tảng SmartParking.
• SmartParking có quyền hiển thị thông tin bãi đỗ của Đối tác trên ứng dụng và website.
• Đối tác cam kết cung cấp thông tin chính xác về số lượng slot, giá cả, giờ hoạt động và các tiện ích.

3. PHÍ NỀN TẢNG VÀ CHIA SẺ DOANH THU
• Phí nền tảng, tỷ lệ phân chia doanh thu, chu kỳ đối soát và thời hạn thanh toán do hai bên xác nhận trong Phụ lục thương mại.
• Hai bên phối hợp đối chiếu giao dịch hoàn thành, giao dịch hủy, hoàn tiền và các khoản điều chỉnh.

4. NGHĨA VỤ CỦA ĐỐI TÁC
• Duy trì hoạt động bãi đỗ xe theo tiêu chuẩn đã đăng ký.
• Đảm bảo an toàn tài sản cho khách hàng sử dụng dịch vụ.
• Tuân thủ chính sách hoàn tiền của SmartParking.
• Đối tác phải có giấy phép kinh doanh hợp lệ và đáp ứng các quy định pháp luật về hoạt động bãi đỗ xe.
• Không từ chối khách hàng có booking hợp lệ từ nền tảng SmartParking.
• Thông báo trước ít nhất 7 ngày nếu tạm ngừng dịch vụ.

5. NGHĨA VỤ CỦA SMARTPARKING
• Cung cấp các chức năng đặt chỗ và quản lý đã được triển khai, theo phạm vi dịch vụ hai bên xác nhận.
• Cung cấp kênh hỗ trợ kỹ thuật và phối hợp xử lý sự cố theo thỏa thuận.
• Thanh toán đúng hạn theo thỏa thuận.
• Cung cấp dashboard quản lý cho Đối tác.

6. CHẤM DỨT HỢP TÁC
• Mỗi bên có thể chấm dứt hợp tác bằng văn bản thông báo trước 30 ngày.
• SmartParking có quyền chấm dứt ngay lập tức nếu Đối tác vi phạm nghiêm trọng điều khoản này.
• Khi chấm dứt, tất cả booking đang hoạt động sẽ được xử lý hoàn tất trước khi đóng tài khoản.

7. GIỚI HẠN TRÁCH NHIỆM
SmartParking không chịu trách nhiệm về mất mát, hư hỏng tài sản xảy ra trong bãi đỗ xe ngoài phạm vi thỏa thuận bảo hiểm riêng của Đối tác. Đối tác chịu trách nhiệm tuân thủ tất cả quy định pháp luật địa phương liên quan đến hoạt động bãi đỗ xe.

8. LUẬT ÁP DỤNG
Các bên ưu tiên thương lượng khi có tranh chấp. Luật áp dụng và cơ quan giải quyết tranh chấp được xác định trong hợp đồng chính thức phù hợp với quy định hiện hành.

`

function TermsModal({
  onAccept,
  onClose,
}: {
  onAccept: () => void
  onClose: () => void
}) {
  const scrollRef = useRef<HTMLDivElement>(null)

  const [readAll, setReadAll] = useState(false)

  function handleScroll() {
    const el = scrollRef.current

    if (!el) return

    if (el.scrollTop + el.clientHeight >= el.scrollHeight - 10) {
      setReadAll(true)
    }
  }

  return (
    <div
      role="presentation"
      style={{
        position: "fixed",
        inset: 0,
        background: "rgba(0,0,0,0.65)",
        display: "flex",
        alignItems: "center",
        justifyContent: "center",
        zIndex: 9999,
        padding: "1rem",
      }}
    >
      <div
        className="card"
        role="dialog"
        aria-modal="true"
        aria-labelledby="partner-terms-title"
        style={{
          width: "100%",
          maxWidth: "560px",
          display: "flex",
          flexDirection: "column",
          maxHeight: "90dvh",
        }}
      >
        <div
          style={{
            display: "flex",
            justifyContent: "space-between",
            alignItems: "center",
            marginBottom: "1rem",
          }}
        >
          <h3
            id="partner-terms-title"
            style={{
              fontFamily: "Be Vietnam Pro",
              fontWeight: 700,
              fontSize: "1.1rem",
              margin: 0,
              color: "var(--fg)",
            }}
          >
            SmartParking Partner Agreement
          </h3>
          <button
            onClick={onClose}
            aria-label="Close agreement"
            style={{
              background: "var(--bg)",
              border: "1px solid var(--border)",
              borderRadius: "50%",
              cursor: "pointer",
              color: "var(--muted)",
              display: "flex",
              alignItems: "center",
              justifyContent: "center",
              width: 44,
              height: 44,
              flex: "none",
            }}
          >
            <UntitledIcon name="x" size={18} />
          </button>
        </div>
        {!readAll && (
          <div
            style={{
              background: "#fef9c3",
              border: "1px solid #fde68a",
              borderRadius: "var(--radius)",
              padding: "0.5rem 0.75rem",
              marginBottom: "0.75rem",
              fontSize: "0.8rem",
              color: "#92400e",
            }}
          >
            <UntitledIcon name="file" size={16} /> Please scroll to the bottom
            to read the full agreement before accepting.
          </div>
        )}
        <div
          ref={scrollRef}
          onScroll={handleScroll}
          style={{
            flex: 1,
            overflowY: "auto",
            background: "var(--bg)",
            borderRadius: "var(--radius)",
            border: "1px solid var(--border)",
            padding: "1rem",
            fontSize: "0.94rem",
            lineHeight: 1.65,
            color: "var(--fg)",
            fontFamily: "Be Vietnam Pro, sans-serif",
          }}
        >
          {PARTNER_TNC.split("\n").filter(line => line.trim()).map((line, index) =>
            /^\d+\.\s/.test(line) || index === 0
              ? <h4 key={index} className="signup-terms-heading">{line}</h4>
              : line.startsWith("•")
                ? <p key={index} className="signup-terms-bullet">{line.slice(1).trim()}</p>
                : <p key={index} className="signup-terms-paragraph">{line}</p>,
          )}
        </div>
        <div
          style={{
            marginTop: "1rem",
            display: "flex",
            gap: "0.75rem",
            justifyContent: "flex-end",
            flexWrap: "wrap",
          }}
        >
          <button
            className="btn-outline"
            onClick={onClose}
            style={{ fontSize: "0.875rem", minHeight: 44, borderRadius: 999 }}
          >
            Cancel
          </button>
          <button
            className="btn-primary"
            onClick={onAccept}
            disabled={!readAll}
            style={{
              fontSize: "0.875rem",
              minHeight: 44,
              borderRadius: 999,
              opacity: readAll ? 1 : 0.45,
              cursor: readAll ? "pointer" : "not-allowed",
            }}
          >
            {readAll ? "I Accept" : "Scroll to read all ↓"}
          </button>
        </div>
      </div>
    </div>
  )
}

export function SignUp() {
  const { setView } = useApp()

  const [tab, setTab] = useState<Tab>(() =>
    restoreDriverRegistration() ? "driver" : restoreOwnerRegistration() ? "business" : "driver",
  )

  const [error, setError] = useState("")
  const [invalidField, setInvalidField] = useState("")

  const [showPassword, setShowPassword] = useState(false)
  const [showDriverConfirmPassword, setShowDriverConfirmPassword] = useState(false)
  const [showOwnerConfirmPassword, setShowOwnerConfirmPassword] = useState(false)

  const [showTnC, setShowTnC] = useState(false)

  const [registering, setRegistering] = useState(false)
  const [driverTurnstileToken, setDriverTurnstileToken] = useState("")
  const driverTurnstileRef = useRef<TurnstileWidgetRef>(null)
  const [ownerTurnstileToken, setOwnerTurnstileToken] = useState("")
  const ownerTurnstileRef = useRef<TurnstileWidgetRef>(null)

  const [registration, setRegistration] = useState<PendingDriverRegistration | null>(
    restoreDriverRegistration,
  )

  const [ownerRegistration, setOwnerRegistration] =
    useState<PendingOwnerRegistration | null>(restoreOwnerRegistration)

  function saveOwnerRegistration(
    application: PendingOwnerRegistration,
  ) {
    const pending = {
      id: application.id,
      email: application.email,
      ownerName: application.ownerName,
      businessName: application.businessName,
      lotType: application.lotType,
      setupToken: application.lotSetupComplete ? undefined : application.setupToken,
      lotSetupComplete: application.lotSetupComplete,
      verification: application.verification,
      setupRecovery: application.setupRecovery,
    }
    try {
      sessionStorage.setItem("sp_pending_owner_registration", JSON.stringify(pending))
    } catch {
      throw new Error("Browser storage is unavailable. Enable session storage before continuing registration.")
    }
    setOwnerRegistration(pending)
  }

  function saveRegistration(value: DriverRegistration, contact: string) {
    const pending = { ...value, contact }
    setRegistration(pending)

    // Store only the opaque challenge and timing; never store the password or OTP.

    try {
      sessionStorage.setItem(pendingDriverKey, JSON.stringify(pending))
    } catch {
      /* Current tab can still verify. */
    }
  }

  const [driverForm, setDriverForm] = useState({
    name: "",
    email: "",
    phone: "",
    password: "",
    confirmPassword: "",
  })

  const [ownerForm, setOwnerForm] = useState({
    name: "",
    businessName: "",
    email: "",
    phone: "",
    password: "",
    confirmPassword: "",

    lotType: "outdoor" as LotType,
    agreedToPolicy: false,
  })

  const [simulation, setSimulation] = useState<"driver_registration" | "owner_registration" | null>(null)
  const submitting = useRef(false)

  function signupField(id: string, required = true) {
    return {
      id,
      required,
      "aria-invalid": invalidField === id || undefined,
      "aria-describedby": invalidField === id ? "signup-field-error" : undefined,
    }
  }

  function validateSignup(form: HTMLFormElement, passwordId: string, confirmPasswordId: string) {
    setError("")
    setInvalidField("")

    function reject(field: HTMLInputElement | HTMLSelectElement, message: string) {
      setInvalidField(field.id)
      setError(message)
      showUiToast("Check your details", message, "error")
      field.focus()
      return false
    }

    for (const field of form.querySelectorAll<HTMLInputElement | HTMLSelectElement>("input[required], select[required]")) {
      if (field.type === "checkbox" && "checked" in field) {
        if (!field.checked) return reject(field, "Read and accept the Partner Terms & Conditions to continue.")
        continue
      }
      if (!field.value.trim()) {
        const label = field.labels?.[0]?.querySelector("span")?.textContent
        return reject(field, label ? `Please complete the ${label} field.` : "Complete all required fields.")
      }
      if (field.validity.typeMismatch) return reject(field, "Enter a valid email address.")
      if (field.id === passwordId) {
        const [passwordError] = validatePassword(field.value)
        if (passwordError) return reject(field, `Password issue: ${passwordError}.`)
      }
      if (field.id === confirmPasswordId && field.value !== (form.elements.namedItem(passwordId) as HTMLInputElement).value) {
        return reject(field, "Passwords do not match.")
      }
    }
    return true
  }

  function submitDriver(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault()

    if (submitting.current || simulation) return

    if (!validateSignup(e.currentTarget, "driver-password", "driver-confirm-password")) return

    setSimulation("driver_registration")
  }

  async function registerDriver() {
    if (submitting.current) return
    submitting.current = true
    setSimulation(null)
    setRegistering(true)

    try {
      saveRegistration(
        await authApi.registerDriver({
          fullName: driverForm.name.trim(),

          email: driverForm.email.trim() || undefined,
          phone: driverForm.phone.trim() || undefined,
          password: driverForm.password || undefined,
          turnstileToken: driverTurnstileToken || undefined,
        }),
        driverForm.email.trim() || driverForm.phone.trim(),
      )

      driverTurnstileRef.current?.reset()
      setDriverTurnstileToken("")
      setDriverForm((f) => ({ ...f, password: "", confirmPassword: "" }))
    } catch (e) {
      const isRateLimited = e instanceof AuthApiError && e.status === 429
      const isBotRequired = e instanceof AuthApiError && e.code === "BOT_VERIFICATION_REQUIRED"
      if (!isRateLimited && !isBotRequired) {
        driverTurnstileRef.current?.reset()
        setDriverTurnstileToken("")
      }
      try {
        saveRegistration(
          await authApi.recoverDriver(
            driverForm.email.trim() || driverForm.phone.trim(),
          ),
          driverForm.email.trim() || driverForm.phone.trim(),
        )
        setDriverForm((f) => ({ ...f, password: "", confirmPassword: "" }))
      } catch {
        setError(e instanceof Error ? e.message : "Registration failed.")
      }
    } finally {
      submitting.current = false
      setRegistering(false)
    }
  }

  function submitOwner(e: React.FormEvent<HTMLFormElement>) {
    e.preventDefault()

    if (submitting.current || simulation) return

    if (!validateSignup(e.currentTarget, "business-password", "business-confirm-password")) return

    try { ensureOwnerRegistrationStorage() }
    catch (error) {
      setError(error instanceof Error ? error.message : "Browser storage is unavailable.")
      return
    }

    setSimulation("owner_registration")
  }

  async function registerOwner() {
    if (submitting.current) return
    submitting.current = true
    setSimulation(null)
    setRegistering(true)

    try {
      const application = await ownerApi.register({
        fullName: ownerForm.name.trim(),
        businessName: ownerForm.businessName.trim(),

        email: ownerForm.email.trim(),
        phone: ownerForm.phone.trim(),
        password: ownerForm.password || undefined,

        lotType: ownerForm.lotType,
        agreedToPolicy: ownerForm.agreedToPolicy,
        turnstileToken: ownerTurnstileToken || undefined,
      })

      ownerTurnstileRef.current?.reset()
      setOwnerTurnstileToken("")
      setOwnerForm((f) => ({ ...f, password: "", confirmPassword: "" }))

      rememberIdentityDemo(application.ownerId)
      saveOwnerRegistration({ ...application, lotSetupComplete: false })
      setView("parking-lot-setup")
    } catch (e) {
      const isRateLimited = e instanceof AuthApiError && e.status === 429
      const isBotRequired = e instanceof AuthApiError && e.code === "BOT_VERIFICATION_REQUIRED"
      if (!isRateLimited && !isBotRequired) {
        ownerTurnstileRef.current?.reset()
        setOwnerTurnstileToken("")
      }
      try {
        const recovered = await ownerApi.recover(ownerForm.email.trim())
        saveOwnerRegistration(recovered)
        setOwnerForm((f) => ({ ...f, password: "", confirmPassword: "" }))
      } catch (recoveryError) {
        setError([e, recoveryError].map((error) => error instanceof Error ? error.message : "Registration failed.").join(" "))
      }
    } finally {
      submitting.current = false
      setRegistering(false)
    }
  }

  const tabStyle = (t: Tab) => ({
    display: "inline-flex",
    alignItems: "center",
    justifyContent: "center",
    gap: "0.45rem",
    flex: 1,
    padding: "0.625rem",
    fontWeight: 600,
    fontSize: "0.925rem",
    cursor: "pointer",
    border: "none",

    background: tab === t ? "var(--primary)" : "var(--card)",

    color: tab === t ? "var(--primary-fg)" : "var(--muted)",

    transition: "background-color 0.2s, color 0.2s",
  })

  return (
    <div
      className="auth-page-background auth-stage auth-stage-sign-up"
    >
      {simulation && <VNeIDSimulation context={simulation}
        fullName={simulation === "driver_registration" ? driverForm.name : ownerForm.name}
        onCancel={() => setSimulation(null)}
        onComplete={simulation === "driver_registration" ? registerDriver : registerOwner} />}
      {showTnC && (
        <TermsModal
          onAccept={() => {
            setOwnerForm((f) => ({ ...f, agreedToPolicy: true }))
            setShowTnC(false)
          }}
          onClose={() => setShowTnC(false)}
        />
      )}
      <div className="auth-panel" inert={simulation !== null}>
        <div className="auth-panel-heading">
          <BrandLogo height={64} style={{ margin: "0 auto 0.5rem" }} />
          <BrandWordmark height={21} />
          <PageHeader title="Create Account" variant="compact" align="center" description="Join SmartParking today" />
        </div>

        {!registration && (!ownerRegistration || ownerRegistrationStage(ownerRegistration) !== "verification" || tab === "driver") && (
          <div
            className="auth-role-tabs"
            style={{
              display: "flex",
              border: "1px solid var(--border)",
              borderRadius: "var(--radius)",
              overflow: "hidden",
              marginBottom: "1.5rem",
            }}
          >
            <button style={tabStyle("driver")} onClick={() => { setError(""); setInvalidField(""); setTab("driver") }}>
              <UntitledIcon name="car" size={16} /> Driver
            </button>
            <button
              style={tabStyle("business")}
              onClick={() => { setError(""); setInvalidField(""); setTab("business") }}
            >
              <UntitledIcon name="building" size={16} /> Business
            </button>
          </div>
        )}

        {ownerRegistration && ownerRegistrationStage(ownerRegistration) === "recovery" && tab === "business" ? (
          <OwnerRegistrationRecovery registration={ownerRegistration}
            onRecovered={(application) => {
              saveOwnerRegistration(application)
              if (ownerRegistrationStage(application) === "setup") setView("parking-lot-setup")
            }} onBack={() => setView("sign-in")} />
        ) : ownerRegistration && ownerRegistrationStage(ownerRegistration) === "setup" && tab === "business" ? (
          <div className="card">
            <h2>Continue parking lot setup</h2>
            <p>Your Business account is registered. Complete your parking lot setup before verifying your email.</p>
            <button className="btn-primary" onClick={() => setView("parking-lot-setup")}>
              Continue to Parking Lot Setup
            </button>
          </div>
        ) : ownerRegistration && ownerRegistrationStage(ownerRegistration) === "verification" && tab === "business" ? (
          <OwnerVerification
            application={ownerRegistration}
            onUpdate={(verification) =>
              saveOwnerRegistration({ ...ownerRegistration, verification })
            }
            onBack={() => {
              sessionStorage.removeItem("sp_pending_owner_registration")
              localStorage.removeItem("sp_pending_owner_registration")
              setOwnerRegistration(null)
              setView("sign-in")
            }}
            onVerified={() => {
              try {
                localStorage.removeItem("sp_pending_owner_registration")
                sessionStorage.removeItem("sp_pending_owner_registration")
                localStorage.removeItem("sp_owner_verification_step")
              } catch {
                /* This tab can continue. */
              }
              setOwnerRegistration(null)
              setView("pending-approval")
            }}
          />
        ) : registration ? (
          <DriverOtpForm
            registration={registration}
            onUpdate={(value) => saveRegistration(value, value.contact)}
            onBack={() => {
              sessionStorage.removeItem(pendingDriverKey)
              setRegistration(null)
              setView("sign-in")
            }}
            onDifferentContact={() => {
              try {
                sessionStorage.removeItem(pendingDriverKey)
                localStorage.removeItem(pendingDriverKey)
              } catch {
                /* No persistent storage. */
              }
              setRegistration(null)
            }}
            onVerified={() => {
              try {
                sessionStorage.removeItem(pendingDriverKey)
                localStorage.removeItem(pendingDriverKey)
              } catch {
                /* No persistent storage. */
              }
              setRegistration(null)
              setView("sign-in")
            }}
          />
        ) : tab === "driver" ? (
          <form
            onSubmit={submitDriver}
            noValidate
            className="card auth-form-background auth-form-card"
            style={{ display: "flex", flexDirection: "column", gap: "1rem" }}
          >
            <Field label="Full Name" htmlFor="driver-name">
              <input
                {...signupField("driver-name")}
                className="input"
                value={driverForm.name}
                onChange={(e) =>
                  setDriverForm((f) => ({ ...f, name: e.target.value }))
                }
                placeholder="Your full name"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Email" htmlFor="driver-email">
              <input
                {...signupField("driver-email")}
                className="input"
                type="email"
                value={driverForm.email}
                onChange={(e) =>
                  setDriverForm((f) => ({ ...f, email: e.target.value }))
                }
                placeholder="you@example.com"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Phone Number (optional)" htmlFor="driver-phone" required={false}>
              <input
                id="driver-phone"
                type="tel"
                className="input"
                value={driverForm.phone}
                onChange={(e) =>
                  setDriverForm((f) => ({ ...f, phone: e.target.value }))
                }
                placeholder="09xx-xxx-xxx"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Password" htmlFor="driver-password">
              <div style={{ position: "relative" }}>
                <input
                  {...signupField("driver-password")}
                  className="input"
                  type={showPassword ? "text" : "password"}
                  value={driverForm.password}
                  onChange={(e) =>
                    setDriverForm((f) => ({ ...f, password: e.target.value }))
                  }
                  placeholder="8–15 characters"
                  style={{ paddingRight: "2.5rem", fontSize: "1rem" }}
                />
                <button
                  type="button"
                  aria-label={showPassword ? "Hide password" : "Show password"}
                  title={showPassword ? "Hide password" : "Show password"}
                  onClick={() => setShowPassword(!showPassword)}
                  style={{
                    position: "absolute",
                    right: "0.75rem",
                    top: "50%",
                    transform: "translateY(-50%)",
                    display: "flex",
                    width: 20,
                    height: 20,
                    padding: 0,
                    background: "none",
                    border: "none",
                    cursor: "pointer",
                    color: "var(--muted)",
                  }}
                >
                  <PasswordVisibilityIcon visible={showPassword} />
                </button>
              </div>
              <PasswordStrength pw={driverForm.password} />
            </Field>
            <Field label="Confirm Password" htmlFor="driver-confirm-password">
              <div style={{ position: "relative" }}>
                <input
                  {...signupField("driver-confirm-password")}
                  className="input"
                  type={showDriverConfirmPassword ? "text" : "password"}
                  value={driverForm.confirmPassword}
                  onChange={(e) =>
                    setDriverForm((f) => ({
                      ...f,
                      confirmPassword: e.target.value,
                    }))
                  }
                  placeholder="Repeat your password"
                  style={{ fontSize: "1rem", paddingRight: "3.25rem" }}
                />
                <PasswordVisibilityButton visible={showDriverConfirmPassword} onToggle={() => setShowDriverConfirmPassword((value) => !value)} />
              </div>
            </Field>
            <TurnstileWidget
              ref={driverTurnstileRef}
              action="driver_register"
              onTokenChange={setDriverTurnstileToken}
            />
            {error && <Err>{error}</Err>}
            <button
              type="submit"
              className="btn-primary"
              disabled={registering}
              style={{
                width: "100%",
                justifyContent: "center",
                fontSize: "1rem",
                padding: "0.75rem",
              }}
            >
              {registering ? "Creating Account…" : "Create Driver Account"}
            </button>
            <p
              style={{
                textAlign: "center",
                fontSize: "0.9rem",
                color: "var(--muted)",
                margin: 0,
              }}
            >
              Already have an account?{" "}
              <button
                type="button"
                onClick={() => setView("sign-in")}
                style={{
                  background: "none",
                  border: "none",
                  color: "var(--primary)",
                  cursor: "pointer",
                  fontWeight: 600,
                  padding: 0,
                  fontSize: "0.9rem",
                }}
              >
                Sign In
              </button>
            </p>
          </form>
        ) : (
          <form
            onSubmit={submitOwner}
            noValidate
            className="card auth-form-background auth-form-card"
            style={{ display: "flex", flexDirection: "column", gap: "1rem" }}
          >
            <div
              style={{
                background: "var(--primary)10",
                border: "1px solid var(--primary)30",
                borderRadius: "var(--radius)",
                padding: "0.75rem",
                fontSize: "0.8rem",
                color: "var(--muted)",
              }}
            >
              <strong style={{ color: "var(--primary)" }}>
                Business Partnership Registration
              </strong>
              <br />
              Create your Business account, set up your parking lot, then verify
              your email. Admin review comes after these steps.
            </div>
            <Field label="Contact Person Name" htmlFor="business-contact">
              <input
                {...signupField("business-contact")}
                className="input"
                value={ownerForm.name}
                onChange={(e) =>
                  setOwnerForm((f) => ({ ...f, name: e.target.value }))
                }
                placeholder="Your full name"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Business Name" htmlFor="business-name">
              <input
                {...signupField("business-name")}
                className="input"
                value={ownerForm.businessName}
                onChange={(e) =>
                  setOwnerForm((f) => ({ ...f, businessName: e.target.value }))
                }
                placeholder="Company or lot name"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Business Email" htmlFor="business-email">
              <input
                {...signupField("business-email")}
                className="input"
                type="email"
                value={ownerForm.email}
                onChange={(e) =>
                  setOwnerForm((f) => ({ ...f, email: e.target.value }))
                }
                placeholder="business@company.com"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Business Phone" htmlFor="business-phone">
              <input
                {...signupField("business-phone")}
                type="tel"
                className="input"
                value={ownerForm.phone}
                onChange={(e) =>
                  setOwnerForm((f) => ({ ...f, phone: e.target.value }))
                }
                placeholder="0901-xxx-xxx"
                style={{ fontSize: "1rem" }}
              />
            </Field>
            <Field label="Parking Lot Type" htmlFor="business-lot-type">
              <RoundedSelect
                {...signupField("business-lot-type")}
                className="input"
                value={ownerForm.lotType}
                onChange={(e) =>
                  setOwnerForm((f) => ({
                    ...f,
                    lotType: e.target.value as LotType,
                  }))
                }
                style={{ fontSize: "1rem" }}
              >
                <option value="outdoor">Outdoor Lot</option>
                <option value="basement">Basement Parking</option>
                <option value="multi-storey">Multi-Storey Parking</option>
              </RoundedSelect>
            </Field>
            <Field label="Password" htmlFor="business-password">
              <div style={{ position: "relative" }}>
                <input
                  {...signupField("business-password")}
                  className="input"
                  type={showPassword ? "text" : "password"}
                  value={ownerForm.password}
                  onChange={(e) =>
                    setOwnerForm((f) => ({ ...f, password: e.target.value }))
                  }
                  placeholder="8–15 characters"
                  style={{ paddingRight: "2.5rem", fontSize: "1rem" }}
                />
                <button
                  type="button"
                  aria-label={showPassword ? "Hide password" : "Show password"}
                  title={showPassword ? "Hide password" : "Show password"}
                  onClick={() => setShowPassword(!showPassword)}
                  style={{
                    position: "absolute",
                    right: "0.75rem",
                    top: "50%",
                    transform: "translateY(-50%)",
                    display: "flex",
                    width: 20,
                    height: 20,
                    padding: 0,
                    background: "none",
                    border: "none",
                    cursor: "pointer",
                    color: "var(--muted)",
                  }}
                >
                  <PasswordVisibilityIcon visible={showPassword} />
                </button>
              </div>
              <PasswordStrength pw={ownerForm.password} />
            </Field>
            <Field label="Confirm Password" htmlFor="business-confirm-password">
              <div style={{ position: "relative" }}>
                <input
                  {...signupField("business-confirm-password")}
                  className="input"
                  type={showOwnerConfirmPassword ? "text" : "password"}
                  value={ownerForm.confirmPassword}
                  onChange={(e) =>
                    setOwnerForm((f) => ({
                      ...f,
                      confirmPassword: e.target.value,
                    }))
                  }
                  placeholder="Repeat password"
                  style={{ fontSize: "1rem", paddingRight: "3.25rem" }}
                />
                <PasswordVisibilityButton visible={showOwnerConfirmPassword} onToggle={() => setShowOwnerConfirmPassword((value) => !value)} />
              </div>
            </Field>

            {/* T&C — must click to read, shows modal, can't check until read */}
            <div
              style={{
                display: "flex",
                alignItems: "flex-start",
                gap: "0.625rem",
              }}
            >
              <input
                {...signupField("tnc")}
                type="checkbox"
                checked={ownerForm.agreedToPolicy}
                onChange={() => !ownerForm.agreedToPolicy && setShowTnC(true)}
                style={{
                  marginTop: "3px",
                  flexShrink: 0,
                  width: 16,
                  height: 16,
                  cursor: "pointer",
                }}
              />
              <label
                htmlFor="tnc"
                style={{
                  fontSize: "0.85rem",
                  color: "var(--muted)",
                  lineHeight: 1.5,
                  cursor: "pointer",
                }}
              >
                I have read and agree to the SmartParking{" "}
                <button
                  type="button"
                  onClick={() => setShowTnC(true)}
                  style={{
                    background: "none",
                    border: "none",
                    color: "var(--primary)",
                    cursor: "pointer",
                    padding: 0,
                    fontSize: "0.85rem",
                    textDecoration: "underline",
                    fontWeight: 600,
                  }}
                >
                  Partner Terms & Conditions
                </button>
                {" "}<span className="required-mark" aria-hidden="true">*</span>
                {ownerForm.agreedToPolicy && (
                  <span
                    style={{
                      color: "#22c55e",
                      fontWeight: 600,
                      marginLeft: "0.375rem",
                      display: "inline-flex",
                      alignItems: "center",
                      gap: 3,
                    }}
                  >
                    <UntitledIcon name="check" size={14} /> Accepted
                  </span>
                )}
              </label>
            </div>

            <TurnstileWidget
              ref={ownerTurnstileRef}
              action="owner_register"
              onTokenChange={setOwnerTurnstileToken}
            />
            {error && <Err>{error}</Err>}
            <button
              type="submit"
              disabled={registering}
              className="btn-accent"
              style={{
                width: "100%",
                justifyContent: "center",
                fontSize: "1rem",
                padding: "0.75rem",
              }}
            >
              {registering ? "Registering..." : "Continue to Parking Lot Setup"}
            </button>
            <p
              style={{
                textAlign: "center",
                fontSize: "0.9rem",
                color: "var(--muted)",
                margin: 0,
              }}
            >
              Already have an account?{" "}
              <button
                type="button"
                onClick={() => setView("sign-in")}
                style={{
                  background: "none",
                  border: "none",
                  color: "var(--primary)",
                  cursor: "pointer",
                  fontWeight: 600,
                  padding: 0,
                  fontSize: "0.9rem",
                }}
              >
                Sign In
              </button>
            </p>
            <div
              style={{
                fontSize: "0.78rem",
                color: "var(--muted)",
                textAlign: "center",
                borderTop: "1px solid var(--border)",
                paddingTop: "0.75rem",
              }}
            >
              <strong>Operator accounts</strong> are created by lot Owners in
              their dashboard — not available for self-registration.
            </div>
          </form>
        )}
      </div>
    </div>
  )
}

function Field({
  label,
  htmlFor,
  required = true,
  children,
}: {
  label: string
  htmlFor: string
  required?: boolean
  children: React.ReactNode
}) {
  return (
    <div>
      <label className="label" htmlFor={htmlFor} style={{ fontSize: "0.925rem" }}>
        <span>{label}</span>
        {required && <> <span className="required-mark" aria-hidden="true">*</span></>}
      </label>
      {children}
    </div>
  )
}

function Err({ children }: { children: React.ReactNode }) {
  return (
    <div
      id="signup-field-error"
      style={{
        background: "#fee2e2",
        border: "1px solid #fca5a5",
        borderRadius: "var(--radius)",
        padding: "0.625rem 0.875rem",
        color: "#dc2626",
        fontSize: "0.875rem",
      }}
    >
      {children}
    </div>
  )
}
