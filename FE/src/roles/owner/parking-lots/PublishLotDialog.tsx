import { useRef, useState } from "react"
import { Button } from "../../../components/ui/Button"
import { Modal } from "../../../components/ui/Modal"
import { parkingApi, type Site } from "../../../lib/parkingApi"

export function PublishLotDialog({ site, onClose }: { site: Site; onClose: () => void }) {
  const [posting, setPosting] = useState(false)
  const [published, setPublished] = useState(false)
  const [error, setError] = useState("")
  const submitting = useRef(false)

  async function publish() {
    if (submitting.current || published) return
    submitting.current = true
    setPosting(true)
    setError("")
    try {
      await parkingApi.publishToMap(site.id)
      setPublished(true)
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : "Could not publish the parking lot. Please try again.")
    } finally {
      setPosting(false)
      submitting.current = false
    }
  }

  return (
    <Modal title="Publish to map" onClose={() => { if (!submitting.current) onClose() }} className="max-w-md">
      <div className="space-y-4">
        <div>
          <p className="m-0 font-semibold break-words">{site.name}</p>
          <p className="mt-1 mb-0 text-sm break-words text-[var(--muted)]">{site.address}</p>
        </div>
        {published ? (
          <p role="status" className="m-0 rounded-lg bg-[var(--raised)] p-3 text-sm font-semibold text-[var(--primary)]">
            Published to map. Drivers and guests can find this lot by location and vehicle type.
          </p>
        ) : (
          <p className="m-0 text-sm text-[var(--muted)]">
            This makes the saved entrance and supported vehicle types public. Publishing again replaces the current listing and clears any configured public service window.
          </p>
        )}
        {error && <p role="alert" className="m-0 text-sm text-[var(--occupied)]">{error}</p>}
        <div className="flex flex-wrap justify-end gap-2 border-t border-[var(--border)] pt-4">
          <Button type="button" variant="outline" disabled={posting} onClick={onClose}>{published ? "Done" : "Cancel"}</Button>
          {!published && <Button type="button" loading={posting} onClick={() => void publish()}>{posting ? "Publishing…" : "Publish to map"}</Button>}
        </div>
      </div>
    </Modal>
  )
}
