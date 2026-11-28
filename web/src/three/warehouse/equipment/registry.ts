import type { Kit } from '../core/kit.ts'
import { MM, type LayoutEquipment } from '../../../warehouse/layout.ts'
import { createAgv, createCharger } from './agv.ts'
import { createConveyor } from './conveyor.ts'
import { createTruck } from './truck.ts'

// Echipamentele care se pot așeza pe hală, după cheia lor din document (equipment[].kind). Fiecare face piesa din
// opțiunile din document (EquipmentOptions, măsurile în mm) și întoarce { group, entity, … }: scena o așază la
// (x, z) cu rotația dată; restul (animațiile) e al paginii. Un fel nou de echipament e o intrare nouă aici.

const EQUIPMENT = {
  conveyor: (kit: Kit, item: LayoutEquipment) =>
    createConveyor(kit, {
      length: (item.length ?? 11750) * MM,
      width: (item.width ?? 1180) * MM,
      height: (item.height ?? 1200) * MM,
      sensors: item.sensors?.map((at) => at * MM),
      rfid: item.rfid === false ? null : { at: (item.rfid?.at ?? (item.length ?? 11750) / 2) * MM, name: item.rfid?.name ?? 'RFID-01' },
      bridge: item.bridge ?? false,
      label: item.name ?? '',
    }),
  charger: (kit: Kit) => createCharger(kit),
  agv: (kit: Kit, item: LayoutEquipment) => createAgv(kit, { code: item.name ?? '' }),
  truck: (kit: Kit, item: LayoutEquipment) => createTruck(kit, { gantry: item.gantry ?? false }),
}

/** O piesă de echipament, oricare ar fi felul ei. */
export type EquipmentPiece = ReturnType<(typeof EQUIPMENT)[keyof typeof EQUIPMENT]>

/** Cum se desenează un fel de echipament; null pentru unul pe care scena nu-l știe (din altă versiune). */
export function equipmentFactory(kind: string): ((kit: Kit, item: LayoutEquipment) => EquipmentPiece) | null {
  return Object.hasOwn(EQUIPMENT, kind) ? EQUIPMENT[kind as keyof typeof EQUIPMENT] : null
}
