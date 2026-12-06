// troika-three-text n-are tipuri de folosit: cele din dist/types sunt făcute din JSDoc și nu știu că Text e un Mesh
// three.js. Aici doar ce folosește textul din scenă (text.ts), singurul modul care o importă.
declare module 'troika-three-text' {
  import type { BufferGeometry, Material, Mesh, Object3DEventMap } from 'three'

  /** Literele sunt gata (după prima desenare): textul are mărime. */
  export interface TextEventMap extends Object3DEventMap {
    synccomplete: object
  }

  export class Text extends Mesh<BufferGeometry, Material, TextEventMap> {
    text: string
    fontSize: number
    color: string | number
    font: string | null
    anchorX: number | string
    anchorY: number | string
    /** Opacitatea literelor (0…1), fără să schimbe materialul. */
    fillOpacity: number
    /** Marginile textului așezat [minX, minY, maxX, maxY]; null până sunt gata literele. */
    readonly textRenderInfo: { blockBounds: [number, number, number, number] } | null
    sync(callback?: () => void): void
    dispose(): void
  }

  /** Multe texte desenate împreună, într-un singur apel: membrii nu se desenează singuri, doar prin el. */
  export class BatchedText extends Text {
    addText(text: Text): void
    removeText(text: Text): void
  }
}
