import * as THREE from 'three'
import {
  buildTimeline,
  poseAt,
  type Leg,
  type Plan,
  type Pose,
  type Route,
  type RouteLine,
  type Stop,
  type Timeline,
} from '../../warehouse/pick-route.ts'
import { createKit, owned, release } from './core/kit.ts'
import { COLORS } from './core/palette.ts'
import { sceneText } from './core/text.ts'
import { createAgv } from './equipment/agv.ts'
import { redraw } from '../redraw.ts'
import type { WarehouseView } from './view.ts'

// Simularea culegerii în scena depozitului (view.ts): traseul pe podea (o bandă cu săgeți în sensul
// mersului), opririle numerotate, locația de la oprirea de acum încadrată și stivuitorul care
// merge pe traseu, se întoarce spre raft și ridică furcile la nivelul locației. Pagina pornește,
// oprește și grăbește timpul; onChange primește starea la fiecare cadru în care se schimbă ceva și la fiecare plan arătat.
// Simularea e a celui care o face: dispose() o scoate din scenă și eliberează ce a făcut.
//
// const sim = createPickSimulation(view, { onChange: ({ time, duration, playing, pose }) => … });
// sim.show(route, route.plans.short); sim.play(); sim.setSpeed(10); sim.dispose();

const RIBBON = 0.18 // m, lățimea benzii
const ARROW_EVERY = 2.4 // m între săgeți
const FLOOR = 0.022 // m peste podea (deasupra marcajelor zonelor)

/** Starea simulării: mersul planului arătat (opririle, cât durează tot), momentul (s), dacă merge și ce face stivuitorul. */
export type SimulationState<L extends RouteLine = RouteLine> = { timeline: Timeline<L>; time: number; playing: boolean; pose: Pose<L> }

/** Un disc culcat pe podea, sau o pastilă, când e mai lată decât înaltă (m). */
function pill(width: number, height: number) {
  const r = height / 2
  const a = width / 2 - r
  const shape = new THREE.Shape()
  shape.absarc(a, 0, r, -Math.PI / 2, Math.PI / 2, false)
  shape.absarc(-a, 0, r, Math.PI / 2, (Math.PI * 3) / 2, false)
  return new THREE.ShapeGeometry(shape, 24).rotateX(-Math.PI / 2)
}

/**
 * Semnul unei opriri pe podea: numărul (sau „2 · 3” pentru mai multe în același loc, „START”) pe
 * un disc colorat cu margine albă. Trase spre cameră (polygonOffset), ca să rămână peste bandă.
 */
function marker(text: string, { size, wide, background = '#1d4ed8' }: { size: number; wide: boolean; background?: string }) {
  const width = wide ? size * 2 : size
  const flat = (color: string, offset: number) =>
    new THREE.MeshBasicMaterial({ color, depthWrite: false, polygonOffset: true, polygonOffsetFactor: offset, polygonOffsetUnits: offset })
  const rim = owned(new THREE.Mesh(pill(width, size), flat('#ffffff', -4)))
  const disc = owned(new THREE.Mesh(pill(width - 0.06, size - 0.06), flat(background, -5)))
  // textul: transparent la marginile literelor, deci cu materialul lui, tras și mai în față
  const above = new THREE.MeshBasicMaterial({
    transparent: true,
    depthWrite: false,
    polygonOffset: true,
    polygonOffsetFactor: -6,
    polygonOffsetUnits: -6,
  })
  const label = sceneText(text, { size: size * 0.42, maxWidth: width - size * 0.3, material: above })
  label.rotation.x = -Math.PI / 2
  rim.renderOrder = 2
  disc.renderOrder = 3
  label.renderOrder = 4
  const mark = new THREE.Group()
  mark.add(rim, disc, label)
  return mark
}

