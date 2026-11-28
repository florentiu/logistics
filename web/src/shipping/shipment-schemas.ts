import { z } from 'zod'

// Ferestrele pașilor unei expedieri: regulile câmpurilor, cu mesajele serverului (Shipment, ShippingService).
// AWB-ul cerut doar când generarea a reușit ține de alegerea din fereastră: îl cere serverul.

/** AWB-ul scris de mână. */
export const awbSchema = z.object({
  awb: z
    .string()
    .trim()
    .regex(/^[A-Za-z0-9][A-Za-z0-9-]{3,39}$/, 'AWB-ul are 4–40 de litere, cifre sau liniuțe.'),
})

/** O stare nouă, cu o notă (opțională). */
export const statusSchema = z.object({
  note: z.string().trim().max(200, 'Nota are cel mult 200 de caractere.'),
})

/** Ce s-a întâmplat cu o cerere fără răspuns clar de la transportator și, la o generare reușită, AWB-ul. */
export const shipmentResolveSchema = z.object({
  done: z.enum(['yes', 'no'], { error: 'Alege ce s-a întâmplat.' }).nullable().refine((done) => done !== null, 'Alege ce s-a întâmplat.'),
  awb: z.string().trim(),
})
