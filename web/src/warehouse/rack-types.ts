import type { RackLevel } from '../api/generated.ts'

// Felurile de raft (rack.type): numele, măsurile cu care pornește un raft nou de felul ăsta și cum se numesc câmpurile
// lui în editor. Fără three.js: le folosesc documentul, regulile, editorul și scena. Aceleași chei are serverul
// (Rack.Types în Logistics.Domain.Warehouse.Layout), iar regulile fiecărui fel sunt în LayoutValidator.
//
// La toate felurile, locațiile sunt la fel: rândul, coloana și nivelul (A-01-1). Ce diferă e desenul și ce înseamnă
// măsurile:
//  - pallet: raft de paletizare, cu grinzi; nivelurile sunt grinzile;
//  - shelf: raft cu polițe, pentru colete și marfă mică; nivelurile sunt polițele;
//  - floor: stivuire la sol, fără structură; coloanele sunt locurile marcate pe podea, iar nivelurile, paleții puși
//    unul peste altul (primul pe podea);
//  - cantilever: consolă, pentru marfă lungă (țevi, profile, plăci): stâlpii sunt în spate, iar brațele ies spre
//    culoar; nivelurile sunt brațele. Pe ambele părți: o pereche spate în spate.

export type RackType = {
  label: string
  /** Ce e, pentru editor. */
  note: string
  /** Măsurile unui raft nou (mm). */
  preset: { depth: number; bay: number; firstLevel: number; pitch: number; levels: number }
  /** Cât rămâne deasupra ultimului nivel, cel puțin (mm). */
  headroom: number
  /** Numele câmpurilor în editor (null: câmpul nu există). */
  fields: Record<'depth' | 'bayWidth' | 'bays' | 'levels' | 'pitch' | 'firstLevel' | 'height', string | null>
}

export const RACK_TYPES = {
  pallet: {
    label: 'Paletizare',
    note: 'Raft cu grinzi, pentru paleți: o locație pe coloană și nivel.',
    preset: { depth: 1100, bay: 1800, firstLevel: 150, pitch: 1500, levels: 4 },
    headroom: 500,
    fields: {
      depth: 'Adâncimea raftului',
      bayWidth: 'Lățimea unei coloane',
      bays: 'Coloane',
      levels: 'Niveluri',
      pitch: 'Între niveluri',
      firstLevel: 'Primul nivel, de la podea',
      height: 'Înălțimea stâlpilor',
    },
  },
  shelf: {
    label: 'Polițe',
    note: 'Raft cu polițe, pentru colete și marfă mică: o locație pe coloană și poliță.',
    preset: { depth: 600, bay: 1000, firstLevel: 100, pitch: 400, levels: 6 },
    headroom: 100,
    fields: {
      depth: 'Adâncimea polițelor',
      bayWidth: 'Lățimea unei coloane',
      bays: 'Coloane',
      levels: 'Polițe',
      pitch: 'Între polițe',
      firstLevel: 'Prima poliță, de la podea',
      height: 'Înălțimea stâlpilor',
    },
  },
  floor: {
    label: 'Stivuire la sol',
    note: 'Fără raft: locurile sunt marcate pe podea, iar nivelurile sunt paleții puși unul peste altul.',
    preset: { depth: 1200, bay: 1300, firstLevel: 0, pitch: 1300, levels: 3 },
    headroom: 100,
    fields: {
      depth: 'Adâncimea locului',
      bayWidth: 'Lățimea unui loc',
      bays: 'Locuri',
      levels: 'Paleți unul peste altul',
      pitch: 'Înălțimea unui palet',
      firstLevel: null,
      height: 'Înălțimea stivei',
    },
  },
  cantilever: {
    label: 'Consolă',
    note: 'Pentru marfă lungă (țevi, profile, plăci): brațele ies din stâlpi spre culoar. Pe ambele părți: o pereche spate în spate.',
    preset: { depth: 1000, bay: 1500, firstLevel: 300, pitch: 800, levels: 4 },
    headroom: 300,
    fields: {
      depth: 'Lungimea brațelor',
      bayWidth: 'Între stâlpi',
      bays: 'Coloane',
      levels: 'Niveluri de brațe',
      pitch: 'Între brațe',
      firstLevel: 'Primul braț, de la podea',
      height: 'Înălțimea stâlpilor',
    },
  },
} satisfies Record<string, RackType>

export type RackTypeKey = keyof typeof RACK_TYPES

export const rackTypes = Object.keys(RACK_TYPES) as RackTypeKey[]

const isRackType = (type: string | undefined): type is RackTypeKey => type !== undefined && Object.hasOwn(RACK_TYPES, type)

/** Felul raftului (cel de paletizare, dacă lipsește sau nu e cunoscut). */
export function rackTypeOf(rack: { type?: string } | null | undefined): RackType {
  const type = rack?.type
  return isRackType(type) ? RACK_TYPES[type] : RACK_TYPES.pallet
}

/** Înălțimea stâlpilor (sau a stivei) pentru niveluri: ultimul nivel plus cât îi trebuie deasupra. */
export function heightFor(type: string, levels: RackLevel[], pitch: number) {
  const top = levels.at(-1)?.elevation ?? 0
  return top + Math.max(rackTypeOf({ type }).headroom, pitch)
}
