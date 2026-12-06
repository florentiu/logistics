import type { Equipment, StorageClass, WarehouseLayout } from '../api/generated.ts'
import type { EquipmentOptions, Layout, Slot } from '../warehouse/layout.ts'

// Depozite de probă, ca documente de configurație, pentru pagina de probă a scenei (dev/depozit-3d.ts): hala de
// 31,2 × 36,8 m cu 12 rânduri de rafturi (6 culoare, câte două rânduri față în față), 6 coloane × 4 niveluri pe rând
// (288 de locații), calea principală, banda cu scanner RFID spre rampa 1, 6 stații de încărcare și 6 AGV-uri (camionul
// de la rampă îl pune pagina: showTruck); și unul mic, cu toate felurile de raft.

const AISLES = [5150, 10450, 15750, 21050, 26350, 31650] // mijlocul culoarelor, pe z (mm)
const ROWS = 'ABCDEFGHIJKL'

const DEMO_CLASSES: StorageClass[] = [
  { id: 'electronice', name: 'Electronice', color: '#2563eb', mode: 'preferred', prefixes: ['EL-'] },
  { id: 'farma', name: 'Farma', color: '#0d9488', mode: 'exclusive', prefixes: ['PH-'] },
  { id: 'industrial', name: 'Industrial', color: '#ea580c', mode: 'preferred', prefixes: ['IN-'] },
  { id: 'retail', name: 'Retail', color: '#92400e', mode: 'preferred', prefixes: ['RT-'] },
]

// două rânduri pe clasă; ultimele patru, marfă amestecată
const ROW_CLASS = ['electronice', 'electronice', 'farma', 'farma', 'industrial', 'industrial', 'retail', 'retail', null, null, null, null]

export function demoLayout(): WarehouseLayout {
  const racks = AISLES.flatMap((aisle, a) =>
    [-1, 1].map((side, s) => {
      const index = a * 2 + s
      const center = aisle + side * 2100
      return {
        id: `rack-${ROWS[index]}`,
        row: ROWS[index],
        type: 'pallet',
        x: 3200,
        z: center - 500,
        // fața spre culoar; coloana 01 spre calea principală (est)
        rotation: side < 0 ? 180 : 0,
        numbering: side < 0 ? 'forward' : 'reverse',
        depth: 1000,
        height: 5050,
        bays: Array.from({ length: 6 }, () => ({ width: 1800 })),
        levels: [140, 1340, 2540, 3740].map((elevation) => ({ elevation })),
        storageClass: ROW_CLASS[index],
      }
    }),
  )
  // opțiunile desenului (banda: lungimea, senzorii, scannerul) sunt ale echipamentului, ca în document
  const equipment: (Equipment & EquipmentOptions)[] = [
    {
      id: 'conveyor-1',
      kind: 'conveyor',
      name: 'BANDĂ & SCANNER RFID',
      x: 19450,
      z: 18400,
      rotation: 0,
      length: 11750,
      width: 1180,
      height: 1200,
      sensors: [1400, 10800],
      rfid: { at: 5850, name: 'RFID-01' },
      bridge: true,
    },
    ...[22200, 24200, 26200, 28200, 30200, 32200].map((z, i) => ({ id: `charger-${i + 1}`, kind: 'charger', name: `CH-0${i + 1}`, x: 21100, z })),
    ...AISLES.map((aisle, i) => ({ id: `agv-${i + 1}`, kind: 'agv', name: `AGV-0${i + 1}`, x: 13700 - (i % 3) * 1600, z: aisle, rotation: 180 })),
  ]

  return {
    version: 1,
    building: { length: 31200, width: 36800, height: 7400, columnSpacing: 7700, purlinSpacing: 9100 },
    storageClasses: DEMO_CLASSES,
    racks,
    zones: [
      { id: 'storage', kind: 'storage', name: 'ZONA RAFTURI • A–L', x: 2600, z: 1800, length: 11400, width: 33200, label: { x: 8500, z: 35600 } },
      { id: 'highway', kind: 'highway', x: 14650, z: 1800, length: 3600, width: 33200 },
      ...AISLES.map((aisle, i) => ({ id: `aisle-${i + 1}`, kind: 'aisle', x: 2600, z: aisle - 1100, length: 11800, width: 2200 })),
      { id: 'dropoff', kind: 'aisle', x: 17800, z: 17300, length: 2200, width: 2200 },
      {
        id: 'charging',
        kind: 'charging',
        name: 'STAȚII ÎNCĂRCARE AGV',
        x: 18600,
        z: 20900,
        length: 3400,
        width: 12600,
        label: { x: 20300, z: 34400 },
      },
    ],
    docks: [{ id: 'dock-1', number: 1, wall: 'E', offset: 18400, width: 3500, floorLabel: 'RAMPA 01 • AUTO-LOAD' }],
    equipment,
  }
}

