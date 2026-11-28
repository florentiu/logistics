// Culorile temei (--app-*, din styles/_tokens.scss), pentru ce desenează JavaScript-ul, nu CSS-ul (harta).

/** Un token al temei, citit din CSS. */
export const token = (name: string, fallback = '#5a5952') => getComputedStyle(document.documentElement).getPropertyValue(`--app-${name}`).trim() || fallback

const STOPS = 10

/** Culoarea opririi sau a cursei a n-a (1, 2, 3 …): --app-stop-1 … --app-stop-10, apoi se reiau. */
export const stopColor = (n: number) => token(`stop-${((Math.max(1, n) - 1) % STOPS) + 1}`)

/** Culoarea cursei a i-a (0, 1, 2 …): aceleași culori ca opririle. */
export const routeColor = (index: number) => stopColor(index + 1)
