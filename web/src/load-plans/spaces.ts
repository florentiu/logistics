import { z } from 'zod'
import type { CargoSpace } from '../api/generated.ts'
import { formatDecimal } from '../ui/format.ts'

// Spațiile standard (GET /api/load-plans/spaces) și simularea nouă.

/** Lungimea cea mai mare a numelui unei simulări (LoadPlan.NameMaxLength). */
export const NAME_MAX = 120

/** Spațiul ales implicit pentru o simulare nouă: containerul cel mai folosit. */
export const DEFAULT_SPACE = '40hc'

/** Interiorul, în metri: „12,03 × 2,35 × 2,69 m”. */
export const sizeOf = (space: Pick<CargoSpace, 'length' | 'width' | 'height'>) =>
  `${[space.length, space.width, space.height].map((mm) => formatDecimal(mm / 1000, 2)).join(' × ')} m`

/** Spațiile pe grupuri, pentru alegere: containerele, apoi camioanele. */
export const spaceGroups = (spaces: CargoSpace[]) =>
  [
    { label: 'Containere', spaces: spaces.filter((space) => space.kind === 'container') },
    { label: 'Camioane', spaces: spaces.filter((space) => space.kind === 'truck') },
  ].filter((group) => group.spaces.length > 0)

/** Simularea nouă: numele (mesajul serverului, LoadPlanRules) și cheia spațiului. */
export const createSchema = z.object({
  name: z.string().trim().min(1, `Numele simulării are 1–${NAME_MAX} de caractere.`).max(NAME_MAX, `Numele simulării are 1–${NAME_MAX} de caractere.`),
  space: z.string().min(1, 'Alege containerul sau camionul.'),
})
