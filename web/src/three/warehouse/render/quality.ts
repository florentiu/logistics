// Cât de bine se desenează scena. Pe tablete și telefoane (ecranul tactil e dispozitivul principal), placa video e
// mai slabă, iar ecranul mai dens: acolo desenul e la un pixel pe pixel CSS (de patru ori mai puțini pixeli pe un
// ecran dens), fără ocluzia ambientală și cu umbre mai mici. Contururile rămân: ele sunt desenul CAD.

export type Quality = { pixelRatio: number; ambientOcclusion: boolean; shadowMap: number }

export const QUALITY = {
  high: { pixelRatio: 2, ambientOcclusion: true, shadowMap: 2048 },
  low: { pixelRatio: 1, ambientOcclusion: false, shadowMap: 1024 },
} satisfies Record<string, Quality>

/** Calitatea potrivită dispozitivului: „low” când ecranul tactil e dispozitivul principal. */
export function deviceQuality(media: ((query: string) => MediaQueryList) | undefined = globalThis.matchMedia): keyof typeof QUALITY {
  return media?.('(pointer: coarse)').matches ? 'low' : 'high'
}
