import * as THREE from 'three'
import { SOFT_EDGES, bake, type Kit } from '../core/kit.ts'
import { floorLabel, signBox } from '../core/text.ts'
import { COLORS } from '../core/palette.ts'
import { redraw } from '../../redraw.ts'

// O bandă transportoare: cadrul, banda cu lamele care se mișcă, rolele, ghidajele galbene și
// picioarele; portalurile cu senzori (girofar verde / galben), scannerul RFID cu perdeaua laser și,
// la capăt, podul telescopic care intră în camion. În sistemul ei, marfa merge spre +x, de la
// x = 0 la x = length, cu suprafața benzii la height.

/** n valori egal depărtate între a și b. */
const spread = (a: number, b: number, n: number) => Array.from({ length: n }, (_, i) => (n === 1 ? (a + b) / 2 : a + ((b - a) * i) / (n - 1)))

/**
 * Măsurile în m; sensors și rfid.at: unde sunt portalurile, de la începutul benzii (rfid null: fără scanner); bridge:
 * podul telescopic; label: numele scris pe podea, lângă bandă.
 */
export type ConveyorOptions = {
  length?: number
  width?: number
  height?: number
  sensors?: number[]
  rfid?: { at: number; name?: string } | null
  bridge?: boolean
  label?: string
}

