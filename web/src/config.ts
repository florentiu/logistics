// Configurația instalării, citită la pornire din /config.json. În dezvoltare răspunde Vite.
// Buildul copiază web/public/config.json în web/dist.

/** Ce află aplicația la pornire: adresa API-ului (schema, gazda și portul, de exemplu https://api.firma.ro). */
export type Config = { apiUrl: string }

/** Configurația, sau o eroare care spune ce e greșit în ea. */
export async function loadConfig(): Promise<Config> {
  const response = await fetch('/config.json', { cache: 'no-store' })
  if (!response.ok) throw new Error(`Lipsește configurația aplicației (/config.json: ${response.status}).`)
  const value: unknown = await response.json()
  const apiUrl = typeof value === 'object' && value !== null && 'apiUrl' in value ? value.apiUrl : undefined
  if (typeof apiUrl !== 'string' || !URL.canParse(apiUrl) || !['http:', 'https:'].includes(new URL(apiUrl).protocol)) {
    throw new Error('Configurația aplicației (/config.json) nu are adresa API-ului (apiUrl), de exemplu https://api.firma.ro.')
  }
  return { apiUrl: new URL(apiUrl).origin }
}
