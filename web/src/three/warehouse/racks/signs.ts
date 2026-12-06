import * as THREE from 'three'
import { release, type Kit } from '../core/kit.ts'
import { createTextBatch, sceneText, type TextEntry } from '../core/text.ts'
import type { LayoutRack } from '../../../warehouse/layout.ts'
import { SIGN, signSpot, type RackEntity, type SignPlace } from './parts.ts'

// Plăcuțele rândurilor, pe tot depozitul: plăcile închise la culoare sunt o singură piesă cu instanțe (un apel de
// desenare), iar codurile rândurilor, pe ambele fețe ale plăcii, un lot de texte (core/text.ts, tot un apel). Textul
// e doar unde se poate citi: pe plăcuțele ale căror litere au pe ecran măcar TEXT_PIXELS pixeli, cel mult MOST
// deodată, cele mai apropiate de cameră; textele se refolosesc pe măsură ce camera se mută. Un clic pe placă alege
// tot rândul (at). Rândul ales (setFront) își are plăcuța separat, cu textul ei; celelalte rămân în spate, fără text.
// În plimbare, plăcuțele coboară la ochi (lower).

/** Literele codului (em, m): aproape cât jumătate din înălțimea plăcii. */
const TEXT = SIGN.height * 0.48

/** Sub atâția pixeli pe ecran, literele nu se mai deosebesc între ele: plăcuța rămâne fără text. */
const TEXT_PIXELS = 2

/** Cele mai multe plăcuțe cu text deodată: lotul își recopiază textele la fiecare cadru. */
const MOST = 1_024

/** Latura celulelor (m), ca la rafturi: textul se caută doar în celulele destul de apropiate. */
const CELL = 32

const COLOR = '#ffffff'
const BACKGROUND = 0x0f172a

/** O plăcuță: rândul ei, locul raftului, locul ei pe raft, mijlocul în lume, placa și cele două fețe cu text. */
type Sign = {
  rack: LayoutRack
  placement: THREE.Matrix4
  place: SignPlace
  center: THREE.Vector3
  board: THREE.Matrix4
  faces: [THREE.Matrix4, THREE.Matrix4]
  width: number
}

const _local = new THREE.Matrix4()
const _turn = new THREE.Matrix4()
const _hidden = new THREE.Matrix4().makeScale(0, 0, 0)
const _frustum = new THREE.Frustum()
const _projection = new THREE.Matrix4()
const _eye = new THREE.Vector3()
const _scale = new THREE.Vector3()

