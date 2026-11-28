import { createAgv, createCharger } from './agv.ts'
import { createConveyor } from './conveyor.ts'
import { createTruck } from './truck.ts'
import { MM } from '../../../warehouse/layout.ts'

// Echipamentele care se pot așeza pe hală, după cheia lor din document (equipment[].kind).
// Fiecare face piesa din opțiunile din document (măsurile în mm) și întoarce { group, … }:
// scena o așază la (x, z) cu rotația dată; restul (animațiile) e al paginii.
// Un fel nou de echipament: registerEquipment("raft-mobil", (kit, item) => ({ group })).

const registry = new Map()

export function registerEquipment(kind, factory) {
  registry.set(kind, factory)
}

export function equipmentFactory(kind) {
  return registry.get(kind) ?? null
}

export const equipmentKinds = () => [...registry.keys()]

registerEquipment('conveyor', (kit, item) =>
  createConveyor(kit, {
    length: (item.length ?? 11750) * MM,
    width: (item.width ?? 1180) * MM,
    height: (item.height ?? 1200) * MM,
    sensors: item.sensors?.map((at) => at * MM),
    rfid: item.rfid === false ? null : { at: (item.rfid?.at ?? (item.length ?? 11750) / 2) * MM, name: item.rfid?.name ?? 'RFID-01' },
    bridge: item.bridge ?? false,
    label: item.name ?? '',
  }),
)

registerEquipment('charger', (kit) => createCharger(kit))

registerEquipment('agv', (kit, item) => createAgv(kit, { code: item.name ?? '' }))

registerEquipment('truck', (kit, item) => createTruck(kit, { gantry: item.gantry ?? false }))