/** O locație ocupată din stocul de probă: clasa mărfii (numele ei apare la clic) și culoarea ei. */
export type DemoStock = { occupied: { code: string; storageClass: string; color: string }[]; blocked: string[] }

/**
 * Stoc de probă: cam 84% din locații ocupate, cu culoarea clasei rândului (pe rândurile cu marfă amestecată, o clasă
 * la întâmplare) și câteva locații blocate. `random`: numerele la întâmplare (cu o sămânță, același stoc de fiecare dată).
 */
export function demoStock(layout: Layout, slots: Slot[], random: () => number = Math.random): DemoStock {
  const classes = new Map(layout.storageClasses.map((c) => [c.id, c]))
  const rowClass = new Map(layout.racks.map((rack) => [rack.id, rack.storageClass]))
  const occupied: DemoStock['occupied'] = []
  const blocked: string[] = []
  for (const slot of slots) {
    if (random() < 0.015) {
      blocked.push(slot.code)
      continue
    }
    if (random() > 0.84) continue
    const ownId = rowClass.get(slot.rack)
    const chosen = (ownId ? classes.get(ownId) : undefined) ?? layout.storageClasses[Math.floor(random() * layout.storageClasses.length)]
    occupied.push({ code: slot.code, storageClass: chosen.id, color: chosen.color })
  }
  return { occupied, blocked }
}

/** Măsurile depozitului generat (mm): rafturile ca în demo, culoarele, blocurile și marginea de la pereți. */
const SCALE = { bays: 6, bayWidth: 1800, depth: 1000, height: 5050, aisle: 3000, cross: 4000, pairsPerBlock: 20, margin: 4000 }

/**
 * Un depozit mare, generat, pentru măsurat desenul (pagina de probă, ?racks=N): N rânduri de paletizare ca în demo
 * (6 coloane × 4 niveluri), câte două spate în spate, cu culoarul de 3 m din fața fiecărei perechi marcat pe podea, ca
 * la rândurile generate din editor; după fiecare 20 de perechi, un culoar transversal de 4 m. Blocurile umplu o hală
 * cam pătrată. Codurile rândurilor sunt numărul lor în baza 36 (0000, 0001, …), cum cer regulile.
 */
export function scaleLayout(rows: number): WarehouseLayout {
  const { bays, bayWidth, depth, aisle, cross, pairsPerBlock, margin } = SCALE
  const length = bays * bayWidth
  const pairPitch = 2 * depth + aisle
  const step = { x: length + cross, z: pairsPerBlock * pairPitch + cross }
  const pairs = Math.ceil(rows / 2)
  const blocks = Math.ceil(pairs / pairsPerBlock)
  const across = Math.max(1, Math.round(Math.sqrt((blocks * step.z) / step.x))) // blocuri pe x, cât hala să fie cam pătrată
  const down = Math.ceil(blocks / across)

  /** Colțul de nord-vest al perechii: rândul din față (spre nord), apoi cel din spate (spre sud). */
  const pairCorner = (pair: number) => {
    const block = Math.floor(pair / pairsPerBlock)
    return { x: margin + (block % across) * step.x, z: margin + Math.floor(block / across) * step.z + (pair % pairsPerBlock) * pairPitch }
  }
  const racks = Array.from({ length: rows }, (_, i) => {
    const { x, z } = pairCorner(Math.floor(i / 2))
    const back = i % 2 === 1
    return {
      id: `rack-${i + 1}`,
      row: i.toString(36).toUpperCase().padStart(4, '0'),
      type: 'pallet',
      x,
      z: back ? z + depth : z,
      rotation: back ? 180 : 0, // fața spre culoar: cel din față spre nord, cel din spate spre sud
      numbering: 'forward',
      depth,
      height: SCALE.height,
      bays: Array.from({ length: bays }, () => ({ width: bayWidth })),
      levels: [140, 1340, 2540, 3740].map((elevation) => ({ elevation })),
      storageClass: null,
    }
  })
  // culoarul de după fiecare pereche și, la începutul fiecărui bloc, cel din fața primului rând
  const zones = Array.from({ length: pairs }, (_, pair) => {
    const { x, z } = pairCorner(pair)
    const after = { id: `aisle-${pair + 1}`, kind: 'aisle', x, z: z + 2 * depth, length, width: aisle }
    return pair % pairsPerBlock === 0 ? [{ ...after, id: `aisle-${pair + 1}-start`, z: z - aisle }, after] : [after]
  }).flat()

  return {
    version: 1,
    building: { length: 2 * margin + across * step.x - cross, width: 2 * margin + down * step.z - cross, height: 7400 },
    storageClasses: DEMO_CLASSES,
    racks,
    zones,
    docks: [],
    equipment: [],
  }
}