export function createSigns(kit: Kit) {
  const group = new THREE.Group()
  const background = kit.flat(BACKGROUND)
  const unit = kit.box(1, 1, 1)
  let boards = new THREE.InstancedMesh(unit, background, 1)
  boards.count = 0
  const texts = createTextBatch()
  const front = new THREE.Group() // plăcuța rândului ales
  group.add(boards, texts.object, front)
  let signs: Sign[] = []
  let cells: { box: THREE.Box3; signs: Sign[] }[] = []
  let lowered: number | null = null
  let chosen: Sign | null = null
  let labelled: Sign[] = [] // cele cu text acum

  /** Placa și fețele plăcuței, după locul ei de acum (coborâtă la ochi sau nu). */
  function locate(sign: Sign) {
    const spot = signSpot(sign.rack, sign.place)
    const y = lowered === null ? spot.y : Math.min(spot.y, lowered)
    sign.width = spot.width
    sign.board.copy(sign.placement).multiply(_local.makeTranslation(spot.x, y, spot.z)).scale(_scale.set(SIGN.thick, SIGN.height, spot.width))
    sign.center.setFromMatrixPosition(sign.board)
    ;[1, -1].forEach((side, i) => {
      sign.faces[i]!
        .copy(sign.placement)
        .multiply(_local.makeTranslation(spot.x + side * (SIGN.thick / 2 + 0.002), y, spot.z))
        .multiply(_turn.makeRotationY((side * Math.PI) / 2))
    })
  }

  /** Plăcile tuturor rândurilor (a rândului ales, ascunsă: e separat) și celulele în care se caută textul. */
  function draw() {
    signs.forEach((sign, i) => boards.setMatrixAt(i, sign === chosen ? _hidden : sign.board))
    boards.count = signs.length
    boards.instanceMatrix.needsUpdate = true
    boards.computeBoundingSphere()
    const grid = new Map<string, { box: THREE.Box3; signs: Sign[] }>()
    for (const sign of signs) {
      const key = `${Math.floor(sign.center.x / CELL)}:${Math.floor(sign.center.z / CELL)}`
      let cell = grid.get(key)
      if (!cell) grid.set(key, (cell = { box: new THREE.Box3(), signs: [] }))
      cell.box.expandByPoint(sign.center)
      cell.signs.push(sign)
    }
    cells = [...grid.values()]
  }

  function showFront() {
    for (const object of [...front.children]) release(object)
    texts.object.visible = chosen === null
    if (!chosen) return
    const board = new THREE.Mesh(unit, background)
    board.matrixAutoUpdate = false
    board.matrix.copy(chosen.board)
    board.userData.entity = entityOf(chosen) // un clic pe ea alege rândul
    front.add(board)
    for (const face of chosen.faces) {
      const text = sceneText(chosen.rack.row, { size: TEXT, color: COLOR, maxWidth: chosen.width * 0.86 })
      face.decompose(text.position, text.quaternion, _scale)
      front.add(text)
    }
  }

  const entityOf = ({ rack }: Sign): RackEntity => ({ type: 'rack', id: rack.id, row: rack.row })

  return {
    group,
    /** Plăcuțele rândurilor date: fiecare raft, cu locul lui pe hală și locul plăcuței pe el. */
    set(list: { rack: LayoutRack; placement: THREE.Matrix4; place: SignPlace }[]) {
      chosen = null
      signs = list.map(({ rack, placement, place }) => {
        const sign: Sign = { rack, placement, place, center: new THREE.Vector3(), board: new THREE.Matrix4(), faces: [new THREE.Matrix4(), new THREE.Matrix4()], width: 0 }
        locate(sign)
        return sign
      })
      if (signs.length > boards.instanceMatrix.count) {
        boards.removeFromParent()
        boards.dispose()
        boards = new THREE.InstancedMesh(unit, background, signs.length)
        group.add(boards)
      }
      draw()
      labelled = []
      texts.show([])
      showFront()
    },
    /** Textul plăcuțelor care se pot citi din camera dată. height: înălțimea desenului, în pixeli (ai plăcii video). */
    update(camera: THREE.PerspectiveCamera, height: number) {
      if (chosen) return
      camera.updateMatrixWorld()
      _frustum.setFromProjectionMatrix(_projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse))
      camera.getWorldPosition(_eye)
      const reach = (TEXT * height) / (2 * Math.tan(THREE.MathUtils.degToRad(camera.getEffectiveFOV()) / 2) * TEXT_PIXELS)
      const near: { sign: Sign; distance: number }[] = []
      for (const cell of cells) {
        if (cell.box.distanceToPoint(_eye) > reach || !_frustum.intersectsBox(cell.box)) continue
        for (const sign of cell.signs) {
          const distance = sign.center.distanceTo(_eye)
          if (distance <= reach) near.push({ sign, distance })
        }
      }
      if (near.length > MOST) near.sort((a, b) => a.distance - b.distance).length = MOST
      labelled = near.map(({ sign }) => sign)
      texts.show(
        near.flatMap(({ sign }) =>
          sign.faces.map((matrix, side): TextEntry => ({ key: `${sign.rack.id}:${side}`, text: sign.rack.row, matrix, size: TEXT, color: COLOR, maxWidth: sign.width * 0.86 })),
        ),
      )
    },
    /** Rândul ales (id): plăcuța lui separat, cu textul ei; celelalte, fără text. null: niciunul. */
    setFront(id: string | null) {
      const next = (id && signs.find((sign) => sign.rack.id === id)) || null
      if (next === chosen) return
      chosen = next
      if (chosen) {
        labelled = []
        texts.show([])
      }
      draw()
      showFront()
    },
    /** În plimbare: plăcuțele mai sus de y (m) coboară la el; null: la locul lor. */
    lower(y: number | null) {
      lowered = y
      for (const sign of signs) locate(sign)
      draw()
      showFront()
    },
    /** Rândul plăcii lovite de o rază (din at: plăcile tuturor rândurilor), sau null. */
    at(hit: THREE.Intersection): RackEntity | null {
      if (hit.object !== boards || hit.instanceId === undefined) return null
      const sign = signs[hit.instanceId]
      return sign ? entityOf(sign) : null
    },
    /** Ce poate lovi un clic: plăcile tuturor rândurilor (at le spune rândul) și placa rândului ales (cu entitatea ei). */
    targets: (): THREE.Object3D[] => [boards, ...front.children.filter((object) => object.userData.entity)],
    /** Ce se estompează în spatele rândului ales: plăcile celorlalte. */
    behind: (): THREE.Object3D[] => [boards],
    /** Rândurile ale căror coduri se văd acum. */
    labelled: () => (chosen ? [chosen.rack.row] : labelled.map((sign) => sign.rack.row)),
    dispose() {
      for (const object of [...front.children]) release(object)
      boards.dispose()
      texts.dispose()
      group.removeFromParent()
    },
  }
}
