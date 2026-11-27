import { IconDots } from '@tabler/icons-react'
import list from './list.module.css'
import styles from './row-menu.module.css'

/** Un grup din meniu: un titlu (opțional) și alegerile lui. */
export type RowMenuGroup = { title?: string; items: { label: string; onSelect: () => void }[] }

/**
 * Meniul „…” al unui rând: un popover lângă butonul lui (CSS anchor positioning), cu grupurile de
 * alegeri, despărțite de o linie. O alegere închide meniul.
 */
export function RowMenu({ id, label, groups }: { id: string; label: string; groups: RowMenuGroup[] }) {
  const menu = `row-menu-${id}`
  const anchor = `--row-menu-${id}`
  return (
    <>
      <button type="button" popoverTarget={menu} className={`${list.secondary} ${styles.button}`} style={{ anchorName: anchor }} aria-label={label} title="Mai mult">
        <IconDots size={16} aria-hidden="true" />
      </button>
      <div id={menu} popover="auto" className={styles.menu} style={{ positionAnchor: anchor }}>
        {groups.map((group, index) => (
          <div key={index} className={index > 0 ? styles.group : undefined}>
            {group.title && <div className={styles.title}>{group.title}</div>}
            {group.items.map((item) => (
              <button key={item.label} type="button" className={styles.item} popoverTarget={menu} popoverTargetAction="hide" onClick={item.onSelect}>
                {item.label}
              </button>
            ))}
          </div>
        ))}
      </div>
    </>
  )
}
