import { Button } from '../components/ui/button.tsx'
import { Icon } from './icon.tsx'

/** Un grup din meniu: un titlu (opțional) și alegerile lui. */
export type RowMenuGroup = { title?: string; items: { label: string; onSelect: () => void }[] }

/**
 * Meniul „…” al unui rând, cu poziționare fixă ca să iasă din zona derulabilă a tabelului.
 */
export function RowMenu({ id, label, groups }: { id: string; label: string; groups: RowMenuGroup[] }) {
  const menu = `row-menu-${id}`
  return (
    <div className="dropdown">
      <Button
        type="button"
        data-bs-toggle="dropdown"
        data-bs-popper-config='{"strategy":"fixed"}'
        aria-expanded="false"
        aria-controls={menu}
        variant="outline"
        size="sm"
        className="icon-btn"
        aria-label={label}
        title="Mai mult"
      >
        <Icon name="dots" />
      </Button>
      <div id={menu} className="dropdown-menu dropdown-menu-end">
        {groups.map((group, index) => (
          <div key={index}>
            {index > 0 && <div className="dropdown-divider" />}
            {group.title && <h2 className="dropdown-header">{group.title}</h2>}
            {group.items.map((item) => (
              <button key={item.label} type="button" className="dropdown-item" onClick={item.onSelect}>
                {item.label}
              </button>
            ))}
          </div>
        ))}
      </div>
    </div>
  )
}