export function createConveyor(
  kit: Kit,
  {
    length = 11.75,
    width = 1.18,
    height = 1.2,
    sensors = [1.4, length - 0.95],
    rfid = { at: length / 2, name: 'RFID-01' },
    bridge = true,
    label = '',
  }: ConveyorOptions = {},
) {
  const group = new THREE.Group()
  const entity: { type: 'conveyor'; id?: string } = { type: 'conveyor' }
  group.userData = { entity }
  const body = new THREE.Group()
  const center = length / 2
  const at = <T extends THREE.Object3D>(parent: THREE.Object3D, mesh: T, x: number, y: number, z = 0) => {
    mesh.position.set(x, y, z)
    parent.add(mesh)
    return mesh
  }

  at(body, kit.mesh(kit.box(length, 0.18, width), COLORS.steelLight, { surface: 'paint' }), center, height - 0.11)
  at(body, kit.mesh(kit.box(length - 0.1, 0.03, width - 0.16), COLORS.beltSurface, { edges: 0, surface: 'rubber' }), center, height - 0.015)

  // lamelele care se mișcă (advance)
  const slats: THREE.Mesh[] = []
  const slatMaterial = kit.material(COLORS.beltSlat, { roughness: 0.8, surface: 'rubber' })
  const slatCount = Math.max(4, Math.round(length * 2.55))
  for (let i = 0; i < slatCount; i++) {
    const slat = kit.mesh(kit.box(0.08, 0.02, width - 0.18), slatMaterial, { edges: SOFT_EDGES, castShadow: false })
    slat.userData.live = true
    at(group, slat, 0.15 + (i / slatCount) * (length - 0.25), height - 0.004)
    slats.push(slat)
  }

  const rollers: THREE.Mesh[] = []
  for (const x of spread(0.1, length - 0.05, Math.max(2, Math.ceil(length / 3) + 1))) {
    const roller = kit.mesh(kit.cylinder(0.11, 0.11, width - 0.12, 12, 'z'), COLORS.steelDark, { surface: 'aluminium' })
    roller.userData.live = true
    at(group, roller, x, height - 0.11)
    rollers.push(roller)
  }

  for (const z of [-width / 2 + 0.03, width / 2 - 0.03]) {
    at(body, kit.mesh(kit.box(length - 1.25, 0.12, 0.05), COLORS.accentYellow, { surface: 'paint' }), center + 0.625, height + 0.08, z)
  }

  const leg = height - 0.2
  for (const x of spread(0.55, length - 0.7, Math.max(2, Math.ceil(length / 3) + 1))) {
    for (const z of [-width / 2 + 0.12, width / 2 - 0.12]) {
      at(body, kit.mesh(kit.box(0.12, leg, 0.12), COLORS.steelDark, { surface: 'paint' }), x, leg / 2, z)
      at(body, kit.mesh(kit.box(0.24, 0.04, 0.24), COLORS.steelLight, { surface: 'paint' }), x, 0.02, z)
    }
    at(body, kit.mesh(kit.box(0.08, 0.08, width - 0.2), COLORS.steelDark, { surface: 'paint' }), x, 0.35)
  }

  // portalurile cu senzori
  const lights = sensors.map((x) => {
    for (const z of [-width / 2 - 0.06, width / 2 + 0.06])
      at(body, kit.mesh(kit.box(0.11, 1.55, 0.11), COLORS.steelDark, { surface: 'paint' }), x, height + 0.65, z)
    at(body, kit.mesh(kit.box(0.13, 0.13, width + 0.24), COLORS.steelDark, { surface: 'paint' }), x, height + 1.45)
    const light = kit.material(COLORS.green, { emissive: true, emissiveIntensity: 0.7, roughness: 0.3, live: true })
    at(group, new THREE.Mesh(kit.cylinder(0.07, 0.07, 0.18, 12), light), x, height + 1.6)
    return light
  })

  // scannerul RFID, cu perdeaua laser care se aprinde la fiecare citire
  let scanner: { beacon: THREE.MeshStandardMaterial; laser: THREE.MeshBasicMaterial } | null = null
  if (rfid) {
    for (const z of [-width / 2 - 0.1, width / 2 + 0.1])
      at(body, kit.mesh(kit.box(0.22, 1.85, 0.16), COLORS.cabBlue, { surface: 'paint' }), rfid.at, height + 0.8, z)
    at(body, kit.mesh(kit.box(0.48, 0.28, width + 0.38), COLORS.cabBlue, { surface: 'paint' }), rfid.at, height + 1.72)
    const sign = signBox(kit, rfid.name ?? 'RFID', [0.5, 0.2, 0.7], { background: '#0f172a', color: '#38bdf8' })
    at(body, sign, rfid.at, height + 1.72, width / 2 + 0.2)
    const beacon = kit.material(COLORS.cyan, { emissive: true, emissiveIntensity: 0.65, live: true })
    at(group, new THREE.Mesh(kit.cylinder(0.08, 0.08, 0.16, 12), beacon), rfid.at, height + 1.94)
    const laser = new THREE.MeshBasicMaterial({ color: 0x0ea5e9, transparent: true, opacity: 0.12, side: THREE.DoubleSide, depthWrite: false })
    laser.userData.owned = true
    const curtain = new THREE.Mesh(new THREE.PlaneGeometry(width - 0.12, 1.45), laser)
    curtain.geometry.userData.owned = true
    curtain.userData.live = true
    curtain.rotation.y = Math.PI / 2
    at(group, curtain, rfid.at, height + 0.78)
    scanner = { beacon, laser }
  }

  // podul telescopic de la capăt, spre camion
  let telescope: THREE.Group | null = null
  const bridgeSlats: THREE.Mesh[] = []
  if (bridge) {
    const tele = new THREE.Group()
    tele.userData.live = true
    const span = 1.65
    at(tele, kit.mesh(kit.box(span, 0.12, width - 0.14), COLORS.accentOrange, { surface: 'paint' }), 0, height - 0.07)
    at(tele, kit.mesh(kit.box(span - 0.08, 0.025, width - 0.24), COLORS.beltSurface, { edges: 0, surface: 'rubber' }), 0, height - 0.005)
    for (let i = 0; i < 5; i++) {
      bridgeSlats.push(
        at(
          tele,
          kit.mesh(kit.box(0.07, 0.015, width - 0.26), COLORS.beltSlat, { edges: SOFT_EDGES, castShadow: false, surface: 'rubber' }),
          -0.72 + i * 0.36,
          height + 0.002,
        ),
      )
    }
    at(tele, kit.mesh(kit.box(0.05, 0.16, width - 0.24), COLORS.accentYellow, { surface: 'paint' }), span / 2 - 0.04, height + 0.08)
    group.add(tele)
    telescope = tele
  }

  if (label) {
    const tag = floorLabel(kit, label, { x: center, z: -width / 2 - 1.6, background: '#1e3a5f', color: '#ffffff' })
    tag.userData.live = true
    group.add(tag)
  }

  group.add(bake(body))

  const setLight = (material: THREE.MeshStandardMaterial, hex: number) => {
    material.color.setHex(hex)
    material.emissive.setHex(hex)
  }

  /** Podul telescopic: 0 = retras, 1 = întins în camion. */
  function setBridge(progress: number) {
    if (!telescope) return
    telescope.position.x = length - 0.65 + progress * 1.5
    redraw(group)
  }
  setBridge(1)

  return {
    group,
    entity,
    length,
    height,
    /** Mută banda (lamelele, rolele, și podul dacă e întins) cu distanța dată (m). */
    advance(distance: number, { bridgeMoving = false }: { bridgeMoving?: boolean } = {}) {
      for (const slat of slats) {
        slat.position.x += distance
        if (slat.position.x > length - 0.05) slat.position.x -= length - 0.2
      }
      for (const roller of rollers) roller.rotation.z -= distance / 0.11
      if (bridgeMoving) {
        for (const slat of bridgeSlats) {
          slat.position.x += distance
          if (slat.position.x > 0.78) slat.position.x -= 1.56
        }
      }
      redraw(group)
    },
    /** Girofarul unui portal: true = verde (liber), false = galben (așteaptă). */
    setSensor(index: number, free: boolean) {
      const light = lights[index]
      if (!light) return
      setLight(light, free ? COLORS.green : COLORS.amber)
      redraw(group)
    },
    /** Perdeaua RFID: aprinsă (roșu) la o citire, apoi înapoi albastră. */
    setScanning(on: boolean) {
      if (!scanner) return
      scanner.laser.color.setHex(on ? 0xef4444 : 0x0ea5e9)
      scanner.laser.opacity = on ? 0.55 : 0.12
      setLight(scanner.beacon, on ? 0xef4444 : COLORS.cyan)
      redraw(group)
    },
    setBridge,
  }
}
