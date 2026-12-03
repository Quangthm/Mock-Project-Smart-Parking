import { useEffect, useState } from "react"
import { AuthApiError, getSessionGeneration } from "../../../lib/authApi"
import type { RevenuePeriod } from "../../../lib/passPlansApi"

export function useRevenueReport<T>(
  { site, period, generation }: { site: { id: string }; period: RevenuePeriod; generation: number },
  load: (id: string, period: RevenuePeriod, signal: AbortSignal) => Promise<T>,
  errorMessage: string,
) {
  const [attempt, setAttempt] = useState(0)
  const [result, setResult] = useState<{ summary: T } | { error: string } | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    const isCurrent = () => !controller.signal.aborted && generation === getSessionGeneration()
    void load(site.id, period, controller.signal)
      .then((summary) => { if (isCurrent()) setResult({ summary }) })
      .catch((error: unknown) => {
        if (!isCurrent()) return
        setResult({ error: error instanceof AuthApiError && error.status === 403
          ? "You do not have access to revenue for this site."
          : errorMessage })
      })
    return () => controller.abort()
  }, [site.id, period, generation, attempt, load, errorMessage])

  return { result, refresh: () => { setResult(null); setAttempt((value) => value + 1) } }
}