/**
 * Stocul depozitului generat: `count` locații ocupate (cel mult toate), răspândite egal printre ele, cu clasele de
 * marfă pe rând; aceleași la fiecare încărcare, ca măsurătorile să se poată compara.
 */
export function scaleStock(layout: Layout, slots: Slot[], count: number): DemoStock {
  const n = Math.min(count, slots.length)
  const occupied = Array.from({ length: n }, (_, i) => {
    const slot = slots[Math.floor((i * slots.length) / n)]
    const chosen = layout.storageClasses[i % layout.storageClasses.length]
    return { code: slot.code, storageClass: chosen.id, color: chosen.color }
  })
  return { occupied, blocked: [] }
}

/**
 * Un depozit mic cu toate felurile de raft (rack-types.ts), pentru pagina de probă (?types=1): paletizare (A) spate în
 * spate cu polițe (B), consolă (C) peste culoar și stivuire la sol pe două rânduri de paleți în adâncime (D), cu
 * rampa 1 pe est.
 */
export function typesLayout(): WarehouseLayout {
  const bays = (count: number, width: number) => Array.from({ length: count }, () => ({ width }))
  const levels = (...elevations: number[]) => elevations.map((elevation) => ({ elevation }))
  return {
    version: 1,
    building: { length: 30000, width: 20000, height: 7000, columnSpacing: 7700, purlinSpacing: 9100 },
    storageClasses: DEMO_CLASSES,
    racks: [
      {
        id: 'rack-A',
        row: 'A',
        type: 'pallet',
        x: 2000,
        z: 3000,
        rotation: 0,
        numbering: 'forward',
        depth: 1100,
        height: 4650,
        bays: bays(5, 1800),
        levels: levels(150, 1650, 3150),
        storageClass: 'industrial',
      },
      {
        id: 'rack-B',
        row: 'B',
        type: 'shelf',
        x: 2000,
        z: 4200,
        rotation: 180,
        numbering: 'reverse',
        depth: 600,
        height: 2500,
        bays: bays(9, 1000),
        levels: levels(100, 500, 900, 1300, 1700, 2100),
        storageClass: 'electronice',
      },
      {
        id: 'rack-C',
        row: 'C',
        type: 'cantilever',
        x: 2000,
        z: 7300,
        rotation: 0,
        numbering: 'forward',
        depth: 1200,
        height: 3500,
        bays: bays(6, 1500),
        levels: levels(300, 1100, 1900, 2700),
        storageClass: null,
      },
      {
        id: 'rack-D',
        row: 'D',
        type: 'floor',
        x: 14000,
        z: 3000,
        rotation: 0,
        numbering: 'forward',
        depth: 2400,
        height: 3900,
        bays: bays(6, 1300),
        levels: levels(0, 1300, 2600),
        storageClass: 'retail',
      },
    ],
    zones: [
      { id: 'aisle-1', kind: 'aisle', x: 2000, z: 500, length: 9000, width: 2500 },
      { id: 'aisle-2', kind: 'aisle', x: 2000, z: 4800, length: 9000, width: 2500 },
      { id: 'aisle-3', kind: 'aisle', x: 14000, z: 500, length: 7800, width: 2500 },
      { id: 'receiving', kind: 'receiving', name: 'RECEPȚIE', x: 23000, z: 11000, length: 5000, width: 6000 },
    ],
    docks: [{ id: 'dock-1', number: 1, wall: 'E', offset: 14000, width: 3500 }],
    equipment: [],
  }
}
