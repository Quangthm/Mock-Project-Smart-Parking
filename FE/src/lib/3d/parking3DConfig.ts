import type { LotType, SlotStatus } from "../types"
import type { SlotVisualState } from "../operationalLayout"

export interface Parking3DModelDef {
  id: string

  fileName: "outdoor_parking_lot.glb" | "indoor_parking_lot.glb" | "underground_parking_lot.glb"

  path: string

  label: string

  lotType: LotType

  description: string
}

export const ALLOWED_PARKING_MODELS: Record<LotType, Parking3DModelDef> = {
  outdoor: {
    id: "outdoor_parking_lot",

    fileName: "outdoor_parking_lot.glb",

    path: "/models/parking/outdoor_parking_lot.glb",

    label: "Outdoor Parking Lot",

    lotType: "outdoor",

    description: "Outdoor parking 3D model (outdoor_parking_lot.glb)",
  },

  "multi-storey": {
    id: "indoor_parking_lot",

    fileName: "indoor_parking_lot.glb",

    path: "/models/parking/indoor_parking_lot.glb",

    label: "Indoor / Multi-Storey Parking Lot",

    lotType: "multi-storey",

    description:
      "Indoor / multi-storey parking 3D model (indoor_parking_lot.glb)",
  },

  basement: {
    id: "underground_parking_lot",

    fileName: "underground_parking_lot.glb",

    path: "/models/parking/underground_parking_lot.glb",

    label: "Underground / Basement Parking Lot",

    lotType: "basement",

    description:
      "Underground parking 3D model (underground_parking_lot.glb)",
  },
}

export const ALLOWED_MODEL_FILE_NAMES = [
  "outdoor_parking_lot.glb",

  "outdoor_parking_lot_.glb",

  "indoor_parking_lot.glb",

  "underground_parking_lot.glb",
] as const

export type AllowedModelFileName = typeof ALLOWED_MODEL_FILE_NAMES[number]

export const PARKING_MODEL_ASSET_REVISIONS: Record<Parking3DModelDef["fileName"], string> = {
  "outdoor_parking_lot.glb": "glb:sha256:d27feb6e58ac5c04dc69da01456c304aad7e41ecf91206c0eae6f9e6165324b7",
  "indoor_parking_lot.glb": "glb:sha256:e89c27dc60979d6d9a6d955418e6d067391f53f3104d86de57eb53d5cc95e265",
  "underground_parking_lot.glb": "glb:sha256:d460eecd2ca5dab1e0556064f0cd8a2c051a6c43fceffb15bfce7259e1926af8",
}

export interface ModelFloorMetadata {
  floorKey: string
  displayName: string
  capacity: number
  nodeName: string
}

export interface ModelStaticMetadata {
  fileName: AllowedModelFileName
  totalCapacity: number
  floors: ModelFloorMetadata[]
}

export const STATIC_PARKING_MODEL_METADATA: Record<string, ModelStaticMetadata> = {
  "outdoor_parking_lot.glb": {
    fileName: "outdoor_parking_lot.glb",
    totalCapacity: 48,
    floors: [
      {
        floorKey: "Ground",
        displayName: "Khu vực ngoài trời",
        capacity: 48,
        nodeName: "OutdoorParking",
      },
    ],
  },
  "underground_parking_lot.glb": {
    fileName: "underground_parking_lot.glb",
    totalCapacity: 48,
    floors: [
      {
        floorKey: "B1",
        displayName: "Tầng B1",
        capacity: 24,
        nodeName: "Floor_B1",
      },
      {
        floorKey: "B2",
        displayName: "Tầng B2",
        capacity: 24,
        nodeName: "Floor_B2",
      },
    ],
  },
  "indoor_parking_lot.glb": {
    fileName: "indoor_parking_lot.glb",
    totalCapacity: 64,
    floors: [
      {
        floorKey: "G",
        displayName: "Tầng G",
        capacity: 20,
        nodeName: "Floor_G",
      },
      {
        floorKey: "L1",
        displayName: "Tầng L1",
        capacity: 18,
        nodeName: "Floor_L1",
      },
      {
        floorKey: "L2",
        displayName: "Tầng L2",
        capacity: 26,
        nodeName: "Floor_L2",
      },
    ],
  },
}

export function getStaticModelMetadata(
  urlOrFileName: string,
): ModelStaticMetadata | null {
  if (!urlOrFileName) return null
  const clean = urlOrFileName.trim().toLowerCase()
  if (clean.includes("outdoor_parking_lot")) {
    return STATIC_PARKING_MODEL_METADATA["outdoor_parking_lot.glb"]
  }
  if (clean.includes("underground_parking_lot")) {
    return STATIC_PARKING_MODEL_METADATA["underground_parking_lot.glb"]
  }
  if (clean.includes("indoor_parking_lot")) {
    return STATIC_PARKING_MODEL_METADATA["indoor_parking_lot.glb"]
  }
  return null
}

export function isAllowedModelFileName(
  fileName: string,
): fileName is AllowedModelFileName {
  return ALLOWED_MODEL_FILE_NAMES.includes(
    fileName.trim().toLowerCase() as AllowedModelFileName,
  )
}

export function getModelDefByFileName(
  fileName: string,
): Parking3DModelDef | undefined {
  const normalized = fileName.trim().toLowerCase()

  if (normalized === "outdoor_parking_lot_.glb") {
    return ALLOWED_PARKING_MODELS.outdoor
  }

  return Object.values(ALLOWED_PARKING_MODELS).find(
    (m) => m.fileName.toLowerCase() === normalized,
  )
}

