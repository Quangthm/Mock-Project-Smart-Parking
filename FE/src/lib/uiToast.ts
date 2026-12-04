export type UiToastTone = "success" | "error" | "info"

export interface UiToastDetail {
  title: string
  message: string
  tone: UiToastTone
  sessionGeneration?: number
}

export const uiToastEvent = "sp:ui-toast"

export function showUiToast(title: string, message: string, tone: UiToastTone = "success", sessionGeneration?: number) {
  window.dispatchEvent(new CustomEvent<UiToastDetail>(uiToastEvent, {
    detail: { title, message, tone, sessionGeneration },
  }))
}
