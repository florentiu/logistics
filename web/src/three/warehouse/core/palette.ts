// Culorile scenei depozitului, în stilul unui desen CAD: suprafețe deschise, contururi închise
// la culoare, structura metalică în albastru și portocaliu. Sunt ale scenei 3D, nu ale temei
// aplicației: se schimbă aici, într-un singur loc.

export const COLORS = {
  background: 0xf1f5f9, // cerul
  ground: 0xdde3ea, // terenul din jurul halei: puțin mai închis decât cerul
  line: 0x1e293b, // contururile (render/edges.ts)
  wire: 0x64748b, // cablurile lămpilor

  floor: 0xedf2f7,
  gridMajor: 0xcbd5e1,
  gridMinor: 0xe2e8f0,

  rackBlue: 0x1d4ed8,
  rackOrange: 0xf97316,
  rackDeck: 0xe2e8f0,
  shelfPanel: 0xe5e7eb, // polițele raftului pentru colete
  floorMark: 0xeab308, // locurile de stivuire marcate pe podea
  hallSteel: 0xdbe3ee,
  wallPanel: 0xe9edf2, // panourile pereților, în plimbare
  wallPlinth: 0xc4cbd5, // soclul de beton de sub ele
  roofPanel: 0xd3dae4,
  lampBody: 0x475569,

  trailerWhite: 0xffffff,
  trailerFloor: 0xe2e8f0,
  cabBlue: 0x1e3a5f,
  cabTrim: 0x334155,
  glass: 0xbae6fd,
  headlight: 0xfef9c3,
  tire: 0x1e293b,
  rim: 0xe2e8f0,

  accentYellow: 0xf59e0b,
  accentOrange: 0xea580c,
  agvBody: 0xf8fafc,
  steelLight: 0xcbd5e1,
  steelDark: 0x475569,
  beltSurface: 0x334155,
  beltSlat: 0x475569,
  chargerFace: 0x065f46,
  chargerPad: 0xd1fae5,

  boxKraft: 0xd6a674,
  boxTape: 0xfef3c7,
  palletBoard: 0xe9d7b0, // scândurile paletului, lemn de brad deschis
  palletBlock: 0xc8aa78, // calupurile, mai închise: se văd golurile pentru furci
  label: 0xffffff,
  unassigned: 0x64748b,

  green: 0x10b981,
  amber: 0xf59e0b,
  red: 0xef4444,
  cyan: 0x0ea5e9,
  selection: 0x0284c7,
  hover: 0x38bdf8,
} as const

// Vopselele reale (RAL), cu stratul „Texturi” (surfaces.ts): desenul CAD are culorile lui, mai vii.
export const RAL = {
  gentianBlue: 0x0e518d, // RAL 5010: stâlpii rafturilor
  pureOrange: 0xf44611, // RAL 2004: grinzile rafturilor
  oxideRed: 0x6d342d, // RAL 3009: containerele maritime uscate (three/cargo)
  lightGrey: 0xc5c7c4, // RAL 7035: prelata semiremorcilor (three/cargo)
} as const

// Tone mapping-ul (ACES) se aplică la sfârșit, pe toată imaginea (render/effects.ts), deci și pe
// fundal și pe ce trebuie să rămână alb. Valorile de mai jos sunt intrările (liniare, peste 1) care
// ies pe ecran cum trebuie; le verifică tests/js/layout.test.js.
export const EXPOSURE = 1.04
/** Fundalul (cerul): pe ecran, exact COLORS.background (#f1f5f9). */
export const BACKGROUND_LINEAR: [number, number, number] = [1.6469, 2.3977, 3.6757]
/** Terenul din jurul halei (hall/floor.ts): pe ecran, exact COLORS.ground (#dde3ea). */
export const GROUND_LINEAR: [number, number, number] = [0.7848, 0.9821, 1.3034]
/** Albul a ce luminează (dispersorul lămpilor): pe ecran, #fafafa. */
export const GLOW_WHITE = 4

// Zonele de pe podea: umplutura, marginile (cele lungi, toate sau niciuna), linia din mijloc
// (căile principale) și plăcuța cu numele (fundal, text).
export const ZONE_STYLES = {
  receiving: { fill: 0xdbeafe, edge: 0x2563eb, edges: 'all', sign: ['#1e3a5f', '#ffffff'] },
  dispatch: { fill: 0xfef3c7, edge: 0xf59e0b, edges: 'all', sign: ['#b45309', '#fffbeb'] },
  staging: { fill: 0xe0e7ff, edge: 0x6366f1, edges: 'all', sign: ['#312e81', '#eef2ff'] },
  charging: { fill: 0xdcfce7, edge: 0x10b981, edges: 'all', sign: ['#065f46', '#ecfdf5'] },
  quarantine: { fill: 0xfee2e2, edge: 0xef4444, edges: 'all', sign: ['#7f1d1d', '#fef2f2'] },
  aisle: { fill: 0xdbe3ec, edge: 0xf59e0b, edges: 'long', sign: ['#1e293b', '#f8fafc'] },
  highway: { fill: 0xdbe3ec, edge: 0xf59e0b, edges: 'long', dashed: true, sign: ['#1e293b', '#f8fafc'] },
  storage: { fill: null, edge: null, edges: 'none', sign: ['#1e293b', '#f8fafc'] },
  custom: { fill: 0xe2e8f0, edge: 0x64748b, edges: 'all', sign: ['#334155', '#f8fafc'] },
} as const

/** Culoarea unei clase de marfă („#2563eb”) ca număr, sau cea neutră. */
export function hexColor(value: number | string | null | undefined, fallback: number = COLORS.unassigned) {
  if (typeof value === 'number') return value
  const match = /^#?([0-9a-f]{6})$/i.exec(value ?? '')
  return match ? Number.parseInt(match[1]!, 16) : fallback
}