export function getModelDefByLotType(lotType: LotType): Parking3DModelDef {
  return ALLOWED_PARKING_MODELS[lotType] || ALLOWED_PARKING_MODELS.outdoor
}

export function inferLotType(params: {
  name?: string
  floors?: number
  slots?: Array<{ number?: string; slotCode?: string }>
  units?: Array<{ name?: string }>
}): LotType {
  const name = (params.name || "").toLowerCase()
  if (name.includes("hầm") || name.includes("basement") || name.includes("underground")) return "basement"
  if (name.includes("tầng") || name.includes("storey") || name.includes("indoor") || name.includes("multi")) return "multi-storey"
  const slotCodes = (params.slots || []).map((s) => s.slotCode || s.number || "")
  if (slotCodes.some((c) => /^B\d+/i.test(c))) return "basement"
  if (slotCodes.some((c) => /^(?:L\d+|PARKING_L\d+)/i.test(c))) return "multi-storey"
  const unitNames = (params.units || []).map((u) => (u.name || "").toLowerCase())
  if (unitNames.some((n) => n.includes("b1") || n.includes("b2") || n.includes("hầm"))) return "basement"
  if (unitNames.some((n) => n.includes("l1") || n.includes("l2") || /(?:^|[\s_-]|tầng\s*)g(?:$|[\s_-])/i.test(n) || n.includes("tầng"))) return "multi-storey"
  if ((params.floors ?? 1) === 2) return "basement"
  if ((params.floors ?? 1) >= 3) return "multi-storey"
  return "outdoor"
}

export function inferModelUrl(lotType: LotType): string {
  return ALLOWED_PARKING_MODELS[lotType]?.path || ALLOWED_PARKING_MODELS.outdoor.path
}

export function validateModelUpload(
  fileName: string,
  expectedLotType?: LotType,
): {
  isValid: boolean

  message?: string

  modelDef?: Parking3DModelDef
} {
  const normalized = fileName.trim().toLowerCase()

  if (!isAllowedModelFileName(normalized)) {
    return {
      isValid: false,

      message: `File name "${fileName}" is invalid. Only outdoor_parking_lot.glb, indoor_parking_lot.glb, or underground_parking_lot.glb are supported.`,
    }
  }

  const modelDef = getModelDefByFileName(normalized)

  if (!modelDef) {
    return {
      isValid: false,

      message: "No matching 3D model definition was found.",
    }
  }

  if (expectedLotType && modelDef.lotType !== expectedLotType) {
    return {
      isValid: false,

      message: `File "${fileName}" is for "${modelDef.label}", but the selected site type is "${ALLOWED_PARKING_MODELS[expectedLotType].label}". Choose a matching model file or change the site type.`,

      modelDef,
    }
  }

  return {
    isValid: true,

    modelDef,
  }
}

export const SLOT_STATUS_COLORS: Record<SlotStatus | "selected" | "default", number> =
  {
    available: 0x22c55e, // Emerald Green

    occupied: 0xef4444, // Red

    reserved: 0xf59e0b, // Amber

    selected: 0x3b82f6, // Blue

    maintenance: 0x64748b, // Slate Gray

    disabled: 0x475569, // Dark Slate

    default: 0x64748b, // Slate Gray
  }

export const SLOT_STATUS_HEX: Record<SlotStatus | "selected" | "default", string> = {
  available: "#22c55e",

  occupied: "#ef4444",

  reserved: "#f59e0b",

  selected: "#3b82f6",

  maintenance: "#64748b",

  disabled: "#475569",

  default: "#64748b",
}

/**
 * Two-axis visual vocabulary (SPARK-228). Keyed by the presentation state
 * derived from `physicalState` + `reservationState`, never by a single
 * collapsed `status` field.
 *
 * `unknown` is deliberately a desaturated violet-grey. It must never read as an
 * empty/free bay (A4), so it is far from the emerald `available` and also
 * distinct from the blue-grey `maintenance` and the near-black `unavailable`.
 *
 * `backup` is a saturated cyan (hue ~191°). A designated backup bay is an
 * intentional hold, so it sits opposite the warm amber `reserved` in hue while
 * keeping a comparable weight: an operator scanning the scene reads "cool hold"
 * vs "warm hold" without comparing labels. It is also ~50° off `available`
 * green, ~70° off `unknown` violet-grey and ~76° off `occupied` red.
 */
export const SLOT_VISUAL_STATE_COLORS: Record<
  SlotVisualState | "selected" | "default",
  number
> = {
  available: 0x22c55e, // Emerald Green
  occupied: 0xef4444, // Red
  reserved: 0xf59e0b, // Amber
  backup: 0x0891b2, // Cyan — designated backup buffer, never amber
  maintenance: 0x64748b, // Slate Gray
  unavailable: 0x334155, // Deep Slate — physically blocked / out of service
  unknown: 0x7c6f8f, // Desaturated violet-grey — no reliable reading
  selected: 0x3b82f6, // Blue
  default: 0x64748b, // Slate Gray
}

export const SLOT_VISUAL_STATE_HEX: Record<
  SlotVisualState | "selected" | "default",
  string
> = {
  available: "#22c55e",
  occupied: "#ef4444",
  reserved: "#f59e0b",
  backup: "#0891b2",
  maintenance: "#64748b",
  unavailable: "#334155",
  unknown: "#7c6f8f",
  selected: "#3b82f6",
  default: "#64748b",
}

export const SLOT_VISUAL_STATE_LABELS: Record<SlotVisualState, string> = {
  available: "Available",
  occupied: "Occupied",
  reserved: "Reserved",
  backup: "Backup",
  maintenance: "Maintenance",
  unavailable: "Unavailable",
  unknown: "Unknown",
}
