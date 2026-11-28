import { z } from 'zod'
import type { SourcesRequest } from '../api/generated.ts'

// Formularele Containerelor: codul unui container de urmărit și sursele, cu regulile și mesajele serverului
// (ContainerNumber, ContainerService.SaveSourcesAsync).

/** Codul fără separatoare (spații, liniuțe, puncte, bare), cu litere mari: „mrsu 685942-7” → „MRSU6859427”. */
export const normalized = (text: string) => text.replace(/[\s\-./]/g, '').toUpperCase()

/** Are forma unui cod (ISO 6346): trei litere ale proprietarului, U, J sau Z, șase cifre și cifra de control. */
export const isContainerCode = (code: string) => /^[A-Z]{3}[UJZ][0-9]{7}$/.test(code)

// ISO 6346: fiecare literă are o valoare (A = 10 … Z = 38, fără multiplii lui 11), fiecare caracter se înmulțește
// cu 2 la puterea poziției, iar restul împărțirii sumei la 11 (10 → 0) e cifra de control
function checkDigit(code: string) {
  let sum = 0
  for (let i = 0; i < 10; i++) {
    const char = code[i]!
    const letter = 10 + char.charCodeAt(0) - 'A'.charCodeAt(0)
    const worth = /[0-9]/.test(char) ? Number(char) : letter + Math.floor((letter - 1) / 10)
    sum += worth * 2 ** i
  }
  return (sum % 11) % 10
}

/** Codul de urmărit, cum l-a scris omul; pleacă fără separatoare, cu litere mari. */
export const addSchema = z.object({
  number: z
    .string()
    .superRefine((text, context) => {
      const code = normalized(text)
      if (!isContainerCode(code)) {
        context.addIssue({ code: 'custom', message: `„${text.trim()}” nu e un cod de container: 4 litere și 7 cifre, de pildă MSKU1234565.` })
      } else if (checkDigit(code) !== Number(code[10])) {
        context.addIssue({ code: 'custom', message: `${code}: cifra de control nu se potrivește. Verifică codul.` })
      }
    })
    .transform(normalized),
})

/** Sursele, cum le arată pagina: folosită sau nu, locul în ordine, limita lunară (goală: fără) și cheia API nouă. */
export const sourcesSchema = z.object({
  sources: z.array(
    z
      .object({ source: z.string(), used: z.boolean(), position: z.number().nullable(), monthlyLimit: z.number().nullable(), key: z.string().trim() })
      // ordinea și limita contează doar la sursele folosite
      .superRefine(({ used, position, monthlyLimit }, context) => {
        if (!used) return
        if (position === null || !Number.isInteger(position) || position < 1) {
          context.addIssue({ code: 'custom', path: ['position'], message: 'Scrie locul în ordine: 1, 2 …' })
        }
        if (monthlyLimit !== null && !(Number.isInteger(monthlyLimit) && monthlyLimit >= 1 && monthlyLimit <= 100_000)) {
          context.addIssue({ code: 'custom', path: ['monthlyLimit'], message: 'Limita lunară e între 1 și 100.000, sau goală (fără limită).' })
        }
      }),
  ),
})

export type SourcesFields = z.input<typeof sourcesSchema>

/** Ce se trimite: sursele folosite, în ordinea scrisă, cu limita lor, și doar cheile scrise acum. */
export function sourcesRequestOf({ sources }: z.output<typeof sourcesSchema>): SourcesRequest {
  return {
    sources: sources
      .filter((row) => row.used)
      .sort((a, b) => a.position! - b.position!)
      .map(({ source, monthlyLimit }) => ({ source, monthlyLimit })),
    keys: Object.fromEntries(sources.filter((row) => row.key).map((row) => [row.source, row.key])),
  }
}
