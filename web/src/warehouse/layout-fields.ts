import type { Cell, RackLevel } from '../api/generated.ts'
import type { Layout, LayoutRack } from './layout.ts'
import {
  baysOf,
  keepLevel,
  levelsOf,
  numberingFor,
  retypeRack,
  rotateRack,
  updateDock,
  updateEquipment,
  updateRack,
  updateZone,
  type Picked,
} from './layout-edit.ts'
import { heightFor, rackTypeOf } from './rack-types.ts'

// Panoul de proprietăți al editorului Configurației: ce scrie omul într-un câmp devine un document nou (fieldChange),
// ca o schimbare de anulat. Câmpurile au numele lor („building.length”, „levels”, „bay.3”, „class.prefixes”); măsurile
// se scriu în metri (și cu virgulă), documentul le ține în mm, întregi. O valoare de nefolosit (gol, nu e număr) nu
// schimbă nimic (null).

/**
 * Ce a scris omul: câmpul, valoarea, cum e în câmp, și, la câmpurile unei clase de marfă („class.*”), clasa (id-ul).
 */
export type FieldInput = { field: string; value: string; owner?: string }

/** Metrii scriși (și cu virgulă), în mm; null dacă nu e un număr. */
function mmOf(value: string) {
  const number = Number(value.replace(',', '.'))
  return value.trim() === '' || !Number.isFinite(number) ? null : Math.round(number * 1000)
}

/** Un număr întreg scris; null dacă nu e. */
function intOf(value: string) {
  const number = Number(value)
  return value.trim() === '' || !Number.isInteger(number) ? null : number
}

/** Nivelul fără cheia dată, dacă `drop` (un nivel fără clasă sau sarcină proprie e „ca rândul”). */
function without(level: RackLevel, key: 'storageClass' | 'maxLoad', drop: boolean): RackLevel {
  if (!drop) return level
  const { [key]: _, ...rest } = level
  return rest
}

/** Măsurile unui raft care se scriu direct (mm). */
const RACK_MEASURES = ['x', 'z', 'depth', 'height'] as const
const ZONE_MEASURES = ['x', 'z', 'length', 'width'] as const
const DOCK_MEASURES = ['offset', 'width'] as const
const EQUIPMENT_MEASURES = ['x', 'z', 'length'] as const

const isOneOf = <T extends string>(list: readonly T[], value: string): value is T => (list as readonly string[]).includes(value)

/** Documentul după ce omul a scris în câmpul dat, pentru elementele alese; null dacă valoarea nu e de folosit. */
export function fieldChange(layout: Layout, picked: Picked[], { field, value, owner }: FieldInput): Layout | null {
  if (field.startsWith('building.') || field === 'minAisle') {
    const mm = mmOf(value)
    if (mm === null) return null
    return field === 'minAisle' ? { ...layout, minAisle: mm } : { ...layout, building: { ...layout.building, [field.slice(9)]: mm } }
  }

  if (field.startsWith('class.')) {
    const key = field.slice(6)
    const list = (text: string) =>
      text
        .split(key === 'products' ? /\n/ : /[,;\s]+/)
        .map((part) => part.trim())
        .filter(Boolean)
    const change = key === 'prefixes' || key === 'products' ? { [key]: list(value) } : { [key]: value }
    return { ...layout, storageClasses: layout.storageClasses.map((c) => (c.id === owner ? { ...c, ...change } : c)) }
  }

  if (field === 'bulkClass') {
    if (value === '*') return null // „—”: clasele rămân cum sunt
    const ids = new Set(picked.flatMap((p) => (p.kind === 'rack' ? [p.item.id] : [])))
    return { ...layout, racks: layout.racks.map((rack) => (ids.has(rack.id) ? { ...rack, storageClass: value || null } : rack)) }
  }

  if (picked.length !== 1) return null
  const [only] = picked

  if (only.kind === 'rack') return rackChange(layout, only.item, field, value)

  if (only.kind === 'zone') {
    if (field === 'kind' || field === 'name') return updateZone(layout, only.item.id, () => ({ [field]: value }))
    const mm = mmOf(value)
    return mm === null || !isOneOf(ZONE_MEASURES, field) ? null : updateZone(layout, only.item.id, () => ({ [field]: mm }))
  }

  if (only.kind === 'dock') {
    if (field === 'number') {
      const number = intOf(value)
      return number === null ? null : updateDock(layout, only.item.id, () => ({ number }))
    }
    if (field === 'wall') return updateDock(layout, only.item.id, () => ({ wall: value }))
    if (field === 'name' || field === 'floorLabel') return updateDock(layout, only.item.id, () => ({ [field]: value || null }))
    const mm = mmOf(value)
    return mm === null || !isOneOf(DOCK_MEASURES, field) ? null : updateDock(layout, only.item.id, () => ({ [field]: mm }))
  }

  if (field === 'kind' || field === 'name') return updateEquipment(layout, only.item.id, () => ({ [field]: value }))
  if (field === 'rotation') return updateEquipment(layout, only.item.id, () => ({ rotation: Number(value) }))
  const mm = mmOf(value)
  return mm === null || !isOneOf(EQUIPMENT_MEASURES, field) ? null : updateEquipment(layout, only.item.id, () => ({ [field]: mm }))
}

