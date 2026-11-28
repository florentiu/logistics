import { z } from 'zod'

// Ferestrele pașilor unei sosiri: regulile câmpurilor, cu mesajele serverului (Arrival).

/** La poartă: numărul de înmatriculare al camionului. */
export const checkInSchema = z.object({
  plate: z.string().trim().min(1, 'Scrie numărul de înmatriculare al camionului.'),
})

/** Cum s-au lămurit diferențele unui aviz. */
export const resolveSchema = z.object({
  note: z
    .string()
    .trim()
    .min(3, 'Scrie pe scurt cum s-a rezolvat (de exemplu: furnizorul trimite diferența).')
    .max(200, 'Rezolvarea are cel mult 200 de caractere.'),
})
