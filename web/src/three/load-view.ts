import * as THREE from 'three'
import { token } from '../ui/tokens.ts'
import { frame, zoom as zoomCamera } from './framing.ts'
import { createLandmarks } from './landmarks.ts'
import { FLOOR, createVan, type Van } from './van.ts'
import { createViewport } from './viewport.ts'

// Vederea 3D a încărcării unei mașini: duba (van.ts, cu spațiul de încărcare transparent) și coletele așezate în ea.
// Coletele le așază pagina; vederea le desenează în culoarea opririi lor și scoate în evidență o comandă.

const CM = 0.01 // dimensiunile vin în cm, scena e în metri

/** De unde se privește: ansamblu, de sus, dinspre uși. */
export type LoadPerspective = 'overview' | 'top' | 'rear'

const directions: Record<LoadPerspective, THREE.Vector3> = {
  overview: new THREE.Vector3(0.75, 0.38, 0.95).normalize(),
  top: new THREE.Vector3(0, 1, 0.012).normalize(),
  rear: new THREE.Vector3(-0.9, 0.42, 0.52).normalize(),
}

/** Mașina de desenat: numărul și spațiul de încărcare (cm). */
export type LoadVehicle = { plate: string; cargo: { l: number; w: number; h: number } }

/** Un colet pus (packing.ts): colțul dinspre cabină, podea și stânga, laturile cum stă (cm) și comanda lui. */
export type PlacedParcel = { x: number; y: number; z: number; l: number; w: number; h: number; item: { order: string } }

type ParcelMesh = THREE.Mesh<THREE.BoxGeometry, THREE.MeshStandardMaterial> & { children: [THREE.LineSegments<THREE.EdgesGeometry, THREE.LineBasicMaterial>] }

/** `labels`: etichetele de la capete (cabina, ușile), puse de pagină în `container`. Aruncă o eroare fără WebGL. */
export function createLoadView(container: HTMLElement, labels: [HTMLElement, HTMLElement]) {
  const landmarks = createLandmarks(labels)
  let width = 0
  let height = 0
  let van: Van | null = null
  let perspective: LoadPerspective = 'overview'
  const { scene, camera, controls, dispose } = createViewport(container, {
    onResize(w, h) {
      width = w
      height = h
      if (van) setPerspective(perspective)
    },
    onFrame: () => landmarks.update(camera, width, height),
  })

  scene.add(new THREE.HemisphereLight(0xffffff, 0xd8dce5, 1.5))

  const sun = new THREE.DirectionalLight(0xffffff, 2)
  sun.position.set(-6, 14, 9)
  sun.castShadow = true
  sun.shadow.mapSize.set(2048, 2048)
  Object.assign(sun.shadow.camera, { left: -10, right: 10, top: 10, bottom: -10, near: 1, far: 50 })
  scene.add(sun)

  const ground = new THREE.Mesh(new THREE.PlaneGeometry(200, 200), new THREE.MeshStandardMaterial({ color: new THREE.Color(token('surface-2', '#f6f5f1')), roughness: 1 }))
  ground.rotation.x = -Math.PI / 2
  ground.receiveShadow = true
  scene.add(ground)

  const hold = new THREE.Group()
  const cargo = new THREE.Group()
  cargo.position.y = FLOOR // coletele stau pe podeaua dubei
  scene.add(hold, cargo)

  let size = { L: 0, W: 0 }

  /** Golește grupul și eliberează ce era în el (geometriile, materialele, texturile). */
  function clear(group: THREE.Group) {
    group.traverse((object) => {
      const mesh = object as Partial<THREE.Mesh>
      mesh.geometry?.dispose()
      for (const material of [mesh.material ?? []].flat()) {
        ;(material as Partial<THREE.MeshStandardMaterial>).map?.dispose()
        material.dispose()
      }
    })
    group.clear()
  }

  /** Desenează duba, cu numărul ei și numele firmei pe laterale, și potrivește camera. */
  function setVehicle(vehicle: LoadVehicle, company: string) {
    clear(hold)
    const L = vehicle.cargo.l * CM
    const W = vehicle.cargo.w * CM
    const H = vehicle.cargo.h * CM
    size = { L, W }

    van = createVan({ L, W, H, plate: vehicle.plate, brand: company })
    hold.add(van.group)
    landmarks.place(0, van.front, van.height + 0.18, 0)
    landmarks.place(1, van.rear, van.height + 0.18, 0)
    setPerspective(perspective)
  }

  function setPerspective(angle: LoadPerspective) {
    perspective = angle
    if (van) frame(camera, controls, van, directions[angle])
  }

  const zoom = (factor: number) => zoomCamera(camera, controls, factor)

  /** Desenează coletele așezate, fiecare în culoarea dată (a opririi lui). */
  function setParcels<P extends PlacedParcel>(placed: P[], colorOf: (item: P['item']) => string) {
    clear(cargo)
    const { L, W } = size

    for (const parcel of placed) {
      const color = new THREE.Color(colorOf(parcel.item))
      const geometry = new THREE.BoxGeometry(parcel.l * CM - 0.01, parcel.h * CM - 0.01, parcel.w * CM - 0.01)
      const mesh = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color, roughness: 0.75 }))
      mesh.position.set(L / 2 - (parcel.x + parcel.l / 2) * CM, (parcel.y + parcel.h / 2) * CM, -W / 2 + (parcel.z + parcel.w / 2) * CM)
      mesh.castShadow = true
      mesh.receiveShadow = true
      mesh.userData.order = parcel.item.order
      mesh.add(new THREE.LineSegments(new THREE.EdgesGeometry(geometry), new THREE.LineBasicMaterial({ color: color.clone().multiplyScalar(0.6), transparent: true })))
      cargo.add(mesh)
    }
  }

  /** Scoate în evidență coletele unei comenzi (celelalte devin transparente); null: toate la fel. */
  function highlight(order: string | null) {
    for (const mesh of cargo.children as ParcelMesh[]) {
      const dim = order !== null && mesh.userData.order !== order
      mesh.material.transparent = dim
      mesh.material.opacity = dim ? 0.15 : 1
      mesh.material.depthWrite = !dim
      mesh.material.emissive.setHex(order !== null && !dim ? 0x222222 : 0x000000)
      mesh.material.needsUpdate = true
      mesh.children[0].material.opacity = dim ? 0.2 : 1
      mesh.castShadow = !dim
    }
  }

  function disposeView() {
    landmarks.hide()
    dispose()
  }

  return { setVehicle, setParcels, highlight, setPerspective, zoom, dispose: disposeView }
}

export type LoadView = ReturnType<typeof createLoadView>