/** Un câmp al raftului ales: felul, rândul, clasa, fața, coloana 01, coloanele, nivelurile, sarcina, măsurile. */
function rackChange(layout: Layout, rack: LayoutRack, field: string, value: string): Layout | null {
  const set = (change: Partial<LayoutRack>) => updateRack(layout, rack.id, () => change)
  switch (field) {
    case 'type':
      return retypeRack(layout, rack.id, value)
    case 'maxLoad': {
      if (value === '') return set({ maxLoad: null })
      const kg = intOf(value)
      return kg === null ? null : set({ maxLoad: kg })
    }
    case 'row':
      return set({ row: value.trim().toUpperCase() })
    case 'storageClass':
      return set({ storageClass: value || null })
    case 'rotation':
      return rotateRack(layout, rack.id, Number(value) - rack.rotation)
    case 'column01':
      return set({ numbering: numberingFor(rack.rotation, value === 'start' ? 'start' : 'end') })
    case 'bays': {
      const n = intOf(value)
      if (n === null || n < 1) return null
      const width = rack.bays.at(-1)?.width ?? 1800
      return set({ bays: Array.from({ length: n }, (_, i) => rack.bays[i] ?? { width }) })
    }
    case 'bayWidth': {
      const width = mmOf(value)
      return width === null ? null : set({ bays: baysOf(rack.bays.length, width) })
    }
    case 'levels':
    case 'pitch':
    case 'firstLevel': {
      const n = field === 'levels' ? intOf(value) : rack.levels.length
      const elevations = rack.levels.map((l) => l.elevation)
      // la stivuirea la sol, primul palet e pe podea
      const first = rack.type === 'floor' ? 0 : field === 'firstLevel' ? mmOf(value) : (elevations[0] ?? 150)
      const pitch = field === 'pitch' ? mmOf(value) : elevations.length > 1 ? elevations[1] - elevations[0] : rackTypeOf(rack).preset.pitch
      if (n === null || n < 1 || first === null || pitch === null) return null
      const levels = levelsOf(n, first, pitch).map((level, i) => keepLevel(level, rack.levels[i]))
      // stâlpii (stiva) cresc dacă nivelurile trec de ei; la sol, stiva e cât paleții
      const top = heightFor(rack.type, levels, pitch)
      return set({ levels, height: rack.type === 'floor' ? top : Math.max(rack.height, top) })
    }
  }

  // câmpurile unei coloane sau ale unui nivel: „bay.3”, „level.2”, „levelClass.2”, „levelLoad.2”
  const [name, index] = field.split('.')
  const i = Number(index)
  const level = (change: (level: RackLevel) => RackLevel) => set({ levels: rack.levels.map((each, j) => (j === i ? change(each) : each)) })
  switch (name) {
    case 'bay': {
      const width = mmOf(value)
      return width === null ? null : set({ bays: rack.bays.map((bay, j) => (j === i ? { width } : bay)) })
    }
    case 'level': {
      const elevation = mmOf(value)
      return elevation === null ? null : level((each) => ({ ...each, elevation }))
    }
    case 'levelClass':
      return level((each) => without({ ...each, storageClass: value }, 'storageClass', !value))
    case 'levelLoad': {
      const kg = value === '' ? null : intOf(value)
      if (value !== '' && kg === null) return null
      return level((each) => without({ ...each, maxLoad: kg }, 'maxLoad', kg === null))
    }
  }

  const mm = mmOf(value)
  return mm === null || !isOneOf(RACK_MEASURES, field) ? null : set({ [field]: mm })
}

/** Celula apăsată (coloana, nivelul) nu mai e locație, sau e din nou. */
export function toggleCell(layout: Layout, rackId: string, { column, level }: Cell): Layout {
  return updateRack(layout, rackId, (rack) => {
    const off = rack.skip.some((c) => c.column === column && c.level === level)
    return { skip: off ? rack.skip.filter((c) => !(c.column === column && c.level === level)) : [...rack.skip, { column, level }] }
  })
}
