// Un depozit de probă, ca document de configurație: hala de 31,2 × 36,8 m cu 12 rânduri de rafturi
// (6 culoare, câte două rânduri față în față), 6 coloane × 4 niveluri pe rând (288 de locații),
// calea principală, banda cu scanner RFID spre rampa 1, camionul cu pod rulant, 6 stații de
// încărcare și 6 AGV-uri (camionul de la rampă îl pune pagina: showTruck). E aceeași scenă ca
// prototipul NexusWMS (depozit.html), scrisă ca date:
// pagina de probă o desenează, iar editorul o va putea porni de aici.

const AISLES = [5150, 10450, 15750, 21050, 26350, 31650]; // mijlocul culoarelor, pe z (mm)
const ROWS = "ABCDEFGHIJKL";

export const DEMO_CLASSES = [
  { id: "electronice", name: "Electronice", color: "#2563eb", mode: "preferred", prefixes: ["EL-"] },
  { id: "farma", name: "Farma", color: "#0d9488", mode: "exclusive", prefixes: ["PH-"] },
  { id: "industrial", name: "Industrial", color: "#ea580c", mode: "preferred", prefixes: ["IN-"] },
  { id: "retail", name: "Retail", color: "#92400e", mode: "preferred", prefixes: ["RT-"] },
];

// două rânduri pe clasă; ultimele patru, marfă amestecată
const ROW_CLASS = ["electronice", "electronice", "farma", "farma", "industrial", "industrial", "retail", "retail", null, null, null, null];

/** @returns {import("./layout.js").WarehouseLayout} */
export function demoLayout() {
  const racks = [];
  AISLES.forEach((aisle, a) => {
    [-1, 1].forEach((side, s) => {
      const index = a * 2 + s;
      const center = aisle + side * 2100;
      racks.push({
        id: `rack-${ROWS[index]}`,
        row: ROWS[index],
        type: "pallet",
        x: 3200,
        z: center - 500,
        // fața spre culoar; coloana 01 spre calea principală (est)
        rotation: side < 0 ? 180 : 0,
        numbering: side < 0 ? "forward" : "reverse",
        depth: 1000,
        height: 5050,
        bays: Array.from({ length: 6 }, () => ({ width: 1800 })),
        levels: [140, 1340, 2540, 3740].map((elevation) => ({ elevation })),
        storageClass: ROW_CLASS[index],
      });
    });
  });

  return {
    version: 1,
    building: { length: 31200, width: 36800, height: 7400, columnSpacing: 7700, purlinSpacing: 9100 },
    storageClasses: DEMO_CLASSES,
    racks,
    zones: [
      { id: "storage", kind: "storage", name: "ZONA RAFTURI • A–L", x: 2600, z: 1800, length: 11400, width: 33200, label: { x: 8500, z: 35600 } },
      { id: "highway", kind: "highway", x: 14650, z: 1800, length: 3600, width: 33200 },
      ...AISLES.map((aisle, i) => ({ id: `aisle-${i + 1}`, kind: "aisle", x: 2600, z: aisle - 1100, length: 11800, width: 2200 })),
      { id: "dropoff", kind: "aisle", x: 17800, z: 17300, length: 2200, width: 2200 },
      { id: "charging", kind: "charging", name: "STAȚII ÎNCĂRCARE AGV", x: 18600, z: 20900, length: 3400, width: 12600, label: { x: 20300, z: 34400 } },
    ],
    docks: [
      { id: "dock-1", number: 1, wall: "E", offset: 18400, width: 3500, floorLabel: "RAMPA 01 • AUTO-LOAD" },
    ],
    equipment: [
      {
        id: "conveyor-1",
        kind: "conveyor",
        name: "BANDĂ & SCANNER RFID",
        x: 19450,
        z: 18400,
        rotation: 0,
        length: 11750,
        width: 1180,
        height: 1200,
        sensors: [1400, 10800],
        rfid: { at: 5850, name: "RFID-01" },
        bridge: true,
      },
      ...[22200, 24200, 26200, 28200, 30200, 32200].map((z, i) => ({ id: `charger-${i + 1}`, kind: "charger", name: `CH-0${i + 1}`, x: 21100, z })),
      ...AISLES.map((aisle, i) => ({ id: `agv-${i + 1}`, kind: "agv", name: `AGV-0${i + 1}`, x: 13700 - (i % 3) * 1600, z: aisle, rotation: 180 })),
    ],
  };
}

/**
 * Stoc de probă: cam 84% din locații ocupate, cu culoarea clasei rândului (pe rândurile cu marfă
 * amestecată, o clasă la întâmplare) și câteva locații blocate.
 */
export function demoStock(layout, slots, random = Math.random) {
  const classes = new Map(layout.storageClasses.map((c) => [c.id, c]));
  const rowClass = new Map(layout.racks.map((rack) => [rack.id, rack.storageClass]));
  const occupied = [];
  const blocked = [];
  for (const slot of slots) {
    if (random() < 0.015) {
      blocked.push(slot.code);
      continue;
    }
    if (random() > 0.84) continue;
    const own = classes.get(rowClass.get(slot.rack));
    const any = layout.storageClasses[Math.floor(random() * layout.storageClasses.length)];
    occupied.push({ code: slot.code, storageClass: (own ?? any).id, color: (own ?? any).color });
  }
  return { occupied, blocked };
}