/** Banda traseului: un dreptunghi pe fiecare bucată de drum și un disc în fiecare colț (fără goluri). */
function ribbonGeometry(legs: Leg[]) {
  const positions: number[] = []
  const indices: number[] = []
  type Flat = { x: number; z: number }
  const quad = (a: Flat, b: Flat, c: Flat, d: Flat) => {
    const base = positions.length / 3
    positions.push(a.x, FLOOR, a.z, b.x, FLOOR, b.z, c.x, FLOOR, c.z, d.x, FLOOR, d.z)
    indices.push(base, base + 1, base + 2, base, base + 2, base + 3) // cu fața în sus
  }
  const disc = (p: Flat) => {
    const base = positions.length / 3
    positions.push(p.x, FLOOR, p.z)
    const n = 10
    for (let i = 0; i <= n; i++) {
      const a = (i / n) * Math.PI * 2
      positions.push(p.x + Math.cos(a) * (RIBBON / 2), FLOOR, p.z + Math.sin(a) * (RIBBON / 2))
    }
    for (let i = 1; i <= n; i++) indices.push(base, base + i + 1, base + i)
  }
  for (const leg of legs) {
    const points = leg.points
    for (let i = 1; i < points.length; i++) {
      const a = points[i - 1]
      const b = points[i]
      const length = Math.hypot(b.x - a.x, b.z - a.z)
      if (length < 1e-6) continue
      const nx = (-(b.z - a.z) / length) * (RIBBON / 2)
      const nz = ((b.x - a.x) / length) * (RIBBON / 2)
      quad({ x: a.x + nx, z: a.z + nz }, { x: b.x + nx, z: b.z + nz }, { x: b.x - nx, z: b.z - nz }, { x: a.x - nx, z: a.z - nz })
    }
    for (const p of points) disc(p)
  }
  const geometry = new THREE.BufferGeometry()
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(positions, 3))
  geometry.setIndex(indices)
  return geometry
}

/** Săgețile de pe bandă, din ARROW_EVERY în ARROW_EVERY m, în sensul mersului. */
function arrowPlaces(legs: Leg[]) {
  const places: { x: number; z: number; angle: number }[] = []
  let carry = ARROW_EVERY / 2
  for (const leg of legs) {
    const points = leg.points
    for (let i = 1; i < points.length; i++) {
      const a = points[i - 1]
      const b = points[i]
      const length = Math.hypot(b.x - a.x, b.z - a.z)
      let s = carry
      while (s < length) {
        const f = s / length
        places.push({ x: a.x + (b.x - a.x) * f, z: a.z + (b.z - a.z) * f, angle: Math.atan2(-(b.z - a.z), b.x - a.x) })
        s += ARROW_EVERY
      }
      carry = s - length
    }
  }
  return places
}

export function createPickSimulation<L extends RouteLine>(
  view: WarehouseView,
  { onChange }: { onChange?: (state: SimulationState<L>) => void } = {},
) {
  const kit = createKit(view.surfaces) // cu texturile scenei, ca restul depozitului
  const group = new THREE.Group()
  group.name = 'pick-simulation'
  view.scene.add(group)
  let drawn: THREE.Group | null = null // traseul desenat (banda, săgețile, opririle)

  // stivuitorul, cu un palet cu marfă în furci după prima oprire
  const forklift = createAgv(kit, { code: 'SIM' })
  forklift.setBeacon(COLORS.accentOrange)
  const cargo = new THREE.Group()
  const box = kit.mesh(kit.box(1, 0.66, 0.8), view.cartonMaterial)
  box.position.y = 0.08
  const pallet = kit.mesh(kit.box(1.1, 0.14, 0.8), COLORS.palletBoard, { surface: 'palletWood' })
  pallet.position.y = -0.32
  cargo.add(box, pallet)
  forklift.carry.add(cargo)
  forklift.group.visible = false
  group.add(forklift.group)

  // locația de la oprirea de acum: un contur portocaliu, peste tot
  const frame = owned(
    new THREE.LineSegments(
      new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)),
      new THREE.LineBasicMaterial({ color: COLORS.accentOrange, depthTest: false }),
    ),
  )
  frame.renderOrder = 11
  frame.matrixAutoUpdate = false
  frame.visible = false
  group.add(frame)
  const matrix = new THREE.Matrix4()
  const up = new THREE.Vector3(0, 1, 0)

  let timeline: Timeline<L> | null = null
  let time = 0
  let playing = false
  let speed = 1
  let current: string | null | undefined = undefined // codul locației încadrate (undefined: încă nimic desenat)

  function mark(stop: Stop<L> | null) {
    if ((stop?.code ?? null) === current) return
    current = stop?.code ?? null
    frame.visible = Boolean(stop)
    if (!stop) return
    const { slot } = stop
    frame.matrix
      .makeRotationAxis(up, slot.angle)
      .setPosition(slot.x, slot.y + slot.clearance / 2, slot.z)
      .multiply(matrix.makeScale(Math.max(0.2, slot.width - 0.06), Math.max(0.2, slot.clearance - 0.02), slot.depth + 0.08))
  }

  function apply() {
    if (!timeline) return
    const pose = poseAt(timeline, time)
    forklift.group.position.set(pose.x, 0, pose.z)
    forklift.group.rotation.y = pose.heading
    forklift.setFork(pose.fork)
    cargo.visible = pose.loaded
    mark(pose.stop)
    redraw(group)
    onChange?.({ timeline, time, playing, pose })
  }

  const untick = view.onTick((dt) => {
    if (!timeline || !playing) return
    time = Math.min(timeline.duration, time + dt * speed)
    if (time >= timeline.duration) playing = false
    apply()
  })

  function clearDrawn() {
    if (!drawn) return
    release(drawn)
    drawn = null
    redraw(group)
  }

  /** Traseul unui plan (planRoute): desenat, cu stivuitorul la plecare. */
  function show(route: Route<L>, plan: Plan) {
    clearDrawn()
    const path = new THREE.Group()
    const ribbon = owned(
      new THREE.Mesh(
        ribbonGeometry(plan.legs),
        new THREE.MeshBasicMaterial({ color: 0x2563eb, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }),
      ),
    )
    path.add(ribbon)

    const places = arrowPlaces(plan.legs)
    if (places.length) {
      const shape = new THREE.Shape([new THREE.Vector2(0.11, 0), new THREE.Vector2(-0.06, 0.065), new THREE.Vector2(-0.06, -0.065)])
      const arrows = owned(
        new THREE.InstancedMesh(
          new THREE.ShapeGeometry(shape).rotateX(-Math.PI / 2),
          new THREE.MeshBasicMaterial({ color: 0xffffff }),
          places.length,
        ),
      )
      const dummy = new THREE.Object3D()
      places.forEach((p, i) => {
        dummy.position.set(p.x, FLOOR + 0.002, p.z)
        dummy.rotation.set(0, p.angle, 0)
        dummy.updateMatrix()
        arrows.setMatrixAt(i, dummy.matrix)
      })
      path.add(arrows)
    }

    // opririle, numerotate în ordinea planului; cele din același loc (niveluri ale aceleiași coloane) pe un singur disc
    const spots = new Map<string, { point: { x: number; z: number }; numbers: number[] }>()
    plan.order.forEach((stopIndex, k) => {
      const stop = route.stops[stopIndex]
      const key = `${stop.point.x.toFixed(2)}:${stop.point.z.toFixed(2)}`
      const spot = spots.get(key) ?? { point: stop.point, numbers: [] }
      spot.numbers.push(k + 1)
      spots.set(key, spot)
    })
    const plate = (text: string, point: { x: number; z: number }, options: { size: number; wide: boolean; background?: string }) => {
      const sign = marker(text, options)
      sign.position.set(point.x, FLOOR + 0.004, point.z)
      path.add(sign)
    }
    for (const { point, numbers } of spots.values()) plate(numbers.join(' · '), point, { size: 0.62, wide: numbers.length > 1 })
    plate('START', route.start, { size: 0.7, wide: true, background: '#0f172a' })

    group.add(path)
    drawn = path
    timeline = buildTimeline(route, plan)
    forklift.group.visible = true
    current = undefined
    time = 0
    playing = false
    apply()
  }

  return {
    show,
    play() {
      if (!timeline) return
      if (time >= timeline.duration) time = 0
      playing = true
      apply()
    },
    pause() {
      playing = false
      apply()
    },
    /** Înapoi la plecare, oprit. */
    restart() {
      time = 0
      playing = false
      apply()
    },
    /** Sare la momentul dat (s). */
    seek(t: number) {
      if (!timeline) return
      time = Math.min(timeline.duration, Math.max(0, t))
      apply()
    },
    setSpeed(value: number) {
      speed = value
    },
    get playing() {
      return playing
    },
    get time() {
      return time
    },
    get duration() {
      return timeline?.duration ?? 0
    },
    get timeline() {
      return timeline
    },
    /** Stivuitorul (pentru camera care îl urmărește). */
    forklift: forklift.group,
    dispose() {
      untick()
      clearDrawn()
      release(group)
      kit.dispose()
    },
  }
}

export type PickSimulation<L extends RouteLine = RouteLine> = ReturnType<typeof createPickSimulation<L>>
